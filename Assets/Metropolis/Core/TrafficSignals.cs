using System;
using V=System.Numerics.Vector2;

namespace Metropolis.Foundation
{
    public enum SignalAspect { Red, Yellow, Green, Left }

    public sealed partial class TrafficSimulation
    {
        // Pair opposing approaches by their local headings. An unmatched arm
        // (including the stem of a T) gets a phase of its own.
        const int Hz=SimulationClock.Hz;
        const int YellowTicks=3*Hz, AllRedTicks=2*Hz, GapTicks=2*Hz;
        struct Gate
        {
            // Even slots serve through/right. The next odd slot protects left turns.
            public int First, Phase, Phases, Elapsed, Gap, Active;
            public SignalAspect State;
        }
        Gate[] gates;
        int[] signals,signalNodes,phase;
        bool[] demand,canTurnLeft;
        public int SignalCount => signals.Length;
        public int SignalRevision { get; private set; }
        public int SignalApproach(int index) => signals[index];
        public SignalAspect SignalAt(int index) => Aspect(signals[index]);

        internal bool LeftLens(int index) => canTurnLeft[signals[index]];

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
            if((gate.Phase&1)==0) return gate.State;
            if(!canTurnLeft[arc]) return SignalAspect.Red;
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
            demand=new bool[2*arms];
            canTurnLeft=new bool[phase.Length];
            nodes=arms=0;
            for(int n=0;n<routes.NodeCount;n++)
            {
                var node=roads.Nodes[n];
                if(!node.HasSignals) continue;
                signalNodes[nodes++]=n;
                ref var gate=ref gates[n];
                gate.State=SignalAspect.Green;
                gate.First=2*arms;
                int start=arms;
                foreach(int edge in roads.Incident(node))
                    signals[arms++]=2*edge+(roads.Edges[edge].To==node ? 0 : 1);
                for(int i=start;i<arms;i++)
                {
                    int a=signals[i];
                    V incoming=routes.Lanes[a].Heading(routes.Lanes[a].Edge.Length);
                    for(int j=start;j<arms;j++)
                    {
                        if(i==j) continue;
                        V outgoing=routes.Lanes[signals[j]^1].Heading(0);
                        if(TurnSide(incoming,outgoing)==Inner) { canTurnLeft[a]=true; break; }
                    }
                    if(phase[a]>=0) continue;
                    int partner=-1;
                    float best=-.8f;

                    for(int j=i+1;j<arms;j++)
                    {
                        int b=signals[j];
                        if(phase[b]>=0) continue;
                        float dot=V.Dot(incoming,routes.Lanes[b].Heading(routes.Lanes[b].Edge.Length));
                        if(dot<best) { best=dot; partner=b; }
                    }
                    phase[a]=gate.Phases;
                    gate.Phases+=2;
                    if(partner>=0) phase[partner]=phase[a];
                }
            }
            Array.Clear(plannedAt,0,plannedAt.Length);
            activeCount=0;
            SignalRevision++;
        }

        // Give each movement a turn in cyclic order, skipping empty calls.
        // A queued driver behind another movement cannot use an arrow yet.
        static int NextCall(in Gate gate,bool[] calls)
        {
            for(int k=1;k<gate.Phases;k++)
            {
                int candidate=(gate.Phase+k)%gate.Phases;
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
                if(g.State==SignalAspect.Green)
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
                    if(g.Elapsed<AllRedTicks || g.Active!=0) continue;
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
        const int RingStride=3, Horizon=200;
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
