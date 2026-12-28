using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public sealed partial class RoadGeometry
    {
        // Radial fillets join the ends of two ribbons to a concentric arc.
        // Use the same samples for the asphalt, sidewalk and edge markings.
        readonly struct JunctionCorner
        {
            readonly RoadMouth a,b;
            readonly V centre;
            readonly float radius,blend;
            public readonly int Steps;
            public JunctionCorner(RoadNode node,RoadMouth a,RoadMouth b)
            {
                this=default;
                this.a=a; this.b=b;
                centre=node.Point;
                if(node.CircleSetback==0)
                {
                    Steps=a.Steps(b,centre);
                    return;
                }
                radius=node.OuterCurb;
                float length=Gap(a.Side(Curb)-centre,b.Side(-Curb)-centre)*radius;
                Steps=Math.Max(12,(int)MathF.Ceiling(length/1.25f)+8);
                blend=Math.Min(.5f,6/length);
            }
            static float Gap(V a,V b)
            {
                float gap=MathF.Atan2(b.Y,b.X)-MathF.Atan2(a.Y,a.X);
                return gap<0 ? gap+2*MathF.PI : gap;
            }
            public V At(float side,float t)
            {
                if(radius==0) return a.Corner(b,centre,side,t);
                if(t>=1) return b.Side(-side);
                V p=a.Side(side)-centre,q=b.Side(-side)-centre;
                float u=Math.Min(t,1-t)/blend;
                float flare=Math.Max(0,1-u);
                float along=t<.5f ? t*(1-flare) : t+(1-t)*flare;
                float theta=MathF.Atan2(p.Y,p.X)+Gap(p,q)*along;
                float r=radius+(side-Curb)*(a.Half+(b.Half-a.Half)*along);
                r+=((t<.5f ? p : q).Length()-r)*flare*flare;
                return centre+Unit(theta)*r;
            }
        }

        // Fit a bevelled kerb, brick apron and planting bed inside the swept lane.
        void Roundabout(RoadNode node)
        {
            V centre=node.Point;
            float rim=node.InnerRadius-2.65f;
            float bed=rim-Math.Min(rim*.23f,3.5f);
            int sides=Math.Max(72,2*(int)MathF.Ceiling(rim*2));
            int rows=Math.Max(4,(int)MathF.Ceiling(bed/2));
            float bedStep=bed*.96f/rows;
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
                float apron=rim-Math.Min(rim*.08f,.85f);
                Band(apron,rim-.06f,.25f,.24f,0xd4cbb8);
                Band(bed,apron,.26f,.25f,i%2==0 ? 0xae8064 : 0xb98a70);
                Band(bed*.96f,bed,.33f,.26f,0xe1d3b9);
                for(int j=1;j<rows;j++) Band(bedStep*j,bedStep*(j+1),.32f,.32f,0x80a361);
                int k=Vertices.Count;
                Add(centre,.32f,0x80a361);
                Add(centre+u*bedStep,.32f,0x80a361);
                Add(centre+v*bedStep,.32f,0x80a361);
                Triangle(k,k+1,k+2);
            }
            if(bed>2) Tree(centre,.22f);
            if(bed>5.8f)
            {
                int rowsOfTrees=Math.Max(1,(int)(bed/8));
                for(int row=1;row<=rowsOfTrees;row++)
                {
                    float r=rowsOfTrees==1 ? bed*.65f : (bed-4)*row/rowsOfTrees;
                    int trees=Math.Max(5,(int)(2*MathF.PI*r/9));
                    for(int i=0;i<trees;i++) Tree(centre+Unit(i*(2*MathF.PI/trees)+row*.4f)*r,.22f);
                }
            }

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
                if(node.CircleSetback>0) continue;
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
