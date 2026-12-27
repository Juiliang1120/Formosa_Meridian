using System;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public sealed partial class RoadGeometry
    {
        // One batch for every approach. Local x runs toward the curb, z faces
        // oncoming drivers. The top strip repeats the light for the map camera.
        public void RenderSignals(TrafficSimulation flow)
        {
            Clear();
            for(int i=0;i<flow.SignalCount;i++)
            {
                var lane=flow.SignalLane(i,out float distance);
                var path=lane.Edge.Path;
                V forward=lane.Heading(distance);
                V right=new V(forward.Y,-forward.X);
                V origin=path.At(lane.Station(distance));
                float half=path.Spec.Width*.5f;
                float pole=half*.86f, head=half*.38f;
                V foot=origin+right*pole;
                float ground=map.Surface(foot.X,foot.Y)+path.Level+.28f;
                var aspect=flow.SignalAt(i);
                bool arrow=aspect==SignalAspect.Left;
                int color=aspect==SignalAspect.Green ? 0x21ffa1 : aspect==SignalAspect.Yellow ? 0xffc122 : 0xff3529;

                // Galvanised tapered mast, anchor plate, collars and gusset.
                Box(pole,.14f,0,.55f,.26f,.55f,0x596368);
                for(int k=0;k<4;k++)
                    Box(pole+((k&1)==0 ? -.21f : .21f),.3f,(k<2 ? -.21f : .21f),.065f,.085f,.065f,0xa6afb0);
                Mast(.24f,.21f,.88f,.17f,0x35424a);
                Mast(.88f,.17f,.98f,.115f,0x606e72);
                Mast(.98f,.115f,6.05f,.074f,0x88999c);
                Mast(1.09f,.122f,1.23f,.122f,0xf2bd54);
                Mast(5.68f,.12f,5.96f,.12f,0x46545b);
                Mast(6.05f,.10f,6.11f,0,0xc1ceca);
                Box((pole+head-.74f)*.5f,5.84f,0,pole-head+.99f,.17f,.18f,0x63757b);
                Box((pole+head-.74f)*.5f,5.93f,0,pole-head+.99f,.025f,.19f,0xa0aeae);
                int brace=Vertices.Count;
                Box(pole-.66f,5.32f,0,1.32f,.09f,.10f,0x596a72);
                for(int k=0;k<8;k++)
                {
                    var v=Vertices[brace+k];
                    Vertices[brace+k]=new Vertex(v.Point,v.Y+((k&1)==0 ? .49f : -.49f),v.Rgb,255);
                }
                // Three service doors and two saddle brackets behind the backplate.
                for(int bracket=-1;bracket<=1;bracket+=2)
                {
                    Box(head+bracket*.65f,5.56f,-.18f,.105f,.64f,.115f,0x475760);
                    Box(head+bracket*.65f,5.82f,-.06f,.15f,.25f,.36f,0x455059);
                }
                Panel(1.39f,.55f,-.23f,.24f,0x35444b);
                Panel(1.35f,.51f,.24f,.27f,0xbac6bd);
                Panel(1.31f,.47f,.27f,.31f,0x111b21);
                Box(head,5.65f,.11f,2.36f,.055f,.26f,color,true);
                // The main light stays red while the fourth lens releases
                // left turns. Repeat the arrow on top for the planning camera.
                if(flow.LeftLens(i))
                {
                    float x=head-1.92f;
                    Box(x,5.08f,0,1.06f,1.08f,.59f,0x18262d);
                    Disc(x,.32f,.45f,0x607077,false);
                    Disc(x,.35f,.41f,0x0e181e,false);
                    int light=arrow ? 0x21ffa1 : 0x304641;
                    Box(x+.11f,5.08f,.377f,.46f,.145f,.035f,light,arrow);
                    int tip=Vertices.Count;
                    Point(x-.36f,5.08f,.40f,light,arrow);
                    Point(x-.02f,5.36f,.40f,light,arrow);
                    Point(x-.02f,4.80f,.40f,light,arrow);
                    Triangle(tip,tip+1,tip+2);
                    Box(x,5.64f,.08f,1.77f,.12f,1.16f,0x172229);
                    Box(x+.25f,5.72f,.08f,.91f,.04f,.29f,light,arrow);
                    tip=Vertices.Count;
                    Point(x-.81f,5.75f,.08f,light,arrow);
                    Point(x-.13f,5.75f,.57f,light,arrow);
                    Point(x-.13f,5.75f,-.41f,light,arrow);
                    Triangle(tip,tip+1,tip+2);
                }
                for(int lens=0;lens<3;lens++)
                {
                    float x=head+(lens-1)*.85f;
                    bool lit=arrow ? lens==0 : (int)aspect==lens;
                    Box(x,5.08f,-.26f,.77f,.85f,.08f,0x212e36);
                    for(int j=-1;j<=1;j++)
                        Box(x,5.06f+.12f*j,-.31f,.46f,.035f,.035f,0x47565c);
                    Disc(x,.325f,.395f,0x607077,false);
                    Disc(x,.34f,.365f,0x0e181e,false);
                    Disc(x,.36f,.31f,lit ? color : 0x263239,lit);
                    Disc(x,.375f,.245f,lit ? (lens==0 ? 0xff5740 : lens==1 ? 0xffdb62 : 0x59ffbc) : 0x202a30,lit);
                    // Rolled visor lip and a shaded inner face, open at the bottom.
                    int first=Vertices.Count;
                    for(int j=0;j<=12;j++)
                    {
                        float angle=(j-1)*MathF.PI/10;
                        float u=MathF.Cos(angle),v=MathF.Sin(angle);
                        float z=.47f+.25f*v;
                        Point(x+.38f*u,5.08f+.38f*v,.31f,0x24333b,false);
                        Point(x+.38f*u,5.08f+.38f*v,z,0x45565c,false);
                        Point(x+.35f*u,5.08f+.35f*v,z,0x7c8888,false);
                        Point(x+.35f*u,5.08f+.35f*v,.33f,0x0f181d,false);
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
                        float x=head+(j<2 || j>=6 ? 1 : -1)*(w-((j+1)%4<2 ? 0 : .09f));
                        float y=5.08f+(j<4 ? 1 : -1)*(h-((j+1)%4<2 ? .09f : 0));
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
                    const int sides=24;
                    int start=Vertices.Count;
                    Point(x,5.08f,z,rgb,lit);
                    for(int k=0;k<sides;k++)
                    {
                        float angle=k*(2*MathF.PI/sides);
                        Point(x+radius*MathF.Cos(angle),5.08f+radius*MathF.Sin(angle),z,rgb,lit);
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
}
