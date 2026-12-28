using System;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public enum TrafficDemand { Off, Light, Normal, Heavy }

    public readonly struct VehiclePose
    {
        public readonly V Position, Forward;
        public readonly int Level;
        public readonly float Speed;
        public readonly DeckSample Deck, Front, Rear;
        public VehiclePose(V position,V forward,int level,float speed,
            DeckSample deck=default,DeckSample front=default,DeckSample rear=default)
        { Position=position; Forward=forward; Level=level; Speed=speed; Deck=deck; Front=front; Rear=rear; }
    }

    // All distances are metres, all speeds m/s. Slots remain stable until a trip ends.
    public sealed partial class TrafficSimulation
    {
        public const int Capacity=96;
        public const float Spacing=6;
        const float Dt=1f/SimulationClock.Hz;
        struct Car
        {
            public int Arc, Next, End, Lane, ExitLane, Turn, Prepare, StoppedTicks;
            public bool Changing, Changed, Reserved;
            public float Stop, ChangeStart;
            public float Distance, Speed, Crossing, Span;
            public long Requested;
            public VehiclePose Before, Now;
        }
        readonly Car[] cars=new Car[Capacity];
        readonly RoadNetwork roads;
        TrafficRoutes routes;
        TrafficRoutes.TripGroup[] groups;
        int[] nextEntrance;
        int[] itinerary, tails;
        int sequence, revision=-1, cooldown;
        uint random;
        long tick;
        public TrafficDemand Demand { get; private set; }=TrafficDemand.Normal;
        public int Count { get; private set; }
        public int Queued { get; private set; }
        public long Completed { get; private set; }
        public float MeanKph { get; private set; }
        public int EntranceCount { get; private set; }
        public bool HasRoutes => groups.Length>0;

        public TrafficSimulation(RoadNetwork network)
        {
            roads=network;
            Synchronize();
        }

        // Rebuild only after a successful edit. Also runs while the clock is paused.
        public void Synchronize()
        {
            if(revision==roads.Revision) return;
            routes=new TrafficRoutes(roads);
            groups=routes.TripStops(roads);
            nextEntrance=new int[groups.Length];
            EntranceCount=0;
            foreach(var group in groups) EntranceCount+=group.Entrances.Length;
            itinerary=new int[Capacity*routes.NodeCount];
            tails=new int[2*routes.Lanes.Length];
            BuildSignals();
            for(int i=0;i<tails.Length;i++) tails[i]=-1;
            for(int i=0;i<cars.Length;i++) cars[i].Arc=-1;
            Count=Queued=sequence=cooldown=0;
            tick=Completed=0; MeanKph=0; random=314159;
            revision=roads.Revision;
        }

        public void SetDemand(TrafficDemand demand)
        {
            if((uint)demand>(uint)TrafficDemand.Heavy) throw new ArgumentOutOfRangeException(nameof(demand));
            if(Demand!=demand) { Demand=demand; cooldown=0; }
        }

        public bool TryPose(int id,float alpha,out VehiclePose pose)
        {
            ref readonly var c=ref cars[id];
            if(c.Arc<0) { pose=default; return false; }
            V f=V.Lerp(c.Before.Forward,c.Now.Forward,alpha);
            pose=new VehiclePose(V.Lerp(c.Before.Position,c.Now.Position,alpha),
                f.LengthSquared()<.0001f ? c.Now.Forward : V.Normalize(f),c.Now.Level,c.Speed,
                DeckSample.Lerp(c.Before.Deck,c.Now.Deck,alpha),
                DeckSample.Lerp(c.Before.Front,c.Now.Front,alpha),
                DeckSample.Lerp(c.Before.Rear,c.Now.Rear,alpha));
            return true;
        }

        // A failed dispatch does not overwrite any active itinerary.
        public bool Dispatch(int from,int to)
        {
            Synchronize();
            if(Count==Capacity || (uint)from>=(uint)routes.NodeCount ||
                !TrafficRoutes.IsEntrance(roads.Nodes[from])) return false;
            int id=0;
            while(cars[id].Arc>=0) id++;
            int start=id*routes.NodeCount;
            int length=routes.Find(from,to,itinerary.AsSpan(start,routes.NodeCount));
            if(length==0) return false;
            int arc=itinerary[start];
            int lane=EntryLane(start,start+length);
            if(EntryGap(arc,lane)<Spacing) return false;
            ref var car=ref cars[id];
            car=new Car { End=start+length };
            Enter(id,start,lane);
            car.Before=car.Now=Sample(id,car);
            Count++;
            return true;
        }

        int Pick(int size)
        {
            random^=random<<13; random^=random>>17; random^=random<<5;
            return (int)(random%(uint)size);
        }

        void Spawn()
        {
            if(!HasRoutes || Demand==TrafficDemand.Off || Count==Capacity || cooldown-- > 0) return;
            cooldown=(Demand==TrafficDemand.Light ? 180 : Demand==TrafficDemand.Normal ? 90 : 20)-1;
            var stops=groups[sequence];
            int n=stops.Entrances.Length;
            int a=nextEntrance[sequence];
            nextEntrance[sequence]=(a+1)%n;
            sequence=(sequence+1)%groups.Length;
            int b=n==1 ? Pick(stops.Destinations.Length) : (a+1+Pick(n-1))%n;
            Dispatch(stops.Entrances[a],stops.Destinations[b]);
        }

        public void Step()
        {
            Synchronize();
            tick++;
            AdvanceSignals();
            Spawn();
            for(int id=0;id<Capacity;id++)
                if(cars[id].Arc>=0 && !cars[id].Reserved) ConsiderChange(id,ref cars[id]);
            ReserveCrossings();
            Queued=0;
            float sum=0;
            for(int id=0;id<Capacity;id++)
            {
                ref var c=ref cars[id];
                if(c.Arc<0) continue;
                c.Before=c.Now;
                Move(id,ref c);
                if(c.Arc<0) continue;
                c.Now=Sample(id,c);
                sum+=c.Speed;
                if(c.Speed<.5f && c.Span==0 && (c.Requested>0 || Leader(id,c)>=0)) Queued++;
            }
            MeanKph=Count==0 ? 0 : sum*3.6f/Count;
        }

        static void Approach(ref float distance,ref float speed,float limit,float maxSpeed,float exitSpeed)
        {
            float remaining=Math.Max(0,limit-distance);
            float safe=MathF.Sqrt(exitSpeed*exitSpeed+2*4*remaining);
            speed=Math.Min(Math.Min(safe,maxSpeed),speed+3*Dt);
            distance+=Math.Min(remaining,speed*Dt);
        }

        void Move(int id,ref Car c)
        {
            ref readonly var lane=ref routes.Lanes[c.Arc];
            if(c.Reserved && c.Distance>=c.Stop-.001f && c.Span==0)
                c.Span=lengths[id];
            if(c.Span>0)
            {
                float target=Math.Min(paths[id].Circulating ? 6 : 8,Math.Min(lane.Speed,routes.Lanes[itinerary[c.Next]].Speed));
                c.Speed=Math.Min(target,c.Speed+3*Dt);
                float previous=c.Crossing;
                c.Crossing+=c.Speed*Dt;
                // Free the stop line once the rear has cleared the approach.
                if(previous<Spacing && (c.Crossing>=Spacing || c.Crossing>=c.Span))
                    Remove(id,c.Lane);
                if(c.Crossing>=c.Span)
                {
                    Release(id,lane.To);
                    c.Reserved=false;
                    Enter(id,c.Next,c.ExitLane);
                }
                return;
            }
            int leader=Leader(id,c);
            float limit=leader<0 ? c.Stop : Math.Min(c.Stop,cars[leader].Distance-Spacing);
            float exitSpeed=c.Reserved ? Math.Min(paths[id].Circulating ? 6 : 8,routes.Lanes[itinerary[c.Next]].Speed) : 0;
            Approach(ref c.Distance,ref c.Speed,limit,lane.Speed,exitSpeed);
            FinishChange(id,ref c);
            if(lane.Continuous && c.Next<c.End && c.Distance>=routes.Runs[c.Arc].Start+lane.Exit)
                c.Arc=itinerary[c.Next++];
            if(c.Distance>=c.Stop-.001f && c.Next==c.End)
            {
                Remove(id,c.Lane);
                c.Arc=-1; Count--; Completed++;
            }
        }

        VehiclePose Sample(int id,in Car c)
        {
            ref readonly var lane=ref routes.Lanes[c.Arc];
            V p=c.Span>0 ? paths[id].Sample(c.Crossing,distances,id*CrossingPath.Samples,out V f)
                : SampleLane(c,out f);
            var path=lane.Edge.Path;
            if(path.Bridges.Count==0 || c.Span>0) return new VehiclePose(p,f,path.Level,c.Speed);
            float local=c.Distance-routes.Runs[c.Arc].Start;
            return new VehiclePose(p,f,path.Level,c.Speed,path.DeckAt(lane.Station(local)),
                path.DeckAt(lane.Station(local+2)),path.DeckAt(lane.Station(local-2)));
        }
    }
}
