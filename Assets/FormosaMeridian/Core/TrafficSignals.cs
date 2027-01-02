using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public enum SignalAspect { Red, Yellow, Green, Left }

    public sealed partial class TrafficSimulation
    {
        // Pair opposing approaches by their local headings. An unmatched arm
        // (including the stem of a T) gets a phase of its own.
        const int Hz=SimulationClock.Hz;
        const int StartupTicks=3*Hz, YellowTicks=3*Hz, MinimumRedTicks=2*Hz, GapTicks=2*Hz;
        struct Gate
        {
            // Even slots serve through/right. The next odd slot protects left turns.
            public int First, Phase, Phases, Elapsed, Gap, Active;
            public SignalAspect State;
            public bool Starting;
        }
        Gate[] gates;
        int[] signals,signalNodes,phase,opposite,clearanceTicks;
        bool[] demand;
        Movements[] movements;
        public int SignalCount => signals.Length;
        public int SignalRevision { get; private set; }
        public int SignalApproach(int index) => signals[index];
        public SignalAspect SignalAt(int index) => Aspect(signals[index]);

        internal Movements SignalTurns(int index) => movements[signals[index]];
        internal int OppositeSignal(int index) => opposite[index];
        internal RoadNode SignalNode(int index) => roads.Nodes[routes.Lanes[signals[index]].To];

        internal float StopBarOffset(int index)
        {
            var lane=routes.Lanes[signals[index]];
            var approach=new RoadApproach(lane.Edge,roads.Nodes[lane.To]);
            return approach.StopLine ? approach.BarStart+RoadApproach.BarWidth*.5f : 0;
        }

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
            if(phase[arc]!=(gate.Phase & ~1)) return SignalAspect.Red;
            if((gate.Phase&1)==0)
                return (movements[arc]&(Movements.Through|Movements.Right))!=0 ? gate.State : SignalAspect.Red;
            if((movements[arc]&Movements.Left)==0) return SignalAspect.Red;
            return gate.State==SignalAspect.Green ? SignalAspect.Left : gate.State;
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
            opposite=new int[arms];
            Array.Fill(opposite,-1);
            demand=new bool[2*arms];
            clearanceTicks=new int[2*arms];
            Array.Fill(clearanceTicks,MinimumRedTicks);
            movements=new Movements[phase.Length];
            nodes=arms=0;
            for(int n=0;n<routes.NodeCount;n++)
            {
                var node=roads.Nodes[n];
                if(!node.HasSignals) continue;
                signalNodes[nodes++]=n;
                ref var gate=ref gates[n];
                gate.State=SignalAspect.Red;
                gate.Starting=true;
                gate.First=2*arms;
                int start=arms;
                foreach(int edge in roads.Incident(node))
                    signals[arms++]=2*edge+(roads.Edges[edge].To==node ? 0 : 1);
                for(int i=start;i<arms;i++)
                {
                    int a=signals[i];
                    V incoming=routes.Lanes[a].Heading(routes.Lanes[a].Edge.Length);
                    movements[a]=RoadApproach.Allowed(roads,node,routes.Lanes[a].Edge);
                    if(phase[a]>=0) continue;
                    int partner=-1;
                    float best=-.8f;

                    for(int j=i+1;j<arms;j++)
                    {
                        int b=signals[j];
                        if(phase[b]>=0) continue;
                        float dot=V.Dot(incoming,routes.Lanes[b].Heading(routes.Lanes[b].Edge.Length));
                        if(dot<best) { best=dot; partner=j; }
                    }
                    phase[a]=gate.Phases;
                    gate.Phases+=2;
                    if(partner>=0)
                    {
                        phase[signals[partner]]=phase[a];
                        opposite[i]=partner;
                        opposite[partner]=i;
                    }
                }
                // The slower or longer of two opposing movements determines
                // the clearance interval. Compute it only when the graph changes.
                for(int i=start;i<arms;i++)
                {
                    int a=signals[i];
                    if((movements[a]&Movements.Through)==0) continue;
                    int slot=gate.First+phase[a];
                    clearanceTicks[slot]=Math.Max(clearanceTicks[slot],ThroughClearance(a,node));
                }
            }
            Array.Clear(plannedAt,0,plannedAt.Length);
            activeCount=0;
            SignalRevision++;
        }

        // Art. 231, vehicles only. W runs from the approach stop line to
        // the start of the far road. L = 6 m, V is the approach limit in m/s.
        int ThroughClearance(int arc,RoadNode node)
        {
            ref readonly var lane=ref routes.Lanes[arc];
            var edge=lane.Edge;
            float stop=edge.Length-edge.Trim(node)-new RoadApproach(edge,node).BarStart;
            V origin=edge.Path.At(lane.Station(stop)), incoming=lane.Heading(edge.Length);
            float width=0;
            foreach(int index in roads.Incident(node))
            {
                if(index==arc/2) continue;
                var other=roads.Edges[index];
                var leg=other.Outgoing(node);
                int sign=Math.Sign(leg.End-leg.Start);
                V heading=leg.Path.Tangent(leg.Start)*sign;
                if(V.Dot(incoming,heading)<=0 || RoadApproach.Classify(incoming,heading)!=Movements.Through)
                    continue;
                V end=leg.Path.At(leg.Start+sign*other.Trim(node));
                width=Math.Max(width,V.Distance(origin,end));
            }
            return (int)MathF.Ceiling(Hz*(width+6)/lane.Speed);
        }

        // Give each movement a turn in cyclic order, skipping empty calls.
        // A queued driver behind another movement cannot use an arrow yet.
        static int NextCall(in Gate gate,bool[] calls)
        {
            for(int k=1;k<gate.Phases;k++)
            {
                // Serve the protected arrow before the through movement of
                // each pair. No vehicle needs to wait inside the junction.
                int candidate=(((gate.Phase^1)+k)%gate.Phases)^1;
                if(calls[gate.First+candidate]) return candidate;
            }
            return gate.Phase;
        }

        void AdvanceSignals()
        {
            if(signalNodes.Length==0) return;
            Array.Clear(demand,0,demand.Length);
            for(int id=0;id<Capacity;id++)
            {
                ref readonly var c=ref cars[id];
                if(c.Arc<0 || c.Next==c.End || c.Reserved || c.Stop-c.Distance>65 || Leader(id,c)>=0) continue;
                int arc=c.Arc;
                if(routes.Lanes[arc].Continuous) arc=itinerary[LastPiece(c.Next,c.End)];
                if(phase[arc]<0) continue;
                int first=gates[routes.Lanes[arc].To].First;
                demand[first+phase[arc]+(c.Turn==Inner ? 1 : 0)]=true;
            }
            foreach(int node in signalNodes)
            {
                ref var g=ref gates[node];
                g.Elapsed++;
                if(g.Starting)
                {
                    // Art. 232: hold all approaches on red for the first 3 s.
                    if(g.Elapsed<StartupTicks) continue;
                    g.Starting=false;
                    g.Phase=demand[g.First+1] ? 1 : 0;
                    if(!demand[g.First+g.Phase]) g.Phase=NextCall(g,demand);
                    g.State=SignalAspect.Green;
                }
                else if(g.State==SignalAspect.Green)
                {
                    bool left=(g.Phase&1)!=0;
                    bool busy=demand[g.First+g.Phase];
                    g.Gap=busy ? 0 : Math.Min(GapTicks,g.Gap+1);
                    int max=(left ? 10 : 22)*Hz;
                    if(g.Elapsed<(left ? 4 : 6)*Hz) continue;
                    if(g.Elapsed<max && g.Gap<GapTicks) continue;
                    // Rest on a through green if nobody else needs the junction.
                    // An arrow always clears back to normal operation.
                    if(!left && NextCall(g,demand)==g.Phase)
                    {
                        g.Elapsed=Math.Min(max,g.Elapsed);
                        continue;
                    }
                    g.State=SignalAspect.Yellow;
                }
                else if(g.State==SignalAspect.Yellow)
                {
                    if(g.Elapsed<YellowTicks) continue;
                    g.State=SignalAspect.Red;
                }
                else
                {
                    if(g.Elapsed<clearanceTicks[g.First+g.Phase] || g.Active!=0) continue;
                    int next=NextCall(g,demand);
                    if(next==g.Phase && !demand[g.First+next]) next&=~1;
                    g.Phase=next;
                    g.State=SignalAspect.Green;
                }
                g.Elapsed=g.Gap=0;
                SignalRevision++;
            }
        }

        // Only heads of queues compete. The active set includes both the cars
        // committed on green and those already inside the junction.
        readonly int[] waiting=new int[Capacity], active=new int[Capacity];
        readonly CrossingPath[] paths=new CrossingPath[Capacity];
        readonly float[] distances=new float[Capacity*CrossingPath.Samples];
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
                    lengths[id]=paths[id].Measure(distances,id*CrossingPath.Samples);
                }
                if(phase[c.Arc]>=0 && Aspect(c.Arc)!=(c.Turn==Inner ? SignalAspect.Left : SignalAspect.Green)) continue;
                int target=routes.Lanes[c.Arc].To;
                if(roads.Nodes[target].HasStopSign && !CanLeaveLocalT(id,target)) continue;
                if(paths[id].Circulating && tick%RingStride!=0) continue;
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
                if(paths[id].Circulating && plannedAt[id]!=tick) Forecast(id);
                c.Reserved=true;
                active[activeCount++]=id;
                gates[node].Active++;
            }
        }

        // Give a local street priority over its minor alley. Coming to a
        // complete stop is independent of how long the car has been queued.
        bool CanLeaveLocalT(int id,int node)
        {
            ref var c=ref cars[id];
            bool minor=routes.Lanes[c.Arc].Edge.Path.Kind==RoadKind.Alley;
            if(minor)
            {
                if(c.Distance<c.Stop-.001f || c.Speed>.01f) return false;
                if(c.StoppedTicks<Hz) { c.StoppedTicks++; return false; }
            }
            else if(c.Turn!=Inner) return true;

            // A main-road left turn waits for oncoming through traffic.
            // Reserved cars are checked separately against the swept paths.
            for(int i=0;i<Capacity;i++)
            {
                ref readonly var other=ref cars[i];
                if(i==id || other.Arc<0 || other.Reserved || other.Next==other.End ||
                    other.Stop-other.Distance>40 || Leader(i,other)>=0) continue;
                int arc=routes.Lanes[other.Arc].Continuous ? itinerary[LastPiece(other.Next,other.End)] : other.Arc;
                ref readonly var lane=ref routes.Lanes[arc];
                if(lane.To!=node || lane.Edge.Path.Kind==RoadKind.Alley || arc==c.Arc) continue;
                if(!minor && other.Turn==Inner) continue;
                if(other.Stop-other.Distance<=Math.Max(Spacing,other.Speed*(minor ? 4 : 3))) return false;
            }
            return true;
        }

        bool HasClearance(int id,int node)
        {
            ref readonly var c=ref cars[id];
            int exit=itinerary[c.Next];
            int ahead=0;
            if(gates[node].Active>0)
            {
                // A two-arm bend or lane drop retains the alternating single gate.
                if(roads.Nodes[node].Degree<3) return false;
                for(int i=0;i<activeCount;i++)
                {
                    int other=active[i];
                    ref readonly var a=ref cars[other];
                    if(routes.Lanes[a.Arc].To!=node) continue;
                    bool sameExit=itinerary[a.Next]==exit && a.ExitLane==c.ExitLane;
                    if(paths[id].Circulating)
                    {
                        // Keep FIFO at a shared exit and leave room for its queue.
                        if(sameExit)
                        {
                            if(lengths[other]-a.Crossing+Spacing>lengths[id]) return false;
                            ahead++;
                        }
                        if(plannedAt[id]!=tick) Forecast(id);
                        if(RingConflict(id,other)) return false;
                    }
                    else if(a.Arc==c.Arc && a.Lane==c.Lane)
                    {
                        // A following vehicle may use the identical curve once
                        // its predecessor is at cruise speed and safely ahead.
                        if(!sameExit || a.Crossing<12) return false;
                        ahead++;
                    }
                    else if(sameExit || !paths[id].Disjoint(paths[other])) return false;
                }
            }
            // Budget a downstream berth for every car still crossing, even
            // when the first one has not yet joined the outbound queue.
            ref readonly var lane=ref routes.Lanes[exit];
            if(ahead>0 && lane.Exit-lane.Entry<ahead*Spacing) return false;
            return EntryGap(exit,c.ExitLane)>=(ahead+1)*Spacing;
        }

        // Vehicles that have committed never brake in the circle. Forecast
        // the same fixed steps as Move, comparing simultaneous positions rather
        // than locking every sector all the way to the exit. All reservations
        // start on a common 100 ms grid. Scratch storage stays per slot.
        // A near-full lap at the largest 72 m radius takes about 76 s.
        const int RingStride=3, Horizon=900;
        readonly long[] plannedAt=new long[Capacity];
        readonly int[] samples=new int[Capacity];
        readonly V[] predicted=new V[Capacity*Horizon];
        readonly V[] headings=new V[Capacity*Horizon];

        void Forecast(int id)
        {
            ref readonly var c=ref cars[id];
            plannedAt[id]=tick;
            float speed=c.Speed, approach=c.Distance, distance=0;
            int offset=id*CrossingPath.Samples;
            for(int i=0;i<Horizon;i++)
            {
                int k=id*Horizon+i;
                predicted[k]=paths[id].Sample(Math.Min(distance,lengths[id]),distances,offset,out headings[k]);
                if(distance>=lengths[id]) { samples[id]=i+1; return; }
                for(int j=0;j<RingStride;j++)
                {
                    if(approach<c.Stop-.001f)
                        Approach(ref approach,ref speed,c.Stop,routes.Lanes[c.Arc].Speed,6);
                    else
                    {
                        speed=Math.Min(6,speed+3*Dt);
                        distance+=speed*Dt;
                    }
                }
            }
            // A path beyond the prediction window gets exclusive use.
            samples[id]=0;
        }

        bool RingConflict(int id,int other)
        {
            if(samples[id]==0 || samples[other]==0) return true;
            int elapsed=(int)((tick-plannedAt[other])/RingStride);
            int count=Math.Min(samples[id],samples[other]-elapsed);
            for(int i=0;i<count;i++)
            {
                int k=id*Horizon+i, m=other*Horizon+elapsed+i;
                V d=predicted[k]-predicted[m];
                // Two half diagonals plus relative motion to the nearest sample.
                if(d.LengthSquared()>5.6f*5.6f) continue;
                V a=headings[k], b=headings[m];
                // Parallel lanes have room even when their bounding circles
                // overlap. Include a margin for yaw and interpolation.
                float width=1.09f*(1+Math.Abs(V.Dot(a,b)))+2.13f*Math.Abs(a.X*b.Y-a.Y*b.X)+.95f;
                if(Math.Abs(d.X*a.Y-d.Y*a.X)<width && Math.Abs(d.X*b.Y-d.Y*b.X)<width) return true;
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
