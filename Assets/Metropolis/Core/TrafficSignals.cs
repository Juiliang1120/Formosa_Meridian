using System;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public enum SignalAspect { Red, Yellow, Green }

    public sealed partial class TrafficSimulation
    {
        // Pair opposing approaches by their local headings. An unmatched arm
        // (including the stem of a T) gets a phase of its own.
        const int GreenTicks=22*SimulationClock.Hz, YellowTicks=3*SimulationClock.Hz;
        const int PhaseTicks=GreenTicks+YellowTicks+2*SimulationClock.Hz;
        struct Gate { public int Phase, Phases, Elapsed, Active; }
        Gate[] gates;
        int[] signals,signalNodes,phase;
        public int SignalCount => signals.Length;
        public int SignalRevision { get; private set; }
        public int SignalApproach(int index) => signals[index];
        public SignalAspect SignalAt(int index) => Aspect(signals[index]);

        internal TrafficRoutes.Lane SignalLane(int index,out float distance)
        {
            var lane=routes.Lanes[signals[index]];
            distance=lane.Edge.Length-lane.Edge.Trim(roads.Nodes[lane.To]);
            return lane;
        }

        SignalAspect Aspect(int arc)
        {
            ref readonly var gate=ref gates[routes.Lanes[arc].To];
            if(gate.Phases==0) return SignalAspect.Green;
            if(phase[arc]!=gate.Phase) return SignalAspect.Red;
            if(gate.Elapsed<GreenTicks) return SignalAspect.Green;
            return gate.Elapsed<GreenTicks+YellowTicks ? SignalAspect.Yellow : SignalAspect.Red;
        }

        void BuildSignals()
        {
            gates=new Gate[routes.NodeCount];
            phase=new int[routes.Lanes.Length];
            Array.Fill(phase,-1);
            int nodes=0,arms=0;
            foreach(var node in roads.Nodes)
                if(node.HasSignals) { nodes++; arms+=node.Degree; }
            signalNodes=new int[nodes];
            signals=new int[arms];
            nodes=arms=0;
            for(int n=0;n<routes.NodeCount;n++)
            {
                var node=roads.Nodes[n];
                if(!node.HasSignals) continue;
                signalNodes[nodes++]=n;
                int start=arms;
                foreach(int edge in roads.Incident(node))
                    signals[arms++]=2*edge+(roads.Edges[edge].To==node ? 0 : 1);
                for(int i=start;i<arms;i++)
                {
                    int a=signals[i];
                    if(phase[a]>=0) continue;
                    int partner=-1;
                    float best=-.8f;
                    V heading=routes.Lanes[a].Heading(routes.Lanes[a].Edge.Length);
                    for(int j=i+1;j<arms;j++)
                    {
                        int b=signals[j];
                        if(phase[b]>=0) continue;
                        float dot=V.Dot(heading,routes.Lanes[b].Heading(routes.Lanes[b].Edge.Length));
                        if(dot<best) { best=dot; partner=b; }
                    }
                    phase[a]=gates[n].Phases++;
                    if(partner>=0) phase[partner]=phase[a];
                }
            }
            activeCount=0;
            SignalRevision++;
        }

        void AdvanceSignals()
        {
            foreach(int node in signalNodes)
            {
                ref var g=ref gates[node];
                if(g.Elapsed<PhaseTicks) g.Elapsed++;
                if(g.Elapsed==GreenTicks || g.Elapsed==GreenTicks+YellowTicks) SignalRevision++;
                // Hold all-red until the last committed car clears the exit.
                if(g.Elapsed==PhaseTicks && g.Active==0)
                {
                    g.Elapsed=0;
                    g.Phase=(g.Phase+1)%g.Phases;
                    SignalRevision++;
                }
            }
        }

        // Only heads of queues compete. The active set includes both the cars
        // committed on green and those already inside the junction.
        readonly int[] waiting=new int[Capacity], active=new int[Capacity];
        readonly CrossingPath[] paths=new CrossingPath[Capacity];
        readonly float[] distances=new float[Capacity*CrossingPath.Samples];
        readonly V[] tracks=new V[Capacity*CrossingPath.Samples];
        readonly float[] lengths=new float[Capacity];
        int activeCount;

        void ReserveCrossings()
        {
            int count=0;
            for(int id=0;id<Capacity;id++)
            {
                ref var c=ref cars[id];
                if(c.Arc<0 || c.Next==c.End || c.Reserved || c.Stop-c.Distance>Spacing ||
                    routes.Lanes[c.Arc].Continuous || Leader(id,c)>=0) continue;
                if(c.Requested==0)
                {
                    c.Requested=tick;
                    int prior=c.Turn!=Either ? c.Turn : routes.Lanes[c.Arc].LaneCount==2 ? c.Lane : Either;
                    c.ExitLane=EntryLane(c.Next,c.End,prior);
                    paths[id]=new CrossingPath(routes.Lanes[c.Arc],c.Lane,routes.Lanes[itinerary[c.Next]],c.ExitLane,
                        roads.Nodes[routes.Lanes[c.Arc].To]);
                    lengths[id]=paths[id].Measure(distances,tracks,id*CrossingPath.Samples);
                }
                if(Aspect(c.Arc)!=SignalAspect.Green) continue;
                int i=count++;
                while(i>0 && cars[waiting[i-1]].Requested>c.Requested)
                {
                    waiting[i]=waiting[i-1];
                    i--;
                }
                waiting[i]=id;
            }
            for(int i=0;i<count;i++)
            {
                int id=waiting[i];
                ref var c=ref cars[id];
                int node=routes.Lanes[c.Arc].To;
                if(!HasClearance(id,node)) continue;
                c.Reserved=true;
                active[activeCount++]=id;
                gates[node].Active++;
            }
        }

        bool HasClearance(int id,int node)
        {
            ref readonly var c=ref cars[id];
            int exit=itinerary[c.Next];
            int ahead=0;
            if(gates[node].Active>0)
            {
                // A two-arm bend or lane drop retains the alternating single gate.
                if(gates[node].Phases==0 && !paths[id].Circulating) return false;
                for(int i=0;i<activeCount;i++)
                {
                    int other=active[i];
                    ref readonly var a=ref cars[other];
                    if(routes.Lanes[a.Arc].To!=node) continue;
                    bool sameExit=itinerary[a.Next]==exit && a.ExitLane==c.ExitLane;
                    if(a.Arc==c.Arc && a.Lane==c.Lane)
                    {
                        // A following vehicle may use the identical curve once
                        // its predecessor is at cruise speed and safely ahead.
                        if(!sameExit || a.Crossing<12) return false;
                        ahead++;
                    }
                    else if(sameExit || (paths[id].Circulating ?
                        RingConflict(id,other) : !paths[id].Disjoint(paths[other]))) return false;
                }
            }
            // Budget a downstream berth for every car still crossing, even
            // when the first one has not yet joined the outbound queue.
            ref readonly var lane=ref routes.Lanes[exit];
            if(ahead>0 && lane.Exit-lane.Entry<ahead*Spacing) return false;
            return EntryGap(exit,c.ExitLane)>=(ahead+1)*Spacing;
        }

        // Reserve the remainder of each circulating path. Bound every pair
        // of sampled segments by half a vehicle diagonal plus a chord.
        // An entering car yields until the conflicting sector clears.
        bool RingConflict(int id,int other)
        {
            const int n=CrossingPath.Samples;
            int first=other*n;
            while(first<(other+1)*n && distances[first]<cars[other].Crossing) first++;
            for(int i=id*n;i<(id+1)*n;i++)
            {
                float len=distances[i]-(i==id*n ? 0 : distances[i-1]);
                for(int j=first;j<(other+1)*n;j++)
                {
                    float gap=5+len+distances[j]-(j==other*n ? 0 : distances[j-1]);
                    if(V.DistanceSquared(tracks[i],tracks[j])<gap*gap) return true;
                }
            }
            return false;
        }

        void Release(int id,int node)
        {
            gates[node].Active--;
            int i=0;
            while(active[i]!=id) i++;
            active[i]=active[--activeCount];
        }
    }
}
