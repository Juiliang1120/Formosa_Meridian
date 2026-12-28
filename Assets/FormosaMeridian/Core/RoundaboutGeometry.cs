using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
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
                Band(rim+.12f,rim+.27f,.095f,.095f,Stripe);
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

            if(node.CircleLanes==2)
            {
                float r=node.InnerRadius+RoadNode.RingSpacing*.5f;
                int count=(int)MathF.Floor(r*2*MathF.PI);
                for(int i=0;i<count;i++)
                {
                    V a=Unit(i/r),b=Unit((i+.5f)/r);
                    Quad(centre+a*(r-.05f),centre+a*(r+.05f),
                        centre+b*(r+.05f),centre+b*(r-.05f),.13f,Stripe);
                }
            }

            foreach(var arm in arms)
            {
                V radial=V.Normalize(arm.End-centre);
                V side=Normal(V.Normalize(arm.Direction));
                // The yield sign faces the arriving lane, not the map camera.
                bool wide=arm.Half>=12;
                V foot=arm.End+side*(arm.Half*Curb+(wide ? 1.10f : .95f));
                YieldSign(foot,V.Normalize(arm.Direction),wide ? 1.2f : .9f);
                if(rim>=2.2f) CircleSign(centre+radial*(rim-.44f),radial,wide ? .90f : .65f);

                // On skew arms the junction fill can extend well beyond the
                // circulating lanes. Continue the centre lines only to the flare.
                float lead=V.Distance(arm.End,centre)-node.CircleRadius-6;
                if(lead<=6) continue;
                foreach(int sign in Sides)
                {
                    for(float d=0;d<lead;d+=1.5f)
                    {
                        float end=Math.Min(d+1.5f,lead);
                        V a=arm.End-radial*d+side*(sign*.10f);
                        V b=arm.End-radial*end+side*(sign*.10f);
                        V n=side*.05f;
                        Quad(a-n,a+n,b+n,b-n,.13f,Yellow);
                    }
                    if(RoadSpec.Get(arm.Kind).Lanes<4) continue;
                    V first=arm.Side(sign*RoadSpec.Divider(arm.Kind)),step=radial*(lead/3);
                    DashedGuide(first,first-step,first-2*step,first-3*step);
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
