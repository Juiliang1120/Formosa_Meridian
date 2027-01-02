using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public sealed partial class RoadGeometry
    {
        // Arts. 201 and 221. Each approach sees two matching faces. Positive
        // x points to the driver's right. The far head is on the left.
        public void RenderSignals(TrafficSimulation flow)
        {
            Clear();
            for(int i=0;i<flow.SignalCount;i++)
            {
                var lane=flow.SignalLane(i,out float distance);
                var path=lane.Edge.Path;
                float bar=distance-flow.StopBarOffset(i);
                V incoming=lane.Heading(bar), near=path.At(lane.Station(bar));
                int other=flow.OppositeSignal(i);
                bool far=false;
                if(other>=0)
                {
                    var opposite=flow.SignalLane(other,out float end);
                    end-=flow.StopBarOffset(other);
                    V span=opposite.Edge.Path.At(opposite.Station(end))-near;
                    V forward=-opposite.Heading(end);
                    far=V.Dot(incoming,forward)>.9f && V.Dot(span,incoming)>=10 && V.Dot(span,forward)>=10;
                }
                // A matched pair uses a single mast at each stop bar. The
                // opposite face shares its support with the near repeater.
                float half=path.Spec.Width*.5f;
                if(far)
                    SignalHead(near,-incoming,half,-1,path.Level,flow.SignalTurns(other),flow.SignalAt(other),true);
                else
                {
                    V mount=FarMount(flow,i,near,incoming,half);
                    SignalHead(mount,incoming,half,-1,path.Level,flow.SignalTurns(i),flow.SignalAt(i),false);
                }
                SignalHead(near,incoming,half,1,path.Level,flow.SignalTurns(i),flow.SignalAt(i),far);
            }
        }

        // The stem of a T has no opposite mast to share. Intersect the
        // intended pole line with the actual sidewalk on the far side.
        // On a fan of skew arms the ray may look down another road. In
        // that case put the second face on the near left, never on asphalt.
        V FarMount(TrafficSimulation flow,int index,V near,V incoming,float half)
        {
            var node=flow.SignalNode(index);
            int first=index;
            while(first>0 && flow.SignalNode(first-1)==node) first--;
            arms.Clear();
            for(int i=first;i<first+node.Degree;i++)
            {
                var edge=flow.SignalLane(i,out _).Edge;
                arms.Add(new RoadMouth(edge.Outgoing(node),node.Point,edge.Trim(node)));
            }
            arms.Sort((a,b)=>a.Angle.CompareTo(b.Angle));
            V left=Normal(incoming), ray=near+left*(half*Curb+.42f);
            float min=Math.Max(10,V.Dot(node.Point-near,incoming));
            for(int i=0;i<arms.Count;i++)
            {
                var a=arms[i];
                var b=arms[(i+1)%arms.Count];
                int steps=a.Steps(b,node.Point);
                V start=a.Side(Curb);
                for(int j=1;j<=steps;j++)
                {
                    float t=j/(float)steps;
                    V end=a.Corner(b,node.Point,Curb,t);
                    V outside=a.Corner(b,node.Point,1,t);
                    V point=V.Lerp(end,outside,.42f/Math.Max(.84f,V.Distance(end,outside)));
                    if(j==1) start=V.Lerp(start,a.Side(1),.42f/((1-Curb)*a.Half));
                    float x=V.Dot(start-ray,left), y=V.Dot(point-ray,left);
                    if(x*y<=0 && Math.Abs(x-y)>.001f)
                    {
                        float d=V.Dot(V.Lerp(start,point,x/(x-y))-ray,incoming);
                        if(d>=min) return near+incoming*d;
                    }
                    start=point;
                }
            }
            return near;
        }

        void SignalHead(V origin,V forward,float half,int side,int height,Movements turns,SignalAspect aspect,bool both)
        {
            V right=new V(forward.Y,-forward.X);
            float pole=(half*Curb+.42f)*side, head=half*.38f*side;
            V foot=origin+right*pole, centre=origin+right*head;
            float ground=map.Surface(foot.X,foot.Y)+height+.28f;
            float rise=map.Surface(centre.X,centre.Y)+height+.28f-ground;
            const float axis=5.16f;
            const int housing=0x174038, visor=0x12372e, green=0x21ffa1;
            bool left=(turns&Movements.Left)!=0, straight=(turns&Movements.Through)!=0;
            bool turnRight=(turns&Movements.Right)!=0;
            bool circular=!left && straight && turnRight;
            int lenses=2+(left ? 1 : 0)+(straight ? 1 : 0)+(turnRight && !circular ? 1 : 0);
            float extent=.205f*lenses+.055f;
            bool arrow=aspect==SignalAspect.Left;
            int color=aspect==SignalAspect.Green ? green : aspect==SignalAspect.Yellow ? 0xffc122 : 0xff3529;

            if(!both || side<0)
            {
                // Galvanised tapered mast, anchor plate, collars and gusset.
                Box(pole,.14f,0,.55f,.26f,.55f,0x596368);
                for(int k=0;k<4;k++)
                    Box(pole+((k&1)==0 ? -.21f : .21f),.3f,(k<2 ? -.21f : .21f),.065f,.085f,.065f,0xa6afb0);
                Mast(.24f,.21f,.88f,.17f,0x35424a);
                Mast(.88f,.17f,.98f,.115f,0x606e72);
                Mast(.98f,.115f,6.05f+rise,.074f,0x88999c);
                Mast(1.09f,.122f,1.23f,.122f,0xf2bd54);
                Mast(5.68f+rise,.12f,5.96f+rise,.12f,0x46545b);
                Mast(6.05f+rise,.10f,6.11f+rise,0,0xc1ceca);
                ground+=rise;
                float end=head-side*(both ? .81f : extent*.75f);
                Box((pole+end)*.5f,5.85f,0,Math.Abs(pole-end)+.19f,.14f,.16f,0x63757b);
                Box((pole+end)*.5f,5.93f,0,Math.Abs(pole-end)+.19f,.025f,.16f,0xa0aeae);
                int brace=Vertices.Count;
                Box(pole-.58f*side,5.38f,0,1.16f,.08f,.08f,0x596a72);
                for(int k=0;k<8;k++)
                {
                    var v=Vertices[brace+k];
                    Vertices[brace+k]=new Vertex(v.Point,v.Y+((k&1)==0 ? .46f : -.46f)*side,v.Rgb,255);
                }
            }
            else ground+=rise;
            if(both) origin-=forward*.235f;
            for(int bracket=-1;bracket<=1;bracket+=2)
            {
                float x=head+bracket*extent*.62f;
                Box(x,5.51f,-.17f,.08f,.62f,.08f,0x475760);
                Box(x,5.82f,both ? -.20f : -.06f,.10f,.15f,both ? .20f : .3f,0x455059);
            }
            Panel(extent,.26f,-.135f,.13f,housing);
            Panel(extent-.02f,.24f,.13f,.15f,0x698a79);
            Panel(extent-.04f,.22f,.15f,.165f,0x0c241d);

            // Art. 203, horizontal order. Only fit movements that exist.
            // A circular green must never invite a protected left turn.
            int slot=0;
            Lens(aspect==SignalAspect.Red || arrow,0xff3529);
            Lens(aspect==SignalAspect.Yellow,0xffc122);
            if(left) Lens(arrow,green,Movements.Left);
            if(circular) Lens(aspect==SignalAspect.Green,green);
            else
            {
                if(straight) Lens(aspect==SignalAspect.Green,green,Movements.Through);
                if(turnRight) Lens(aspect==SignalAspect.Green,green,Movements.Right);
            }

            // A small top repeater keeps phase changes readable when looking
            // down at the city. It is separate from the 30 cm driver lenses.
            Box(head,5.44f,.28f,2*extent,.045f,.53f,housing);
            Box(head,5.47f,.39f,2*extent-.06f,.025f,.25f,color,true);
            if(left)
            {
                float x=head+(2-(lenses-1)*.5f)*.41f;
                int ink=arrow ? green : 0x21392f;
                Box(x,5.46f,.12f,.84f,.04f,.44f,0x0b231e);
                Box(x+.09f,5.49f,.12f,.52f,.022f,.12f,ink,arrow);
                int tip=Vertices.Count;
                Point(x-.38f,5.502f,.12f,ink,arrow);
                Point(x-.08f,5.502f,.30f,ink,arrow);
                Point(x-.08f,5.502f,-.06f,ink,arrow);
                Triangle(tip,tip+1,tip+2);
            }

            void Lens(bool lit,int light,Movements direction=Movements.None)
            {
                float x=head+(slot++-(lenses-1)*.5f)*.41f;
                Box(x,axis,-.153f,.355f,.38f,.04f,housing);
                for(int j=-1;j<=1;j++) Box(x,axis+.07f*j,-.18f,.23f,.018f,.025f,0x294f40);
                Disc(x,.168f,.175f,0x487267,false);
                Disc(x,.171f,.164f,0x061718,false);
                if(direction==Movements.None)
                {
                    Disc(x,.175f,.15f,lit ? light : 0x263239,lit);
                    int centreColor=light==green ? 0x59ffbc : light==0xff3529 ? 0xff5740 : 0xffdb62;
                    Disc(x,.178f,.122f,lit ? centreColor : 0x202a30,lit);
                }
                else
                {
                    Disc(x,.175f,.15f,0x102323,false);
                    V u=direction==Movements.Through ? V.UnitY : direction==Movements.Left ? -V.UnitX : V.UnitX;
                    void Mark(float along,float across)
                    {
                        V p=u*along+Normal(u)*across;
                        Point(x+p.X,axis+p.Y,.18f,lit ? green : 0x2b4137,lit);
                    }
                    int k=Vertices.Count;
                    Mark(-.12f,-.026f); Mark(.023f,-.026f); Mark(.023f,.026f); Mark(-.12f,.026f);
                    Mark(.02f,-.09f); Mark(.132f,0); Mark(.02f,.09f);
                    Triangle(k,k+1,k+2); Triangle(k,k+2,k+3); Triangle(k+4,k+5,k+6);
                }
                // Non-reflective dark-green hood, open at the bottom.
                int first=Vertices.Count;
                for(int j=0;j<=12;j++)
                {
                    float angle=(j-1)*MathF.PI/10;
                    float u=MathF.Cos(angle),v=MathF.Sin(angle);
                    float z=.25f+.21f*v;
                    Point(x+.178f*u,axis+.178f*v,.165f,visor,false);
                    Point(x+.178f*u,axis+.178f*v,z,housing,false);
                    Point(x+.165f*u,axis+.165f*v,z,0x37614e,false);
                    Point(x+.165f*u,axis+.165f*v,.168f,0x091914,false);
                    if(j>0) for(int a=first+(j-1)*4;a<first+j*4-1;a++)
                    {
                        Triangle(a,a+1,a+4); Triangle(a+1,a+5,a+4);
                    }
                }
            }

            void Mast(float low,float bottom,float high,float top,int rgb)
            {
                int start=Vertices.Count;
                for(int j=0;j<10;j++)
                {
                    float a=j*MathF.PI*.2f,u=MathF.Cos(a),v=MathF.Sin(a);
                    int tint=u<-.4f ? rgb-0x171717 : u>.4f ? rgb+0x0c0c0c : rgb;
                    Point(pole+bottom*u,low,bottom*v,tint,false);
                    Point(pole+top*u,high,top*v,tint,false);
                    int k=start+2*j,m=start+2*((j+1)%10);
                    Triangle(k,m,k+1); if(top>0) Triangle(k+1,m,m+1);
                }
            }

            void Panel(float w,float h,float back,float face,int rgb)
            {
                int first=Vertices.Count;
                for(int j=0;j<8;j++)
                {
                    float x=head+(j<2 || j>=6 ? 1 : -1)*(w-((j+1)%4<2 ? 0 : .05f));
                    float y=axis+(j<4 ? 1 : -1)*(h-((j+1)%4<2 ? .09f : 0));
                    Point(x,y,back,rgb,false); Point(x,y,face,rgb,false);
                    int k=first+2*j,m=first+2*((j+1)%8);
                    Triangle(k,m,k+1); Triangle(m,m+1,k+1);
                    if(j>=2) { Triangle(first,k-2,k); Triangle(first+1,k+1,k-1); }
                }
            }

            void Point(float x,float y,float z,int rgb,bool lit) =>
                Vertices.Add(new Vertex(origin+right*x-forward*z,ground+y,rgb,255,emissive:lit));

            void Disc(float x,float z,float radius,int rgb,bool lit)
            {
                const int sides=16;
                int start=Vertices.Count;
                Point(x,axis,z,rgb,lit);
                for(int k=0;k<sides;k++)
                {
                    float angle=k*(2*MathF.PI/sides);
                    Point(x+radius*MathF.Cos(angle),axis+radius*MathF.Sin(angle),z,rgb,lit);
                    Triangle(start,start+1+k,start+1+(k+1)%sides);
                }
            }

            void Box(float x,float y,float z,float w,float h,float d,int rgb,bool lit=false)
            {
                int start=Vertices.Count;
                for(int k=0;k<8;k++)
                    Point(x+((k&1)==0 ? -w:w)*.5f,y+((k&2)==0 ? -h:h)*.5f,
                        z+((k&4)==0 ? -d:d)*.5f,rgb,lit);
                Quad(0,1,3,2); Quad(4,6,7,5);
                Quad(0,4,5,1); Quad(2,3,7,6);
                Quad(0,2,6,4); Quad(1,5,7,3);
                void Quad(int a,int b,int c,int e)
                {
                    Triangle(start+a,start+b,start+c);
                    Triangle(start+a,start+c,start+e);
                }
            }
        }
    }
}
