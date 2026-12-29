using UnityEngine;
using UnityEngine.UIElements;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    internal sealed partial class WelcomeView
    {
        const float ChartHeight=800;
        float Offset => (height-ChartHeight)*.5f;
        static Vector2 ScreenPoint(V v) => new Vector2(v.X,v.Y);
        Vector2 Label(CityMap id) => ScreenPoint(WelcomeJourney.LabelCenter(id,width,ChartHeight))+Vector2.up*Offset;
        Vector2 Point(CityMap id)
        {
            var (origin,size)=journey.Frame(width,ChartHeight);
            return ScreenPoint(origin+size*WelcomeJourney.AtlasPoint(profiles[id]))+Vector2.up*Offset;
        }

        static void Show(VisualElement item,bool visible) =>
            item.style.display=visible ? DisplayStyle.Flex : DisplayStyle.None;

        bool Resize()
        {
            if(pixelsX==Screen.width && pixelsY==Screen.height && width>0) return false;
            pixelsX=Mathf.Max(Screen.width,1);
            pixelsY=Mathf.Max(Screen.height,1);
            panel.scale=Mathf.Min(pixelsX/1080f,pixelsY/ChartHeight);
            width=pixelsX/panel.scale;
            height=pixelsY/panel.scale;
            foreach(var pair in pins)
            {
                Vector2 c=Label(pair.Key);
                pair.Value.style.left=c.x-WelcomeJourney.PinWidth/2;
                pair.Value.style.top=c.y-WelcomeJourney.PinHeight/2;
            }
            sheet.style.width=WelcomeJourney.CardWidth;
            root.Q("distance").style.left=width*.06f+56;
            root.Q("grid").MarkDirtyRepaint();
            return true;
        }

        void Refresh()
        {
            bool entering=Step==Arrival.Reveal || Step==Arrival.Playing;
            bool ready=Step==Arrival.Region;
            if(ready && pendingDescription) Describe();
            if(Step==Arrival.Loading) loadingFrame=Time.frameCount;
            bool whole=Step==Arrival.Island;
            Show(intro,Step==Arrival.Intro);
            Show(chart,!entering);
            Show(curtain,Step==Arrival.Cover || Step==Arrival.Loading || entering);
            Show(root.Q("options"),journey.CanReturn || Step==Arrival.Intro || whole || Step==Arrival.Return);
            Show(root.Q("back"),journey.CanReturn);
            Show(root.Q("warning"),failed && ready);
            Show(overview,whole || Step==Arrival.Intro || Step==Arrival.Return);
            Show(sheet,journey.CanReturn || Step==Arrival.Cover || Step==Arrival.Return);
            Show(site,journey.CanReturn || Step==Arrival.Cover || Step==Arrival.Return);
            // Keep the sheet at full contrast during the fade. Actions guard
            // their own phase, and hidden controls must not take keyboard focus.
            foreach(var button in sheet.Query<Button>().ToList()) button.focusable=ready;
            foreach(var pin in pins.Values) pin.focusable=whole;
            Animate();
            // Focus the panel, not the start button, to prevent an accidental double submit.
            root.Focus();
        }

        void Animate()
        {
            curtain.style.opacity=journey.Curtain;
            if(Step==Arrival.Reveal || Step==Arrival.Playing || Step==Arrival.Loading) return;
            if(Step==Arrival.Intro)
            {
                float t=journey.Progress;
                float ink=WelcomeJourney.Ease((t-.08f)/.42f);
                signature.style.opacity=ink;
                signature.style.translate=new Translate(0,24*(1-ink));
                intro.style.opacity=1-Mathf.SmoothStep(0,1,(t-.72f)/.28f);
                orbit.MarkDirtyRepaint();
            }
            var (origin,size)=journey.Frame(width,ChartHeight);
            island.style.width=size.X;
            island.style.height=size.Y;
            island.style.left=origin.X;
            island.style.top=origin.Y+Offset;
            overview.style.opacity=1-Mathf.Clamp01(journey.Focus*4);
            float detail=journey.Detail;
            if(Step==Arrival.Approach || Step==Arrival.Return)
            {
                float outgoing=lastDetail*(1-WelcomeJourney.Ease(journey.Progress/.20f));
                if(pendingDescription && outgoing<=0) Describe();
                detail=Mathf.Max(detail,outgoing);
            }
            sheet.style.opacity=site.style.opacity=detail;
            sheet.style.top=height/2-316;
            sheet.style.right=48-24*(1-detail);
            site.style.left=(width-WelcomeJourney.CardWidth-48)/2-100;
            site.style.top=height/2+48;
            routes.MarkDirtyRepaint();
        }

        // Two small bilinear ramps. The map remains a single north-up, mipmapped texture.
        static Texture2D Gradient(bool shade)
        {
            const int w=256,h=128;
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp };
            var pixels=new Color32[w*h];
            for(int i=0;i<pixels.Length;i++)
            {
                float x=(i%w+.5f)/w-.52f,y=(i/w+.5f)/h-.58f;
                float d=Mathf.Clamp01((x*x*2.6f+y*y)*1.24f);
                pixels[i]=shade ? new Color(.02f,.08f,.13f,Mathf.SmoothStep(0,.68f,d)) :
                    Color.Lerp(new Color32(36,89,95,255),new Color32(10,28,42,255),Mathf.Sqrt(d));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            return texture;
        }

        static readonly Color gold=new Color32(255,236,171,255), sky=new Color32(138,202,228,255);
        static readonly Color ink=new Color32(9,29,39,235);

        void InstallDrawing()
        {
            root.Q("grid").generateVisualContent+=ctx=>Grid(ctx.painter2D,width,height);
            orbit.generateVisualContent+=ctx=>DrawIntro(ctx.painter2D);
            routes.generateVisualContent+=ctx=>DrawRoutes(ctx.painter2D);
            root.Q("needle").generateVisualContent+=ctx=>{
                var p=ctx.painter2D;
                p.fillColor=gold;
                p.BeginPath();
                p.MoveTo(new Vector2(16,4)); p.LineTo(new Vector2(25,38));
                p.LineTo(new Vector2(16,29)); p.LineTo(new Vector2(7,38));
                p.ClosePath(); p.Fill();
                Line(p,new Vector2(16,10),new Vector2(16,29),ink,1);
            };
            foreach(var arrow in root.Query(className:"chevron").ToList())
            {
                float side=arrow.parent.name=="prev" ? -1 : 1;
                arrow.generateVisualContent+=ctx=>{
                    var p=ctx.painter2D;
                    p.lineWidth=2;
                    p.strokeColor=sky;
                    p.BeginPath();
                    p.MoveTo(new Vector2(8-side*3,4));
                    p.LineTo(new Vector2(8+side*3,10));
                    p.LineTo(new Vector2(8-side*3,16));
                    p.Stroke();
                };
            }
        }

        static void Line(Painter2D p,Vector2 a,Vector2 b,Color color,float weight)
        {
            p.strokeColor=color;
            p.lineWidth=weight;
            p.BeginPath();
            p.MoveTo(a); p.LineTo(b); p.Stroke();
        }

        static void Ring(Painter2D p,Vector2 c,float radius,Color color,float weight,float fraction=1)
        {
            if(fraction<=0) return;
            p.BeginPath();
            if(fraction>=1) p.Arc(c,radius,Angle.Degrees(0),Angle.Degrees(360));
            else p.Arc(c,radius,Angle.Degrees(-90),Angle.Degrees(-90+360*fraction));
            if(weight==0) { p.fillColor=color; p.Fill(); }
            else { p.lineWidth=weight; p.strokeColor=color; p.Stroke(); }
        }

        static void Grid(Painter2D p,float w,float h)
        {
            var tint=new Color32(147,212,218,22);
            for(float x=w*.51f%112;x<w;x+=112)
                Line(p,new Vector2(x,0),new Vector2(x,h),tint,1);
            for(float y=h*.5f%112;y<h;y+=112)
                Line(p,new Vector2(0,y),new Vector2(w,y),tint,1);
        }

        void DrawIntro(Painter2D p)
        {
            var centre=new Vector2(width/2,height/2);
            float t=WelcomeJourney.Ease(journey.Progress*1.5f);
            var light=new Color32(170,220,228,94);
            Ring(p,centre,174,light,1,t);
            Ring(p,centre,182,new Color32(138,202,228,45),1,t);
            for(int i=0;i<60*t;i++)
            {
                float a=i*Mathf.PI/30;
                var d=new Vector2(Mathf.Sin(a),-Mathf.Cos(a));
                Line(p,centre+186*d,centre+(i%5==0 ? 199 : 190)*d,i%15==0 ? gold : light,1);
            }
            float extent=Mathf.Lerp(height/2,218,t);
            for(int side=-1;side<=1;side+=2)
            {
                var v=Vector2.up*side;
                Line(p,centre+v*(height/2),centre+v*extent,light,1);
                Ring(p,centre+v*extent,3,gold,0);
            }
        }

        void DrawRoutes(Painter2D p)
        {
            if(Step==Arrival.Island || Step==Arrival.Intro || Step==Arrival.Return)
            {
                float fade=1-Mathf.Clamp01(journey.Focus*4);
                if(fade<=0) return;
                var start=new Vector2(width*.06f+56,height-54);
                float km50=journey.Frame(width,ChartHeight).size.X*50000/230400;
                var end=start+Vector2.right*km50;
                var tint=new Color(.75f,.86f,.91f,fade);
                Line(p,start,end,tint,1);
                Line(p,start,start-Vector2.up*6,tint,1);
                Line(p,end,end-Vector2.up*6,tint,1);
                foreach(var (_,id) in MapMenu.Choices)
                {
                    Vector2 dot=Point(id);
                    Vector2 edge=Label(id)+Vector2.right*(id==CityMap.Touqian ? 1 : -1)*WelcomeJourney.PinWidth/2;
                    Vector2 bend=new Vector2(dot.x+Mathf.Sign(edge.x-dot.x)*Mathf.Abs(dot.y-edge.y)*.55f,edge.y);
                    bool hot=highlight==id;
                    Color lead=hot ? gold : new Color32(226,237,225,228);
                    lead.a*=fade;
                    Color shadow=ink;
                    shadow.a*=fade;
                    Line(p,dot,bend,shadow,3);
                    Line(p,bend,edge,shadow,3);
                    Line(p,dot,bend,lead,1.5f);
                    Line(p,bend,edge,lead,1.5f);
                    Ring(p,dot,5,shadow,0);
                    Ring(p,dot,3,new Color(1,.91f,.6f,fade),0);
                    if(hot || id==CityMap.Touqian) Ring(p,dot,hot ? 15 : 9,lead,1.5f);
                }
                return;
            }
            Vector2 c=Point(Selected);
            float r=10+18*journey.Detail;
            Ring(p,c,8,ink,0);
            Ring(p,c,5,gold,0);
            Ring(p,c,r,ink,4);
            Ring(p,c,r,gold,2);
            Ring(p,c,r+7,new Color(1,.95f,.75f,.6f),1);
        }
    }
}
