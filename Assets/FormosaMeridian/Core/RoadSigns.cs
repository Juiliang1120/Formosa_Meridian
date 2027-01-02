using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public sealed partial class RoadGeometry
    {
        // Signs use local plate coordinates and share the static road batch.
        // The normal faces approaching traffic. A 3 cm metal back closes the rim.
        readonly struct Sign
        {
            readonly RoadGeometry mesh;
            readonly V origin,right,normal;
            readonly float y,size;
            public Sign(RoadGeometry mesh,V origin,V normal,float height,float size,bool striped=false)
            {
                this.mesh=mesh; this.origin=origin; this.normal=normal; this.size=size;
                right=Normal(normal);
                y=mesh.map.Surface(origin.X,origin.Y)+.28f+mesh.level+height;
                var post=new RoadRibbon.Section(origin-normal*.078f,right,default);
                float h=0;
                if(striped)
                {
                    // Art. 20: nine bands of 20 cm at an exposed island nose.
                    for(int i=0;i<9;i++)
                    {
                        mesh.Post(post,0,h,h+.2f,.043f,.043f,i%2==0 ? 0x22292a : 0xffc428);
                        h+=.2f;
                    }
                }
                mesh.Post(post,0,h,height,.043f,.043f,0xafb9bb);
            }

            void Point(V p,float depth,int color) =>
                mesh.Vertices.Add(new Vertex(origin+right*(p.X*size)+normal*depth,y+p.Y*size,color,255));

            public void Triangle(V a,V b,V c,int color,float z)
            {
                int k=mesh.Vertices.Count;
                Point(a,z,color); Point(b,z,color); Point(c,z,color);
                mesh.Triangle(k,k+1,k+2);
            }

            public void Rim(V a,V b)
            {
                int k=mesh.Vertices.Count;
                Point(a,0,0x9da6a2); Point(a,-.03f,0x7e8887);
                Point(b,-.03f,0x7e8887); Point(b,0,0x9da6a2);
                mesh.Triangle(k,k+1,k+2); mesh.Triangle(k,k+2,k+3);
            }

            public void Stroke(V a,V b,float width,int rgb,float depth=.006f)
            {
                V n=Normal(V.Normalize(b-a))*(width*.5f);
                int k=mesh.Vertices.Count;
                Point(a-n,depth,rgb); Point(a+n,depth,rgb);
                Point(b+n,depth,rgb); Point(b-n,depth,rgb);
                mesh.Triangle(k,k+1,k+2); mesh.Triangle(k,k+2,k+3);
            }

            // Share radial joins so the curved strokes do not show slits.
            public void Arc(V centre,float radius,float width,float start,float angle,int steps,int rgb)
            {
                for(int i=0;i<=steps;i++)
                {
                    V d=Unit(start+angle*i/steps);
                    int k=mesh.Vertices.Count;
                    Point(centre+d*(radius-width*.5f),.006f,rgb);
                    Point(centre+d*(radius+width*.5f),.006f,rgb);
                    if(i==0) continue;
                    mesh.Triangle(k-2,k-1,k+1); mesh.Triangle(k-2,k+1,k);
                }
            }
        }

        // Stroke pairs for 停, shared by the octagon and the road stencil.
        static readonly V[] StopGlyph={
            new V(2.6f,9.8f),new V(.3f,6.2f),new V(1.75f,8.4f),new V(1.75f,.1f),
            new V(6,10),new V(6.6f,9),new V(3,8.85f),new V(10,8.85f),
            new V(3.7f,7.45f),new V(9.2f,7.45f),new V(4.1f,7.5f),new V(4.1f,6),
            new V(8.8f,7.5f),new V(8.8f,6),new V(3.7f,5.95f),new V(9.2f,5.95f),
            new V(3.05f,4.6f),new V(9.95f,4.6f),new V(3.45f,4.7f),new V(3.45f,3.45f),
            new V(9.55f,4.7f),new V(9.55f,3.45f),new V(4.45f,3.15f),new V(8.5f,3.15f),
            new V(6.7f,3.1f),new V(6.7f,.65f),new V(6.7f,.65f),new V(5f,.4f)
        };

        // Art. 177: elongated white characters leave two metres to the bar.
        static void StopWord(Stencil p)
        {
            V Point(V v) => (v-new V(5))*new V(.1f,.24f);
            for(int i=0;i<StopGlyph.Length;i+=2)
                p.Line(Point(StopGlyph[i]),Point(StopGlyph[i+1]),.10f);
        }

        // Arts. 57-58, 遵1: 70 cm between opposite vertices, 25 mm white rim.
        void StopSign(V foot,V normal)
        {
            const int white=0xfffdf1;
            float apothem=.35f*MathF.Cos(MathF.PI/8);
            float inset=1-.025f/apothem;
            var sign=new Sign(this,foot,normal,2.1f+apothem,.70f);
            for(int i=0;i<8;i++)
            {
                V a=Unit((i+.5f)*MathF.PI/4)*.5f;
                V b=Unit((i+1.5f)*MathF.PI/4)*.5f;
                sign.Triangle(V.Zero,a,b,0x899291,-.03f);
                sign.Rim(a,b);
                sign.Triangle(V.Zero,a,b,white,0);
                sign.Triangle(V.Zero,a*inset,b*inset,0xd9252c,.003f);
            }
            V Point(V v) => (v-new V(5))*.042f;
            for(int i=0;i<StopGlyph.Length;i+=2)
                sign.Stroke(Point(StopGlyph[i]),Point(StopGlyph[i+1]),.039f,white,.007f);
        }

        // Art. 59, 遵2. A white inverted equilateral triangle with red border.
        void YieldSign(V foot,V normal,float side)
        {
            var sign=new Sign(this,foot,normal,2.1f+.57735f*side,side);
            V a=new V(-.5f,.288675f), b=new V(.5f,.288675f), c=new V(0,-.57735f);
            sign.Triangle(a,b,c,0x899291,-.03f);
            sign.Rim(a,b); sign.Rim(b,c); sign.Rim(c,a);
            sign.Triangle(a,b,c,0xd9252c,0);
            sign.Triangle(a*.75f,b*.75f,c*.75f,0xfffdf1,.003f);

            // 讓, simplified to keep the strokes legible from the stop line.
            void Ink(float x,float y,float u,float v) =>
                sign.Stroke(new V((x-10)*.019f,(12-y)*.016f),new V((u-10)*.019f,(12-v)*.016f),
                    .016f,0x141c20);
            void Box(float x,float y,float u,float v)
            {
                Ink(x,y,u,y); Ink(x,v,u,v); Ink(x,y,x,v); Ink(u,y,u,v);
            }
            Ink(2,1,3,3); Ink(0,4,5.9f,4); Ink(.7f,7,5.4f,7); Ink(.7f,10,5.4f,10);
            Box(1,13,5.1f,19); Ink(12,1,13,2.6f); Ink(6.3f,3,20,3);
            Box(7,5,12,8); Box(14,5,19,8);
            Ink(10,9,10,14.8f); Ink(16,9,16,14.8f);
            Ink(6.7f,10,19.5f,10); Ink(7,12.4f,19,12.4f); Ink(6,14.8f,20,14.8f);
            Ink(12,14.8f,6,18.6f); Ink(10,16.4f,10,21.1f); Ink(10,21.1f,14.1f,19);
            Ink(13,15,16,19.2f); Ink(16,19.2f,19.6f,21.2f); Ink(15.3f,18,19,15.8f);
        }

        static void BlueDisc(Sign sign)
        {
            const float turn=2*MathF.PI/3;
            for(int i=0;i<24;i++)
            {
                V a=Unit(i*turn/8)*.5f,b=Unit((i+1)*turn/8)*.5f;
                sign.Triangle(V.Zero,a,b,0x899291,-.03f);
                sign.Rim(a,b);
                sign.Triangle(V.Zero,a,b,0x1453bb,0);
            }
        }

        // Directional P panels and vehicle plates at each end of a recess.
        // Orient the arrow towards the bays even on reversed construction.
        void ParkingSign(float station,int side,float curb,int direction,bool scooters)
        {
            const int blue=0x134e9a, white=0xfffdf1, black=0x17232c;
            var row=ribbon.At(station);
            V along=-Normal(row.Across);
            V normal=V.Normalize((along-row.Across)*side);
            V foot=row.Offset((curb+1.3f)*side);
            var sign=new Sign(this,foot,normal,2.77f,.70f);
            Plate(-.50f,.50f,blue);
            Plate(-.97f,-.53f,white);
            sign.Stroke(new V(-.21f,-.22f),new V(-.21f,.40f),.12f,white);
            sign.Stroke(new V(-.21f,.34f),new V(.04f,.34f),.12f,white);
            sign.Stroke(new V(-.21f,-.01f),new V(.04f,-.01f),.12f,white);
            sign.Arc(new V(.04f,.165f),.175f,.12f,-MathF.PI*.5f,MathF.PI,12,white);
            int s=Math.Sign(V.Dot(Normal(normal),along))*direction;
            sign.Stroke(new V(-s*.26f,-.32f),new V(s*.18f,-.32f),.073f,white);
            sign.Triangle(new V(s*.16f,-.20f),new V(s*.16f,-.44f),new V(s*.34f,-.32f),white,.008f);
            if(scooters)
            {
                foreach(int wheel in Sides)
                {
                    V centre=new V(.25f*wheel,-.82f);
                    sign.Arc(centre,.079f,.04f,0,MathF.PI*2,12,black);
                }
                Line(-.31f,-.69f,-.08f,-.69f,.066f);
                Line(-.16f,-.68f,-.05f,-.81f,.10f);
                Line(-.26f,-.8f,.11f,-.8f,.058f);
                Line(.09f,-.82f,.16f,-.69f,.05f);
                Line(.25f,-.82f,.12f,-.59f,.044f);
                Line(.035f,-.61f,.18f,-.61f,.04f);
            }
            else
            {
                Line(-.19f,-.61f,.19f,-.61f);
                Line(-.31f,-.765f,.31f,-.765f,.064f);
                Line(-.315f,-.85f,.315f,-.85f);
                foreach(int x in Sides)
                {
                    Line(.18f*x,-.61f,.315f*x,-.765f);
                    Line(.29f*x,-.765f,.29f*x,-.91f,.064f);
                }
            }

            void Line(float x,float y,float u,float v,float width=.04f) =>
                sign.Stroke(new V(x,y),new V(u,v),width,black);

            void Plate(float low,float high,int rgb)
            {
                V a=new V(-.5f,low),b=new V(.5f,low),c=new V(.5f,high),d=new V(-.5f,high);
                sign.Triangle(a,b,c,rgb,0); sign.Triangle(a,c,d,rgb,0);
                sign.Triangle(c,b,a,0x899291,-.03f); sign.Triangle(d,c,a,0x899291,-.03f);
                sign.Rim(a,b); sign.Rim(b,c); sign.Rim(c,d); sign.Rim(d,a);
            }
        }

        // Art. 64, 遵18. The arrow slopes down towards the driver's right.
        void KeepRight(V foot,V normal)
        {
            var sign=new Sign(this,foot,normal,2.25f,.90f,true);
            BlueDisc(sign);
            sign.Stroke(new V(-.25f,.25f),new V(.18f,-.18f),.13f,0xfffdf1);
            sign.Triangle(new V(-.13f,-.28f),new V(.28f,.13f),new V(.28f,-.28f),0xfffdf1,.008f);
        }

        // Art. 66, 遵21. Each of the three arrows follows the circulating direction.
        void CircleSign(V foot,V normal,float diameter)
        {
            var sign=new Sign(this,foot,normal,1.8f+diameter*.5f,diameter,true);
            BlueDisc(sign);
            const float turn=2*MathF.PI/3;
            for(int i=0;i<3;i++)
            {
                float start=turn*i;
                sign.Arc(V.Zero,.31f,.085f,start,1.37f,10,0xfffdf1);
                V a=Unit(start+1.37f);
                sign.Triangle(a*.17f,a*.445f,a*.29f+Normal(a)*.156f,0xfffdf1,.008f);
            }
        }
    }
}
