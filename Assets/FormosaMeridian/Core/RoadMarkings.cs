using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public sealed partial class RoadGeometry
    {
        // Local x is to the driver's right, y is ahead. Project every point
        // onto the same road section as the asphalt, including bridge decks.
        readonly struct Stencil
        {
            readonly RoadGeometry mesh;
            readonly float station,side;
            readonly int direction,color;
            readonly V scale;
            public Stencil(RoadGeometry mesh,float station,int direction,float side,int color=Stripe,
                float width=1,float length=1)
            {
                this.mesh=mesh; this.station=station; this.side=side;
                this.direction=direction; this.color=color;
                scale=new V(width,length);
            }

            void Vertex(V p)
            {
                p*=scale;
                var row=mesh.ribbon.At(station-direction*p.Y);
                mesh.Add(row.Offset(direction*(side+p.X)),mesh.level+.17f,color,255,row.Deck);
            }

            public void Face(V a,V b,V c)
            {
                int k=mesh.Vertices.Count;
                Vertex(a); Vertex(b); Vertex(c);
                mesh.Triangle(k,k+1,k+2);
            }

            public void Quad(V a,V b,V c,V d)
            {
                int k=mesh.Vertices.Count;
                Vertex(a); Vertex(b); Vertex(c); Vertex(d);
                mesh.Triangle(k,k+1,k+2); mesh.Triangle(k,k+2,k+3);
            }

            public void Line(V a,V b,float width)
            {
                V v=Normal(V.Normalize(b-a))*(width*.5f);
                Quad(a-v,b-v,b+v,a+v);
            }

            public void Arc(V centre,float x,float y,float start,float end,float width,int steps=10)
            {
                V size=new V(x,y);
                V u=Unit(start);
                for(int i=1;i<=steps;i++)
                {
                    V v=Unit(start+(end-start)*i/steps);
                    V inset=size-new V(width);
                    Quad(centre+u*size,centre+v*size,centre+v*inset,centre+u*inset);
                    u=v;
                }
            }
        }

        // A raised kerb follows the ribbon even on a bridge. End the island
        // before the pedestrian landing and leave space around each sign.
        void Median(float start,float stop,bool near,bool far)
        {
            if(stop<=start) return;
            const float radius=2;
            const int rim=0xd4cbb8;
            bool round=stop-start>=2*radius+.5f;
            float a=round && near ? start+radius : start;
            float b=round && far ? stop-radius : stop;
            Strip(a,b,-1.8f,1.8f,0x80a361,.16f);
            foreach(int side in Sides)
            {
                Strip(a,b,side*1.9f-.1f,side*1.9f+.1f,rim,.16f);
                // Art. 165: separate yellow lines, 15 cm clear of the kerb.
                Strip(start,stop,side*2.2f-.05f,side*2.2f+.05f,Yellow,.13f);
            }
            if(round && near) End(a,-1);
            if(round && far) End(b,1);

            void End(float station,int direction)
            {
                var centre=ribbon.At(station);
                int origin=Vertices.Count;
                Add(centre.Centre,level+.16f,0x80a361,255,centre.Deck);
                for(int i=0;i<=12;i++)
                {
                    V u=Unit(i*MathF.PI/12);
                    int k=Vertices.Count;
                    Rim(1.8f,0x80a361); Rim(1.8f,rim); Rim(radius,rim);
                    if(i==0) continue;
                    Triangle(origin,k-3,k);
                    Triangle(k-2,k-1,k+1); Triangle(k+1,k-1,k+2);
                    void Rim(float span,int rgb)
                    {
                        var row=ribbon.At(station+direction*u.Y*span);
                        Add(row.Offset(direction*u.X*span),level+.16f,rgb,255,row.Deck);
                    }
                }
                if(centre.Deck.Weight==0 && stop-start>=8)
                    KeepRight(centre.Centre,-Normal(V.Normalize(centre.Across))*direction);
            }
        }

        void ApproachMarkings(RoadNetwork graph,RoadEdge edge,RoadNode node,float station,int sign,RoadApproach layout)
        {
            var spec=edge.Path.Spec;
            float half=spec.Width*.5f, curb=half*Curb, width=half*RoadSpec.EdgeStripe;
            float inner=edge.Path.Kind==RoadKind.Boulevard ? 2.25f : .15f;
            float divider=half*RoadSpec.Divider(edge.Path.Kind);
            float outerLane=((spec.Lanes==4 ? divider : inner)+width)*.5f;

            float At(float distance) => station+sign*distance;
            void Paint(float a,float b,float left,float right,int rgb=Stripe,float lift=.16f)
            {
                if(sign>0) Strip(At(a),At(b),left,right,rgb,lift);
                else Strip(At(b),At(a),-right,-left,rgb,lift);
            }

            // Art. 185: one continuous pedestrian path from curb to curb.
            // Fit an integer number of bars, never a partial stripe at one end.
            if(layout.Crossing)
            {
                float start=RoadApproach.WalkStart;
                if(edge.Path.Kind!=RoadKind.Alley)
                    Paint(start,layout.WalkEnd,-curb,curb,CrossingGreen,.14f);
                int bars=(int)MathF.Floor(2*curb);
                for(int i=0;i<bars;i++)
                {
                    float x=i-(bars-1)*.5f;
                    Paint(start,layout.WalkEnd,x-.2f,x+.2f,Stripe,.21f);
                }
                // Three transverse guide lines join the tactile pads on long walks.
                if(spec.Lanes==4)
                    for(int i=-1;i<=1;i++)
                    {
                        float d=(start+layout.WalkEnd)*.5f+i*.10f;
                        Paint(d-.025f,d+.025f,-curb,curb,Stripe,.215f);
                    }
                // Tactile warning tiles at the two sidewalk landings.
                foreach(int side in Sides)
                {
                    float u=(curb+.28f)*side;
                    for(float d=start+.05f;d+.28f<=layout.WalkEnd;d+=.3f)
                        Paint(d,d+.28f,u-.14f,u+.14f,0xe3af58,.145f);
                }
            }
            if(edge.Path.Kind!=RoadKind.Alley || node.HasStopSign)
            {
                float run=Math.Min(18,layout.Available*.5f);
                Paint(0,run,curb,curb+.10f,NoParking,.15f);
                Paint(0,run,-curb-.10f,-curb,NoParking,.15f);
            }

            if(node.HasStopSign && edge.Path.Kind==RoadKind.Street)
            {
                if(layout.Available>=68)
                    Slow(new Stencil(this,At(30),sign,outerLane,Stripe,.35f,.60f));
                return;
            }
            if(layout.Yield)
            {
                // Art. 172: the paired dashed line is only used without a crossing.
                if(!layout.Crossing && layout.Available>=2)
                    for(float x=inner+.2f;x+.6f<width;x++)
                    {
                        Paint(0,.3f,x,x+.6f);
                        Paint(.6f,.9f,x,x+.6f);
                    }
                if(layout.Available>=2*(layout.WalkEnd+5.25f))
                {
                    float d=At(layout.Crossing ? layout.WalkEnd+3.75f : 4.65f);
                    YieldTriangle(new Stencil(this,d,sign,outerLane));
                    if(spec.Lanes==4) YieldTriangle(new Stencil(this,d,sign,(inner+divider)*.5f));
                }
                if(layout.Available>=68)
                    Slow(new Stencil(this,At(30),sign,outerLane,Stripe,.35f,.60f));
                return;
            }
            if(!layout.StopLine) return;

            Paint(layout.BarStart,layout.BarStart+RoadApproach.BarWidth,inner,width);
            if(node.HasStopSign)
            {
                var row=ribbon.At(At(layout.BarStart+RoadApproach.BarWidth*.5f));
                StopSign(row.Offset(sign*(curb+.88f)),-sign*Normal(V.Normalize(row.Across)));
                StopWord(new Stencil(this,At(layout.PaintEnd+3.5f),sign,outerLane));
                return;
            }
            if(layout.Box)
            {
                // Art. 174-2: a scooter stop box behind the line. No cars queue here.
                float front=layout.BarStart+RoadApproach.BarWidth, back=layout.PaintEnd;
                // Use the adjacent stop line as the front boundary.
                Paint(back-.2f,back,inner,width);
                Paint(front,back-.2f,inner,inner+.10f);
                Paint(front,back-.2f,width-.10f,width);
                Scooter(new Stencil(this,At((front+back)*.5f),sign,(inner+width)*.5f));
            }
            if(layout.Available*.5f>=layout.PaintEnd+8)
            {
                var turns=RoadApproach.Allowed(graph,node,edge);
                float d=At(layout.PaintEnd+6.5f);
                if(spec.Lanes==4)
                {
                    Arrow(new Stencil(this,d,sign,(inner+divider)*.5f),turns&~Movements.Right);
                    Arrow(new Stencil(this,d,sign,outerLane),turns&~Movements.Left);
                }
                else if(edge.Path.Kind!=RoadKind.Alley)
                    Arrow(new Stencil(this,d,sign,outerLane),turns);
            }
            // Art. 179: drivers leaving a signal see the next section's limit.
            if(layout.Available>=60)
                Speed(new Stencil(this,At(24),-sign,outerLane,Yellow,.5f,2.5f/3.6f),spec.Speed);
        }

        static void YieldTriangle(Stencil p)
        {
            // Art. 172: 1.20 x 3.00 m, 60 cm head, 15 cm sides.
            V a=new V(-.6f,1.5f), b=new V(.6f,1.5f), c=new V(0,-1.5f);
            V u=new V(-.327f,.9f), v=new V(.327f,.9f), w=new V(0,-.735f);
            p.Quad(a,b,v,u); p.Quad(b,c,w,v); p.Quad(c,a,u,w);
        }

        static void Arrow(Stencil p,Movements turns)
        {
            if(turns==Movements.None) return;
            bool ahead=(turns&Movements.Through)!=0;
            bool split=(turns&(Movements.Left|Movements.Right))!=0;
            // Art. 188, figures 1-5. A 5 m straight or curved arrow.
            // Combined arrows put a shorter curved branch below the tip.
            float stem=ahead && split ? .30f : .20f;
            float start=ahead ? .4f : (turns==(Movements.Left|Movements.Right) ? 1.4f : 2.7f);
            p.Line(V.Zero,new V(0,ahead ? 2.85f : start),stem);
            if(ahead)
            {
                float edge=split ? 2.7f : 2.4f;
                V tip=new V(0,5);
                p.Face(new V(-.45f,edge),new V(0,edge+.1f),tip);
                p.Face(new V(0,edge+.1f),new V(.45f,edge),tip);
            }
            foreach(int side in Sides)
            {
                if((turns&(side<0 ? Movements.Left : Movements.Right))==0) continue;
                V Point(float x,float y) => new V(x*side,start+y);
                V a=Point(-stem*.5f,0),b=Point(stem*.5f,0);
                for(int i=1;i<=8;i++)
                {
                    float t=i/8f;
                    V c=Point(1.45f*t*t*.5f-stem*.5f*(1-t),1.5f*t);
                    V d=Point(.725f*t*t+stem*.5f*(1-t),1f*t);
                    p.Quad(a,b,d,c);
                    a=c; b=d;
                }
                V tip=Point(1.2f,1.55f);
                p.Face(Point(.55f,2.3f),tip,a);
                p.Face(a,tip,b);
                p.Face(b,tip,Point(.725f,.10f));
            }
        }

        // Original vector stencils. The markings are built once per edited
        // road batch and need neither a font atlas nor individual scene objects.
        static void Scooter(Stencil p)
        {
            const float tau=2*MathF.PI;
            foreach(int side in Sides)
                p.Arc(new V(.90f*side,-.66f),.43f,.43f,0,tau,.17f,16);
            p.Arc(new V(-.2f,.91f),.30f,.30f,0,tau,.29f,14);
            p.Line(new V(-.42f,.14f),new V(-.25f,.59f),.36f);
            p.Line(new V(-.34f,.46f),new V(.12f,.18f),.17f);
            p.Line(new V(.08f,.18f),new V(.62f,.23f),.17f);
            p.Line(new V(.56f,.44f),new V(.9f,-.66f),.18f);
            p.Line(new V(.44f,.44f),new V(.78f,.44f),.16f);
            p.Quad(new V(-1.26f,.09f),new V(-.31f,.09f),new V(-.08f,-.45f),new V(-.97f,-.24f));
            p.Line(new V(-.38f,.05f),new V(.18f,-.17f),.23f);
            p.Line(new V(.12f,-.1f),new V(.21f,-.55f),.20f);
            p.Line(new V(-.87f,-.53f),new V(.43f,-.53f),.21f);
            p.Line(new V(.39f,-.55f),new V(.64f,-.16f),.18f);
        }

        static void Speed(Stencil p,int limit)
        {
            const float pi=MathF.PI;
            void Bar(float x,float y,float u,float v) => p.Line(new V(x,y),new V(u,v),.19f);
            // The catalogue has 20, 40 and 50 km/h cross sections.
            p.Arc(new V(.54f,1.18f),.44f,.62f,0,pi,.19f);
            p.Arc(new V(.54f,-1.18f),.44f,.62f,pi,2*pi,.19f);
            Bar(.195f,-1.18f,.195f,1.18f); Bar(.885f,-1.18f,.885f,1.18f);
            if(limit==20)
            {
                p.Arc(new V(-.54f,1.18f),.44f,.62f,0,pi,.19f);
                Bar(-.195f,1.21f,-.195f,.72f);
                Bar(-.195f,.78f,-.89f,-1.59f);
                Bar(-.93f,-1.54f,-.93f,-1.8f);
                Bar(-1,-1.70f,-.1f,-1.70f);
            }
            else if(limit==40)
            {
                Bar(-.31f,1.79f,-.31f,-1.8f);
                Bar(-.31f,1.77f,-.96f,-.42f);
                Bar(-1.04f,-.45f,-.06f,-.45f);
            }
            else
            {
                Bar(-.98f,1.70f,-.10f,1.70f);
                Bar(-.885f,1.7f,-.885f,.22f);
                p.Arc(new V(-.54f,.22f),.44f,.53f,0,pi,.19f);
                Bar(-.195f,.22f,-.195f,-1.18f);
                p.Arc(new V(-.54f,-1.18f),.44f,.62f,pi,2*pi,.19f);
            }
        }

        static void Slow(Stencil p)
        {
            void Bar(float x,float y,float a,float b) => p.Line(new V(x,y),new V(a,b),.13f);
            void Frame(float x,float y,float u,float v)
            {
                Bar(x-.06f,y,u+.06f,y); Bar(x-.06f,v,u+.06f,v);
                Bar(x,y,x,v); Bar(u,y,u,v);
            }
            // 慢
            Bar(-1.04f,-2,-1.04f,2); Bar(-1.26f,1.21f,-1.38f,.20f); Bar(-.88f,1.26f,-.74f,.77f);
            Frame(-.39f,.8f,1.08f,1.89f); Bar(-.39f,1.35f,1.08f,1.35f);
            Frame(-.58f,-.27f,1.28f,.51f); Bar(.03f,-.27f,.03f,.51f); Bar(.65f,-.27f,.65f,.51f);
            Bar(-.54f,-.58f,1.14f,-.58f); Bar(1.08f,-.58f,.68f,-1.23f);
            Bar(.71f,-1.2f,.14f,-1.63f); Bar(.17f,-1.6f,-.69f,-2.01f);
            Bar(-.36f,-.58f,.12f,-1.28f); Bar(.08f,-1.24f,.54f,-1.63f);
            Bar(.5f,-1.61f,1.36f,-2);
        }
    }
}
