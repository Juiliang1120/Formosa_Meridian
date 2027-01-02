using System;
using System.Collections.Generic;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public sealed partial class RoadGeometry
    {
        void JunctionMarkings(RoadNode node,IReadOnlyList<RoadEdge> edges)
        {
            // Only join unambiguous straight-through pairs. In particular
            // a skew fifth arm must not create a fork in a through lane.
            for(int i=0;i<arms.Count;i++)
            {
                var a=arms[i];
                int other=Opposite(i);
                if(other<=i || Opposite(other)!=i) continue;
                var b=arms[other];
                if(RoadSpec.Get(a.Kind).Lanes!=4 || RoadSpec.Get(b.Kind).Lanes!=4) continue;
                foreach(int sign in Sides)
                {
                    V first=a.Side(sign*RoadSpec.Divider(a.Kind));
                    V last=b.Side(-sign*RoadSpec.Divider(b.Kind));
                    float reach=V.Distance(first,last)/3;
                    DashedGuide(first,first-a.Direction*reach,last-b.Direction*reach,last);
                }
            }

            int Opposite(int index)
            {
                int best=-1;
                float score=-.94f;
                for(int j=0;j<arms.Count;j++)
                {
                    float dot=V.Dot(arms[index].Direction,arms[j].Direction);
                    if(dot<score) { score=dot; best=j; }
                }
                return best;
            }

            // Art. 191: a separate two-stage turn waiting area in front
            // of the crossing. Leave clear space on both sides of the box.
            if(arms.Count!=4 || node.Level!=0) return;
            for(int i=0;i<4;i++)
            {
                var a=arms[i];
                if(RoadSpec.Get(a.Kind).Lanes!=4 || Opposite(i)!=(i+2)%4 ||
                    !new RoadApproach(edges[a.Index],node).Crossing) continue;
                V forward=-V.Normalize(a.Direction),right=-Normal(forward);
                float x=a.Half*RoadSpec.EdgeStripe-.25f;
                V rear=a.End+right*x+forward*.25f;
                V front=rear+forward*2.5f;
                if(!ClearOf(arms[(i+1)%4]) || !ClearOf(arms[(i+3)%4])) continue;
                V left=right*3.25f, side=right*.15f, line=forward*.15f;
                Quad(rear,rear-left,rear-left+line,rear+line,.16f,Stripe);
                Quad(front,front-left,front-left-line,front-line,.16f,Stripe);
                Quad(rear,rear-side,front-side,front,.16f,Stripe);
                Quad(rear-left,rear-left+side,front-left+side,front-left,.16f,Stripe);

                bool ClearOf(RoadMouth cross)
                {
                    if(Math.Abs(V.Dot(cross.Direction,forward))>.18f) return false;
                    V n=Normal(cross.Direction);
                    float h=V.Dot(n,front-node.Point);
                    float k=V.Dot(n,front-right*3.25f-node.Point);
                    return h*k>0 && Math.Min(Math.Abs(h),Math.Abs(k))>=cross.Half*Curb+.2f;
                }
            }
        }

        // Art. 189: measure along the curve so the 50 cm stroke and 50 cm
        // gap survive a change in approach direction or median width.
        void DashedGuide(V a,V b,V c,V d)
        {
            int steps=(int)MathF.Ceiling(V.Distance(a,d)*2);
            V previous=a, start=a;
            float phase=0;
            bool paint=true;
            for(int i=1;i<=steps;i++)
            {
                V point=CrossingPath.Cubic(a,b,c,d,i/(float)steps,out _);
                float length=V.Distance(previous,point);
                while(length+phase>=.5f)
                {
                    V next=V.Lerp(previous,point,(.5f-phase)/length);
                    if(paint)
                    {
                        V n=Normal(V.Normalize(next-start))*.05f;
                        Quad(start-n,start+n,next+n,next-n,level+.13f,Stripe);
                    }
                    start=previous=next;
                    paint=!paint;
                    length=V.Distance(previous,point);
                    phase=0;
                }
                phase+=length;
                previous=point;
            }
        }
    }
}
