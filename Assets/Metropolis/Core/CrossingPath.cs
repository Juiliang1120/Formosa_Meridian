using System;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    // Use the same cubic for conflict checks, metre-based following and display.
    internal readonly struct CrossingPath
    {
        internal const int Samples=48;
        readonly CircularMove circle;
        internal readonly bool Circulating;
        int Steps => Circulating ? Samples : 16;
        readonly V p,a,b,q;

        public CrossingPath(in TrafficRoutes.Lane from,int source,in TrafficRoutes.Lane to,int target,RoadNode node)
        {
            p=from.Sample(from.Exit,source,0,out V f);
            q=to.Sample(to.Entry,target,0,out V g);
            Circulating=node.CircleRadius>0;
            // Left turns take the inner ring, right turns the outer. A through
            // driver keeps the approach lane; single-lane approaches use the outside.
            float turn=f.X*g.Y-f.Y*g.X;
            bool inner=turn>.35f || (turn>=-.35f && from.LaneCount==2 && source==0);
            circle=Circulating ? new CircularMove(node,inner,p,f,q,g) : default;
            float reach=.45f*V.Distance(p,q);
            a=p+f*Math.Min(reach,(from.Edge.Length-from.Exit)*.65f);
            b=q-g*Math.Min(reach,to.Entry*.65f);
        }

        CrossingPath(V start,V first,V last,V end) { circle=default; Circulating=false; p=start; a=first; b=last; q=end; }

        V At(float t,out V forward)
            => Circulating ? circle.At(p,q,t,out forward) : Cubic(p,a,b,q,t,out forward);

        internal static V Cubic(V p,V a,V b,V q,float t,out V forward)
        {
            V mid=V.Lerp(a,b,t);
            V left=V.Lerp(V.Lerp(p,a,t),mid,t);
            V right=V.Lerp(mid,V.Lerp(b,q,t),t);
            forward=right-left;
            return V.Lerp(left,right,t);
        }

        public float Measure(float[] table,int start)
        {
            V prev=p;
            float length=0;
            for(int i=1;i<=Steps;i++)
            {
                V next=At((float)i/Steps,out _);
                length+=V.Distance(prev,next);
                table[start+i-1]=length;
                prev=next;
            }
            return length;
        }

        public V Sample(float distance,float[] table,int start,out V forward)
        {
            int i=0;
            while(i<Steps-1 && table[start+i]<distance) i++;
            float low=i==0 ? 0 : table[start+i-1];
            float t=(i+(distance-low)/Math.Max(.00001f,table[start+i]-low))/Steps;
            V point=At(t,out forward);
            forward=V.Normalize(forward.LengthSquared()>.000001f ? forward : a-p);
            return point;
        }

        // A Bezier curve stays inside its control hull. On each test axis
        // expand that hull by the projected half-car, including yaw. If no
        // separating axis can be proved, keep the other movement waiting.
        void Bounds(V axis,out float min,out float max)
        {
            float x=V.Dot(p,axis),y=V.Dot(a,axis),z=V.Dot(b,axis),w=V.Dot(q,axis);
            float radius=2.4f; // Half diagonal of the 4.26 x 2.18 m envelope.
            V along=new V(-axis.Y,axis.X);
            float u=V.Dot(a-p,along),v=V.Dot(b-a,along),r=V.Dot(q-b,along);
            // Tangents are positive combinations of the three control edges.
            if(u*v>0 && v*r>0)
            {
                float slope=Math.Max(Math.Abs((y-x)/u),Math.Max(Math.Abs((z-y)/v),Math.Abs((w-z)/r)));
                radius=Math.Min(radius,1.09f+2.13f*slope);
            }
            min=Math.Min(Math.Min(x,y),Math.Min(z,w))-radius;
            max=Math.Max(Math.Max(x,y),Math.Max(z,w))+radius;
        }

        bool Separated(in CrossingPath other,V direction)
        {
            if(direction.LengthSquared()<.000001f) return false;
            V axis=V.Normalize(new V(-direction.Y,direction.X));
            Bounds(axis,out float lo,out float hi);
            other.Bounds(axis,out float left,out float right);
            return lo>right+.1f || left>hi+.1f;
        }

        void Split(out CrossingPath first,out CrossingPath second)
        {
            V x=(p+a)*.5f,y=(a+b)*.5f,z=(b+q)*.5f;
            V l=(x+y)*.5f,r=(y+z)*.5f,mid=(l+r)*.5f;
            first=new CrossingPath(p,x,l,mid);
            second=new CrossingPath(mid,r,z,q);
        }

        public bool Disjoint(in CrossingPath other,int depth=2)
        {
            if(Separated(other,a-p) || Separated(other,q-b) ||
                Separated(other,other.a-other.p) || Separated(other,other.q-other.b)) return true;
            if(depth==0) return false;
            Split(out var left,out var right);
            other.Split(out var first,out var second);
            return left.Disjoint(first,depth-1) && left.Disjoint(second,depth-1) &&
                right.Disjoint(first,depth-1) && right.Disjoint(second,depth-1);
        }
    }
}
