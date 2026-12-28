using System;
using System.Collections.Generic;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public sealed partial class RoadGeometry
    {
        // IOT M1-03. Recesses occupy the boulevard furnishing strip. The
        // travel lanes, lot boundary and remaining 1.96 m walk stay continuous.
        const float GroupLength=48, BayDepth=2.2f, Taper=2.5f;
        readonly List<float> parking=new List<float>();

        void PlanParking(float start,float end)
        {
            // Keep the entire group beyond the speed and slow markings.
            float free=end-start-80;
            if(free<GroupLength) return;
            int count=1+(int)((free-GroupLength)/160);
            for(int i=0;i<count;i++)
            {
                float first=start+40+(i+.5f)*free/count-GroupLength*.5f;
                V across=ribbon.At(first).Across;
                bool fits=true;
                for(float d=first-4;d<=first+GroupLength+4;d+=1)
                {
                    var row=ribbon.At(d);
                    // Reject a bridge, a bend, a sheared join or a steep kerb.
                    if(row.Deck.Weight>0 || (row.Across-across).LengthSquared()>.000025f ||
                        (row.Offset(-1)-row.Centre+across).LengthSquared()>.000025f)
                    {
                        fits=false;
                        break;
                    }
                    foreach(int side in Sides)
                    {
                        V p=row.Offset(side*13), q=ribbon.At(d+1).Offset(side*13);
                        if(Math.Abs(map.Surface(p.X,p.Y)-map.Surface(q.X,q.Y))>.06f) fits=false;
                    }
                    if(!fits) break;
                }
                if(fits) parking.Add(first);
            }
        }

        bool ReservedForParking(float station)
        {
            foreach(float d in parking)
                if(station>=d-4 && station<=d+GroupLength+4) return true;
            return false;
        }

        void PaveSidewalk(float start,float end,float half,int side)
        {
            float curb=half*Curb;
            void Walk(float a,float b) => Strip(a,b,side<0 ? -half : curb,side<0 ? -curb : half,Sidewalk,.11f);
            float d=start;
            foreach(float first in parking)
            {
                Walk(d,first);
                // Three parallel 6 m bays plus 1.5 m at each end. Ten
                // perpendicular 1.10 m scooter stalls across a 6 m build-out.
                float split=first+(side<0 ? 26 : 16);
                Pocket(first,split,half,curb,side,side>0);
                Walk(split,split+6);
                d=first+GroupLength;
                Pocket(split+6,d,half,curb,side,side<0);
            }
            Walk(d,end);
        }

        void Pocket(float start,float end,float half,float curb,int side,bool scooters)
        {
            float a=start+Taper, b=end-Taper;
            int last=-1;
            float previous=0;
            Section(start,0);
            Span(start,a,0,BayDepth);
            Span(a,b,BayDepth,BayDepth);
            Span(b,end,BayDepth,0);

            // Art. 190 figures 3 and 7. The longitudinal white strokes are
            // at the traffic side. No red kerb crosses a parking space.
            float x=curb+.05f;
            if(scooters)
            {
                Paint(a,b,x-.05f,x+.05f);
                for(int i=0;i<=10;i++)
                {
                    float d=a+1.1f*i;
                    Paint(d-.05f,d+.05f,x+.05f,curb+BayDepth);
                }
            }
            else
            {
                for(int i=0;i<=3;i++)
                {
                    float d=a+1.5f+6*i;
                    Paint(d-(i==0 ? .05f : 1),d+(i==3 ? .05f : 1),x-.05f,x+.05f);
                    Paint(d-.05f,d+.05f,x+.05f,x+1);
                }
            }
            Paint(start-2,start,curb,curb+.10f,NoParking);
            Paint(end,end+2,curb,curb+.10f,NoParking);
            ParkingSign(start-.75f,side,curb,1,scooters);
            ParkingSign(end+.75f,side,curb,-1,scooters);

            void Paint(float u,float v,float left,float right,int color=Stripe)
            {
                Strip(u,v,side<0 ? -right : left,side<0 ? -left : right,color,.135f);
            }

            void Span(float u,float v,float open,float close)
            {
                for(int i=ribbon.Next(u);i<ribbon.Count && ribbon.Distance(i)<v;i++)
                {
                    float d=ribbon.Distance(i);
                    Section(d,open+(close-open)*(d-u)/(v-u));
                }
                Section(v,close);
            }

            // Construct the actual cut-out. Keep outer vertices at the lot
            // line and share the inner vertices with the road at each station.
            void Section(float d,float depth)
            {
                var row=ribbon.At(d);
                int k=Vertices.Count;
                float lip=curb+depth;
                void At(float offset,int color,float lift) => Add(row.Offset(side*offset),lift,color);
                At(curb,Asphalt,0);
                At(curb+depth*.5f,Asphalt,0);
                At(lip,Asphalt,0);
                for(int j=0;j<=WalkBands;j++)
                    At(lip+(half-lip)*j/WalkBands,Sidewalk,j==0 ? 0 : .11f);
                At(lip,NoParking,.15f);
                At(lip+.10f,NoParking,.15f);
                if(last>=0)
                {
                    for(int j=0;j<2;j++) Join(j,previous>0,depth>0);
                    for(int j=0;j<WalkBands;j++) Join(3+j,true,true);
                    if(previous!=depth) Join(4+WalkBands,true,true);
                }
                last=k;
                previous=depth;

                void Join(int offset,bool before,bool after)
                {
                    int u=last+offset,v=k+offset;
                    if(before) Face(u,side>0 ? u+1 : v,side>0 ? v : u+1);
                    if(after) Face(v+1,side>0 ? v : u+1,side>0 ? u+1 : v);
                }
            }
        }
    }
}
