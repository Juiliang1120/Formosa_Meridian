using System;
using System.Collections.Generic;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public sealed partial class RoadNetwork
    {
        // Store positions, not transient graph node IDs. A splice that removes a
        // junction drops its island; undo restores the previous set.
        const float MaxSpace=20, Shoulder=2.25f;
        V[] circles=Array.Empty<V>();
        public int RoundaboutCount => circles.Length;

        public RoadNode JunctionNear(V point,float tolerance)
        {
            RoadNode best=null;
            float limit=tolerance*tolerance;
            foreach(var n in nodes)
            {
                if(n.Degree<3 || n.Level!=0) continue;
                float d=V.DistanceSquared(point,n.Point);
                if(d>limit) continue;
                best=n;
                limit=d;
            }
            return best;
        }

        // Only convert junctions where the existing pavement can contain the
        // circulating lanes. Measure the actual curb, including T backs.
        public float RoundaboutRadius(RoadNode node)
        {
            if(node==null || node.Level!=0 || node.Degree<3 ||
                !incident.TryGetValue(node,out var links)) return 0;
            var mouths=new List<RoadMouth>(links.Count);
            V p=node.Point;
            foreach(int i in links)
            {
                RoadEdge edge=edges[i];
                if(edge.Length-edge.Trim(edge.From)-edge.Trim(edge.To)<15) return 0;
                var m=new RoadMouth(edge.Outgoing(node),p,edge.Trim(node));
                if(m.Half<8 || V.Dot(m.Direction,V.Normalize(m.End-p))<.97f) return 0;
                mouths.Add(m);
            }
            mouths.Sort((a,b)=>a.Angle.CompareTo(b.Angle));
            // Wider fans need room between neighbouring entry and exit paths.
            float space=node.Degree>=5 ? MaxSpace : 14;
            for(int i=0;i<mouths.Count;i++)
            {
                var a=mouths[i];
                var b=mouths[(i+1)%mouths.Count];
                // Junction.Fit already separates adjacent mouths. Measure the
                // actual kerb between them, including narrow sectors at forks.
                int steps=a.Steps(b,p);
                // A two-way local street has no outer lane to absorb the
                // lateral shift as a car joins or leaves a wide circle.
                float flare=a.Kind==RoadKind.Street ? 2.5f : 0;
                space=Math.Min(space,V.Distance(p,a.End)-flare);
                for(int k=0;k<=steps;k++)
                    space=Math.Min(space,V.Distance(p,a.Corner(b,p,RoadSpec.Curb,k/(float)steps)));
            }
            return space>=5.8f ? space-Shoulder : 0;
        }

        public RoadNode RoundaboutAt(V point)
        {
            // Give the island and both lanes priority over the underlying
            // road centrelines. Beyond the rim a click still picks the arm.
            foreach(var p in circles)
            {
                if(V.DistanceSquared(p,point)>MaxSpace*MaxSpace) continue;
                var node=FindNode(p,0);
                float radius=node.CircleRadius+Shoulder;
                if(V.DistanceSquared(point,p)<=radius*radius) return node;
            }
            return null;
        }

        public bool ToggleRoundabout(RoadNode node)
        {
            if(node==null || !incident.ContainsKey(node)) return false;
            if(node.CircleRadius==0 && RoundaboutRadius(node)==0) return false;
            var next=new List<V>(circles);
            if(!next.Remove(node.Point)) next.Add(node.Point);
            var edit=new Edit { Junction=node.Point, CirclesBefore=circles, CirclesAfter=next.ToArray() };
            Apply(edit,true);
            history.Push(edit);
            future.Clear();
            return true;
        }

        void SetCircles(V[] positions)
        {
            if(circles.Length!=0)
                foreach(var n in nodes) n.CircleRadius=0;
            if(positions.Length==0) { circles=positions; return; }
            var kept=new List<V>(positions.Length);
            foreach(V p in positions)
            {
                var n=FindNode(p,0);
                float r=RoundaboutRadius(n);
                if(r<=0) continue;
                n.CircleRadius=r;
                kept.Add(n.Point);
            }
            circles=kept.ToArray();
        }
    }

    // Right-hand traffic circulates counter-clockwise. Tangent entry and exit
    // curves meet the exact circle without snapping the vehicle's heading.
    internal readonly struct CircularMove
    {
        readonly V centre,entry,exit,inHandle,outHandle;
        readonly float radius,start,sweep,reach;

        public CircularMove(RoadNode node,bool inner,V p,V forward,V q,V leaving)
        {
            centre=node.Point;
            radius=inner ? node.InnerRadius : node.CircleRadius;
            float a=MathF.Atan2(p.Y-centre.Y,p.X-centre.X);
            float angle=MathF.Atan2(q.Y-centre.Y,q.X-centre.X)-a;
            if(angle<=0) angle+=2*MathF.PI;
            float bend=Math.Min(.62f,angle*.44f);
            start=a+bend;
            sweep=angle-2*bend;
            entry=Unit(start);
            exit=Unit(start+sweep);
            reach=radius*Math.Min(.47f,bend*.85f);
            inHandle=p+forward*((V.Distance(p,centre)-radius)*.57f);
            outHandle=q-leaving*((V.Distance(q,centre)-radius)*.57f);
        }

        static V Unit(float angle) => new V(MathF.Cos(angle),MathF.Sin(angle));
        static V Tangent(V radial) => new V(-radial.Y,radial.X);

        public V At(V p,V q,float t,out V direction)
        {
            if(t<.25f)
                return CrossingPath.Cubic(p,inHandle,centre+entry*radius-Tangent(entry)*reach,
                    centre+entry*radius,t*4,out direction);
            if(t>.75f)
                return CrossingPath.Cubic(centre+exit*radius,centre+exit*radius+Tangent(exit)*reach,
                    outHandle,q,t*4-3,out direction);
            V radial=Unit(start+sweep*(2*t-.5f));
            direction=Tangent(radial);
            return centre+radial*radius;
        }
    }
}
