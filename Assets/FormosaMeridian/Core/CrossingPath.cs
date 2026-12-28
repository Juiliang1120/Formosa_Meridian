using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    // Use the same curves for conflict checks, metre-based following and display.
    internal readonly struct CrossingPath
    {
        internal const int Samples=48;
        readonly CircularMove circle;
        internal readonly bool Circulating;
        readonly bool junction;
        int Steps => Circulating || junction ? Samples : 16;
        readonly Segment lead,bend,tail;
        readonly V start,end;

        public CrossingPath(in TrafficRoutes.Lane from,int source,in TrafficRoutes.Lane to,int target,RoadNode node)
        {
            this=default;
            start=from.Sample(from.Exit,source,0,out V f);
            end=to.Sample(to.Entry,target,0,out V g);
            Circulating=node.CircleRadius>0;
            junction=node.Degree>=3 && !Circulating;
            if(Circulating)
            {
                Movements turn=RoadApproach.Classify(from.Heading(from.Edge.Length),to.Heading(0));
                bool inner=turn==Movements.Left || (turn==Movements.Through && from.LaneCount==2 && source==0);
                circle=new CircularMove(node,inner,start,f,end,g);
                return;
            }
            V p=start,q=end;
            float before=from.Edge.Length-from.Exit,after=to.Entry;
            if(junction)
            {
                // Keep the car in its lane between the queue and the junction.
                // A single arc starting behind a scooter box cuts across the
                // sidewalk, especially at a shallow fork on a wide street.
                before=from.Edge.Trim(node);
                after=to.Edge.Trim(node);
                p=from.Sample(from.Edge.Length-before,source,0,out V u);
                q=to.Sample(after,target,0,out V v);
                lead=Segment.Join(start,f,p,u);
                tail=Segment.Join(q,v,end,g);
                f=u; g=v;
            }
            float reach=.45f*V.Distance(p,q);
            bend=new Segment(p,p+f*Math.Min(reach,before*.65f),q-g*Math.Min(reach,after*.65f),q);
        }

        V At(float t,out V forward)
        {
            if(Circulating) return circle.At(start,end,t,out forward);
            if(!junction) return bend.At(t,out forward);
            if(t<.25f) return lead.At(4*t,out forward);
            if(t>.75f) return tail.At(4*t-3,out forward);
            return bend.At(2*t-.5f,out forward);
        }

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
            V prev=this.start;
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
            if(forward.LengthSquared()<.000001f) forward=end-this.start;
            forward=forward.LengthSquared()<.000001f ? V.UnitX : V.Normalize(forward);
            return point;
        }

        public bool Disjoint(in CrossingPath other)
        {
            if(!bend.Disjoint(other.bend)) return false;
            if(!junction) return true;
            return lead.Disjoint(other.lead) && lead.Disjoint(other.bend) && lead.Disjoint(other.tail) &&
                bend.Disjoint(other.lead) && bend.Disjoint(other.tail) &&
                tail.Disjoint(other.lead) && tail.Disjoint(other.bend) && tail.Disjoint(other.tail);
        }

        readonly struct Segment
        {
            readonly V p,a,b,q;
            public Segment(V p,V a,V b,V q) { this.p=p; this.a=a; this.b=b; this.q=q; }
            public static Segment Join(V p,V f,V q,V g)
            {
                float reach=V.Distance(p,q)/3;
                return new Segment(p,p+f*reach,q-g*reach,q);
            }
            public V At(float t,out V forward) => Cubic(p,a,b,q,t,out forward);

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

            bool Separated(in Segment other,V direction)
            {
                if(direction.LengthSquared()<.000001f) return false;
                V axis=V.Normalize(new V(-direction.Y,direction.X));
                Bounds(axis,out float lo,out float hi);
                other.Bounds(axis,out float left,out float right);
                return lo>right+.1f || left>hi+.1f;
            }

            void Split(out Segment first,out Segment second)
            {
                V x=(p+a)*.5f,y=(a+b)*.5f,z=(b+q)*.5f;
                V l=(x+y)*.5f,r=(y+z)*.5f,mid=(l+r)*.5f;
                first=new Segment(p,x,l,mid);
                second=new Segment(mid,r,z,q);
            }

            public bool Disjoint(in Segment other,int depth=2)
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
}
