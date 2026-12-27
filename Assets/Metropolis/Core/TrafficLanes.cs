using System;
using V = System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public sealed partial class TrafficSimulation
    {
        // Lane 0 is next to the centre line, lane 1 is next to the curb.
        const int Inner=0, Outer=1, Either=-1;
        const float ChangeLength=32, EndBuffer=12;
        struct Link { public int Ahead, Behind; }
        readonly Link[] links=new Link[Capacity*2];

        int Tail(int arc,int lane) => tails[2*routes.Runs[arc].First+lane];

        // Each car has a link in each lane so a changing car blocks both queues.
        void Insert(int id,int lane,int ahead,int behind)
        {
            links[2*id+lane]=new Link { Ahead=ahead, Behind=behind };
            if(ahead>=0) links[2*ahead+lane].Behind=id;
            if(behind>=0) links[2*behind+lane].Ahead=id;
            else tails[2*routes.Runs[cars[id].Arc].First+lane]=id;
        }

        void Remove(int id,int lane)
        {
            var link=links[2*id+lane];
            if(link.Ahead>=0) links[2*link.Ahead+lane].Behind=link.Behind;
            if(link.Behind>=0) links[2*link.Behind+lane].Ahead=link.Ahead;
            else tails[2*routes.Runs[cars[id].Arc].First+lane]=link.Ahead;
        }

        int Leader(int id,in Car c)
        {
            int a=links[2*id+c.Lane].Ahead;
            if(!c.Changing) return a;
            int b=links[2*id+1-c.Lane].Ahead;
            return a<0 || (b>=0 && cars[b].Distance<cars[a].Distance) ? b : a;
        }

        int LastPiece(int index,int end)
        {
            while(index+1<end && routes.Lanes[itinerary[index]].Continuous) index++;
            return index;
        }

        // Read the tangents at the junction, not the chord of a curved road.
        int Turn(int last,int end)
        {
            if(last+1==end) return Either;
            ref readonly var incoming=ref routes.Lanes[itinerary[last]];
            if(roads.Nodes[incoming.To].Degree<3) return Either;
            V a=incoming.Heading(incoming.Edge.Length);
            V b=routes.Lanes[itinerary[last+1]].Heading(0);
            return TurnSide(a,b);
        }

        static int TurnSide(V a,V b)
        {
            float cross=a.X*b.Y-a.Y*b.X;
            return cross>.35f ? Inner : cross<-.35f ? Outer : Either;
        }

        float EntryGap(int arc,int lane)
        {
            int tail=Tail(arc,lane);
            return tail<0 ? float.PositiveInfinity : cars[tail].Distance-routes.Lanes[arc].Entry;
        }

        // Commit to the correct turn lane even on very short blocks. A through
        // movement retains its lane across a junction when both sides have two.
        int EntryLane(int index,int end,int previous=Either)
        {
            int arc=itinerary[index];
            if(routes.Lanes[arc].LaneCount==1) return Inner;
            int turn=Turn(LastPiece(index,end),end);
            if(turn!=Either) return turn;
            if(previous!=Either) return previous;
            return EntryGap(arc,Outer)>EntryGap(arc,Inner) ? Outer : Inner;
        }

        void Enter(int id,int index,int lane)
        {
            ref var c=ref cars[id];
            c.Arc=itinerary[index];
            c.Next=index+1;
            c.Lane=lane;
            c.Distance=routes.Lanes[c.Arc].Entry;
            c.Span=c.Crossing=0;
            c.Requested=0;
            c.Changing=c.Changed=false;
            int last=LastPiece(index,c.End);
            int arc=itinerary[last];
            c.Stop=routes.Runs[arc].Start+routes.Lanes[arc].Exit;
            c.Turn=Turn(last,c.End);
            c.Prepare=Either;
            if(last+1<c.End && c.Turn==Either && routes.Lanes[arc].LaneCount>1)
            {
                // Anticipate a lane drop or a turn just beyond the next junction.
                c.Prepare=routes.Lanes[itinerary[last+1]].LaneCount==1
                    ? Inner : Turn(LastPiece(last+1,c.End),c.End);
            }
            Insert(id,lane,Tail(c.Arc,lane),-1);
        }

        // Allow reaction time plus the difference in stopping distances at 4 m/s².
        static float Clearance(float follower,float leader) =>
            Spacing+.55f*follower+Math.Max(0,(follower*follower-leader*leader)/8);

        void ConsiderChange(int id,ref Car c)
        {
            ref readonly var lane=ref routes.Lanes[c.Arc];
            float remaining=c.Stop-c.Distance;
            if(lane.LaneCount<2 || c.Turn!=Either || c.Changing || c.Changed ||
                c.Speed<3 || c.Distance<EndBuffer+routes.Lanes[routes.Runs[c.Arc].First].Entry ||
                remaining<ChangeLength+EndBuffer) return;

            int same=links[2*id+c.Lane].Ahead;
            bool prepare=c.Prepare!=Either && remaining<=180;
            if(prepare)
            {
                if(c.Lane==c.Prepare) return;
            }
            else if(c.Prepare!=Either || same<0 || cars[same].Speed+2>=lane.Speed ||
                cars[same].Distance-c.Distance>85) return;

            // Find neighbours only when a change is useful. Reserve immediately
            // in slot order so two cars cannot claim the same gap this tick.
            int target=1-c.Lane, behind=-1, ahead=Tail(c.Arc,target);
            while(ahead>=0 && cars[ahead].Distance<c.Distance)
            {
                behind=ahead;
                ahead=links[2*ahead+target].Ahead;
            }
            if(behind>=0 && c.Distance-cars[behind].Distance<Clearance(cars[behind].Speed,c.Speed)) return;
            if(ahead>=0 && (cars[ahead].Distance-c.Distance<Clearance(c.Speed,cars[ahead].Speed) ||
                (!prepare && cars[ahead].Distance<cars[same].Distance+Spacing))) return;
            // Even if both queues stop immediately, there must be room to finish.
            float finish=c.Distance+ChangeLength+Spacing;
            if((same>=0 && cars[same].Distance<finish) || (ahead>=0 && cars[ahead].Distance<finish)) return;
            Insert(id,target,ahead,behind);
            c.Changing=true;
            c.ChangeStart=c.Distance;
        }

        void FinishChange(int id,ref Car c)
        {
            if(!c.Changing || c.Distance<c.ChangeStart+ChangeLength) return;
            Remove(id,c.Lane);
            c.Lane=1-c.Lane;
            c.Changing=false;
            c.Changed=true;
        }

        V SampleLane(in Car c,out V forward)
        {
            float offset=c.Lane, slope=0;
            if(c.Changing)
            {
                float t=(c.Distance-c.ChangeStart)/ChangeLength;
                int direction=1-2*c.Lane;
                offset+=direction*t*t*(3-2*t);
                slope=direction*6*t*(1-t)/ChangeLength;
            }
            return routes.Lanes[c.Arc].Sample(c.Distance-routes.Runs[c.Arc].Start,offset,slope,out forward);
        }
    }
}
