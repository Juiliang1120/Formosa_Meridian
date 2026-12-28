using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    [Flags]
    internal enum Movements { None=0, Left=1, Through=2, Right=4 }

    // Distances in metres, measured outwards from the trimmed junction mouth.
    // Mesh batching can join several edges, but a stop must fit its own edge.
    internal readonly struct RoadApproach
    {
        public const float WalkStart=.5f, BarWidth=.35f, BoxDepth=3.5f, Bumper=2.5f;
        public const float LaneLock=12;
        public readonly float WalkEnd, BarStart, Stop, Available;
        public readonly bool Box, Yield;
        public bool Crossing => WalkEnd>0;
        public bool StopLine => BarStart>0;
        public float PaintEnd => StopLine ? BarStart+BarWidth+(Box ? BoxDepth : 0) : WalkEnd;

        public RoadApproach(RoadEdge edge,RoadNode node)
        {
            this=default;
            if(node.Degree<3) return;
            Yield=node.CircleRadius>0;
            Available=Math.Max(0,edge.Length-edge.Trim(edge.From)-edge.Trim(edge.To));
            float space=Available*.42f;
            // Preserve queue space even with two closely spaced junctions.
            // Shorten the zebra and buffer before omitting optional features.
            float walk=edge.Path.Kind==RoadKind.Alley ? 2 : 3;
            float room=space-Bumper;
            if(room>=WalkStart+2+(Yield ? 0 : 1+BarWidth))
                WalkEnd=Math.Min(WalkStart+walk,room-(Yield ? 0 : 1+BarWidth));
            if(Yield || (node.HasStopSign && edge.Path.Kind==RoadKind.Street))
            {
                Stop=Math.Min(space,Math.Max(2,WalkEnd)+Bumper);
                return;
            }
            if(room>=BarWidth+.25f)
                BarStart=Math.Min(room-BarWidth,Crossing ? WalkEnd+2.25f : .5f);
            if(Crossing && node.Level==0 && edge.Path.Kind!=RoadKind.Alley &&
                edge.Path.Spec.Speed<=60 && BarStart+BarWidth+BoxDepth<=room)
            {
                float reach=edge.Trim(node)+BarStart+BarWidth+BoxDepth+Bumper;
                var leg=edge.Outgoing(node);
                float far=leg.Start+Math.Sign(leg.End-leg.Start)*reach;
                Box=edge.Path.BridgeLength(Math.Min(leg.Start,far),Math.Max(leg.Start,far))==0;
            }
            Stop=Math.Min(space,PaintEnd+Bumper);
        }

        // IOT urban T example. Only a short-sight alley meeting a straight
        // two-way local street uses stop control. Do not infer that geometry
        // alone warrants removing signals on arterials or skew junctions.
        public static bool IsLocalT(RoadNetwork graph,RoadNode node)
        {
            if(node.Degree!=3 || node.Level!=0) return false;
            V main=default,stem=default;
            int streets=0;
            foreach(int index in graph.Incident(node))
            {
                var edge=graph.Edges[index];
                var leg=edge.Outgoing(node);
                int sign=Math.Sign(leg.End-leg.Start);
                float reach=edge.Trim(node)+16;
                if(edge.Length-edge.Trim(edge.From)-edge.Trim(edge.To)<32) return false;
                float end=leg.Start+sign*reach;
                if(edge.Path.BridgeLength(Math.Min(leg.Start,end),Math.Max(leg.Start,end))>0) return false;
                V direction=edge.Path.Tangent(leg.Start)*sign;
                if(V.Dot(direction,edge.Path.Tangent(end)*sign)<.995f) return false;
                if(edge.Path.Kind==RoadKind.Alley) stem=direction;
                else if(edge.Path.Kind==RoadKind.Street)
                {
                    if(streets++==0) main=direction;
                    else if(V.Dot(main,direction)>-.995f) return false;
                }
                else return false;
            }
            return streets==2 && Math.Abs(V.Dot(main,stem))<.1f;
        }

        // The same turn threshold drives lane assignment, signal lenses and paint.
        public static Movements Classify(V incoming,V outgoing)
        {
            float cross=incoming.X*outgoing.Y-incoming.Y*outgoing.X;
            return cross>.35f ? Movements.Left : cross<-.35f ? Movements.Right : Movements.Through;
        }

        public static Movements Allowed(RoadNetwork graph,RoadNode node,RoadEdge edge)
        {
            V Inward(RoadEdge arm) => node==arm.To ? arm.Path.Tangent(arm.End) : -arm.Path.Tangent(arm.Start);
            var turns=Movements.None;
            V incoming=Inward(edge);
            foreach(int index in graph.Incident(node))
            {
                var other=graph.Edges[index];
                if(other.Path!=edge.Path || other.Start!=edge.Start)
                    turns|=Classify(incoming,-Inward(other));
            }
            return turns;
        }
    }
}
