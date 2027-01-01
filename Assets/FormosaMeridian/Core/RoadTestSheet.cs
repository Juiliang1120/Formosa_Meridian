#if UNITY_EDITOR || DEVELOPMENT_BUILD || FORMOSA_MERIDIAN_TEST_TOOLS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    // A local, script-free diagram of the actual attempts, including roads
    // that were later undone. Never infer a route from the generated seed.
    public sealed class RoadTestSheet
    {
        static readonly string[] Scenarios={
            "第五支路與圓環","巷道斜接","多岔路口","連續鋪路與拆除",
            "拒建條件","近直線跨河","臺北第五支路","自由鋪設"
        };
        const string Existing="#557282", Built="#71e1bb", Rejected="#ffa479";
        readonly StringBuilder panels=new StringBuilder();
        readonly List<(V[] points,int width,RoadError? result)> strokes=new List<(V[],int,RoadError?)>();
        readonly int seed;
        int count,passed;
        V min,max;

        public RoadTestSheet(int seed) => this.seed=seed;

        internal void Begin(int testSeed)
        {
            if(testSeed!=seed || count>=RoadPlaytests.BatchSize)
                throw new InvalidOperationException("Each sheet holds one batch of the same seed");
            strokes.Clear();
            min=new V(float.PositiveInfinity);
            max=new V(float.NegativeInfinity);
        }

        internal void Stroke(RoadPath path,RoadError? result)
        {
            strokes.Add((path.Points.ToArray(),path.Spec.Width,result));
            if(!result.HasValue) return;
            min=V.Min(min,path.Min);
            max=V.Max(max,path.Max);
        }

        static string F(float n) => n.ToString("0.##",CultureInfo.InvariantCulture);

        internal void Complete(int number,CityMap map,RoadNetwork roads,bool ok)
        {
            string place=map==CityMap.Touqian ? "頭前溪" : map==CityMap.Tamsui ? "淡水河" : "基隆河";
            string title=Scenarios[(number-1)%Scenarios.Length];
            int x=count%2*484+24,y=count/2*264+116;
            count++;
            if(ok) passed++;
            panels.AppendLine($"<g transform='translate({x} {y})'>");
            panels.AppendLine("<rect width='468' height='248' rx='12' fill='#172b37'/>");
            panels.AppendLine($"<text x='18' y='29' fill='#93b4c6'>#{number:D2}</text>");
            panels.AppendLine($"<text x='88' y='29' font-weight='bold'>{place} · {title}</text>");
            panels.AppendLine($"<text x='450' y='29' text-anchor='end' fill='{(ok?Built:Rejected)}'>{(ok?"通過":"失敗")}</text>");
            panels.AppendLine("<g clip-path='url(#plot)' stroke-linecap='round' stroke-linejoin='round' fill='none'>");
            // Include the existing approaches around a new branch. A crop
            // based on the stroke alone would clip the island at its endpoint.
            if(roads!=null) foreach(var node in roads.Nodes)
            {
                if(node.Degree<3 || node.Point.X<min.X || node.Point.X>max.X ||
                    node.Point.Y<min.Y || node.Point.Y>max.Y) continue;
                var margin=new V(MathF.Max(38,2.4f*node.CircleRadius));
                min=V.Min(min,node.Point-margin);
                max=V.Max(max,node.Point+margin);
            }
            bool drawn=float.IsFinite(min.X+max.Y);
            V centre=drawn ? (min+max)*.5f : V.Zero;
            float scale=drawn ? MathF.Min(412/MathF.Max(1,max.X-min.X),146/MathF.Max(1,max.Y-min.Y)) : .08f;
            V Project(V p) => new V(234+(p.X-centre.X)*scale,125-(p.Y-centre.Y)*scale);
            int built=0,rejected=0;
            var reasons=new List<RoadError>();
            foreach(var stroke in strokes)
            {
                bool original=!stroke.result.HasValue,accepted=stroke.result==RoadError.None;
                string color=original ? Existing : accepted ? Built : Rejected;
                if(accepted) built++;
                else if(!original)
                {
                    rejected++;
                    if(!reasons.Contains(stroke.result.Value)) reasons.Add(stroke.result.Value);
                }
                string dash=original || accepted ? "" : " stroke-dasharray='6 8'";
                float width=original || accepted ? Math.Clamp(stroke.width*scale*.6f,original ? 2 : 3,accepted ? 9 : 6) : 3;
                panels.Append($"<polyline stroke='{color}' stroke-width='{F(width)}'{dash} points='");
                // Discard redundant subpixel samples without dropping endpoints.
                V previous=new V(float.MaxValue);
                for(int i=0;i<stroke.points.Length;i++)
                {
                    V p=Project(stroke.points[i]);
                    if(i+1<stroke.points.Length && V.DistanceSquared(p,previous)<4) continue;
                    panels.Append(F(p.X)).Append(',').Append(F(p.Y)).Append(' ');
                    previous=p;
                }
                panels.AppendLine("'/>");
            }
            if(roads!=null) foreach(var node in roads.Nodes)
            {
                if(node.CircleRadius<=0) continue;
                V p=Project(node.Point);
                panels.AppendLine($"<circle cx='{F(p.X)}' cy='{F(p.Y)}' r='{F(MathF.Max(5,node.CircleRadius*scale))}' stroke='{Built}' stroke-width='4' fill='#172b37'/>");
            }
            panels.AppendLine("</g>");
            panels.AppendLine($"<text x='18' y='229' font-size='14' fill='#bfd4e0'>鋪設 {built}　拒建 {rejected}</text>");
            if(reasons.Count>0)
            {
                string label=string.Join(" · ",reasons.GetRange(0,Math.Min(3,reasons.Count)));
                if(reasons.Count>3) label+=$"  +{reasons.Count-3}";
                panels.AppendLine($"<text x='450' y='229' text-anchor='end' font-size='13' fill='{Rejected}'>{label}</text>");
            }
            panels.AppendLine("</g>");
        }

        public string Svg()
        {
            int height=124+264*((count+1)/2);
            return $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 1000 {height}' width='1000' height='{height}'>\n"+
                "<defs><clipPath id='plot'><rect x='12' y='42' width='444' height='166' rx='6'/></clipPath></defs>\n"+
                $"<rect width='1000' height='{height}' fill='#0c1b25'/>\n"+
                "<g font-family='IBM Plex Sans TC,Noto Sans CJK TC,PingFang TC,sans-serif' font-size='16' fill='#eff7fa'>\n"+
                "<text x='24' y='45' font-size='25' font-weight='bold'>島嶼經緯　鋪路測試</text>\n"+
                $"<text x='976' y='44' text-anchor='end'>種子 {seed}　通過 {passed} / {count}</text>\n"+
                $"<text x='24' y='86' fill='#93b4c6'>既有道路</text><text x='124' y='86' fill='{Built}'>成功鋪設</text>"+
                $"<text x='224' y='86' fill='{Rejected}'>拒建虛線</text>"+
                "<text x='976' y='86' fill='#a7becc' text-anchor='end' font-size='14'>各圖獨立縮放，包含後來復原或拆除的路線</text>\n"+
                panels+"</g></svg>\n";
        }
    }
}
#endif
