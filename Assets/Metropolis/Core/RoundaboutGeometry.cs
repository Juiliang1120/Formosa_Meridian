using System;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public sealed partial class RoadGeometry
    {
        // Fit a bevelled kerb, brick apron and planting bed inside the swept lane.
        void Roundabout(RoadNode node)
        {
            V centre=node.Point;
            float rim=node.InnerRadius-2.65f;
            float bed=rim*.77f;
            const int sides=72;
            for(int i=0;i<sides;i++)
            {
                V u=Unit(i*(2*MathF.PI/sides)), v=Unit((i+1)*(2*MathF.PI/sides));
                void Band(float inner,float outer,float lo,float hi,int color)
                {
                    int first=Vertices.Count;
                    Add(centre+u*inner,lo,color); Add(centre+u*outer,hi,color);
                    Add(centre+v*outer,hi,color); Add(centre+v*inner,lo,color);
                    Triangle(first,first+1,first+2); Triangle(first,first+2,first+3);
                }
                if(node.CircleLanes==2 && i%6<3)
                {
                    float divider=node.InnerRadius+RoadNode.RingSpacing*.5f;
                    Band(divider-.1f,divider+.1f,.1f,.1f,Stripe);
                }
                Band(rim+.12f,rim+.28f,.095f,.095f,Stripe);
                Band(rim-.06f,rim,.24f,.025f,0x807968);
                Band(rim*.92f,rim-.06f,.25f,.24f,0xd4cbb8);
                Band(bed,rim*.92f,.26f,.25f,i%2==0 ? 0xae8064 : 0xb98a70);
                Band(bed*.96f,bed,.33f,.26f,0xe1d3b9);
                for(int j=1;j<4;j++) Band(bed*.24f*j,bed*.24f*(j+1),.32f,.32f,0x80a361);
                int k=Vertices.Count;
                Add(centre,.32f,0x80a361);
                Add(centre+u*(bed*.24f),.32f,0x80a361);
                Add(centre+v*(bed*.24f),.32f,0x80a361);
                Triangle(k,k+1,k+2);
            }
            if(bed>2) Tree(centre,.22f);
            if(bed>5.8f)
                for(int i=0;i<5;i++) Tree(centre+Unit(i*(2*MathF.PI/5))*(bed*.65f),.22f);

            foreach(var arm in arms)
            {
                V side=Normal(arm.Direction);
                // Narrow angles can push the crosswalk many metres away from
                // the ring. Continue the centre and lane markings to the flare.
                float lead=V.Distance(arm.End,centre)-node.CircleRadius-6;
                if(lead>6)
                {
                    V radial=V.Normalize(arm.End-centre);
                    V offset=Normal(radial);
                    foreach(int sign in Sides)
                    {
                        for(float d=2;d<lead;d+=1.5f)
                        {
                            float end=Math.Min(d+1.5f,lead);
                            V a=arm.End-radial*d+offset*(sign*(.17f+.52f*d/lead));
                            V b=arm.End-radial*end+offset*(sign*(.17f+.52f*end/lead));
                            V n=offset*.1f;
                            Quad(a-n,a+n,b+n,b-n,.13f,0xf5cd80);
                        }
                        if(RoadSpec.Get(arm.Kind).Lanes<4) continue;
                        float lane=arm.Half*RoadSpec.Divider(arm.Kind);
                        for(float d=3;d+1.5f<=lead;d+=3.5f)
                        {
                            V a=arm.End-radial*d+offset*(sign*lane);
                            V b=a-radial*1.5f,n=offset*.1f;
                            Quad(a-n,a+n,b+n,b-n,.13f,Stripe);
                        }
                    }
                }
                int count=(int)(arm.Half*RoadSpec.Curb/1.15f);
                for(int i=0;i<count;i++)
                {
                    V p=arm.End+side*((i+.5f)*1.15f)-arm.Direction*1.5f;
                    int k=Vertices.Count;
                    Add(p-side*.4f,.1f,Stripe); Add(p+side*.4f,.1f,Stripe);
                    Add(p+arm.Direction*.92f,.1f,Stripe);
                    Triangle(k,k+1,k+2);
                }
            }

            // Keep arrows evenly spaced even when two approaches are close.
            for(int ring=0;ring<node.CircleLanes;ring++)
            {
                float lane=node.CircleRadius-ring*RoadNode.RingSpacing;
                int count=Math.Min(arms.Count,(int)(2*MathF.PI*lane/5));
                for(int i=0;i<count;i++) Arrow(arms[0].Angle+.28f+2*MathF.PI*i/count,lane);
            }

            void Arrow(float angle,float lane)
            {
                float size=Math.Min(1,lane*.12f);
                V u=Unit(angle);
                for(int j=1;j<=6;j++)
                {
                    V v=Unit(angle+j*.38f*size/lane);
                    Quad(centre+u*(lane-.16f*size),centre+u*(lane+.16f*size),
                        centre+v*(lane+.16f*size),centre+v*(lane-.16f*size),.1f,Stripe);
                    u=v;
                }
                V tip=centre+u*lane;
                int start=Vertices.Count;
                Add(tip-u*(.68f*size),.1f,Stripe); Add(tip+u*(.68f*size),.1f,Stripe);
                Add(tip+Normal(u)*(1.18f*size),.1f,Stripe);
                Triangle(start,start+1,start+2);
            }
        }
    }
}
