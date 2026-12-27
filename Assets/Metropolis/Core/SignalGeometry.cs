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
                int color=aspect==SignalAspect.Green ? 0x21ffa1 : aspect==SignalAspect.Yellow ? 0xffc122 : 0xff3529;

                Box(pole,.38f,0,.42f,.96f,.42f,0x344149);
                Box(pole,3.3f,0,.19f,5.5f,.19f,0x849395);
                Box(pole,1.02f,0,.23f,.16f,.23f,0xe8b549);
                Box((pole+head)*.5f,5.82f,0,pole-head+.28f,.17f,.2f,0x66787d);
                Box(head,5.51f,0,.16f,.7f,.16f,0x495660);
                Box(head,5.08f,0,2.78f,1.09f,.56f,0x303b43);
                Box(head,5.08f,.28f,2.68f,.99f,.05f,0xadb5a8);
                Box(head,5.08f,.31f,2.6f,.91f,.05f,0x141f25);
                Box(head,5.63f,.06f,2.52f,.09f,.62f,color,true);
                for(int lens=0;lens<3;lens++)
                {
                    float x=head+(lens-1)*.85f;
                    bool lit=(int)aspect==lens;
                    Disc(x,.34f,.396f,0x455158,false);
                    Disc(x,.36f,.336f,lit ? color : 0x1e282f,lit);
                }

                void Point(float x,float y,float z,int rgb,bool lit) =>
                    Vertices.Add(new Vertex(origin+right*x-forward*z,ground+y,rgb,255,emissive:lit));

                void Disc(float x,float z,float radius,int rgb,bool lit)
                {
                    const int sides=12;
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
