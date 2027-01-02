using System;
using System.IO;
using FormosaMeridian.Foundation;
using V = System.Numerics.Vector2;

// Optional offline replay of the demonstration maps. Keep pair checks outside
// the measured simulation loop and out of the Player.
static class TrafficReplay
{
    // The fleet tests bound all models by a 4.26 m x 2.18 m footprint.
    internal const float Length=2.13f, Width=1.09f;
    static V Right(V v) => new V(v.Y,-v.X);
    static float Radius(V axis,V heading) =>
        Length*MathF.Abs(V.Dot(axis,heading))+Width*MathF.Abs(V.Dot(axis,Right(heading)));

    static bool Intersect(in VehiclePose a,in VehiclePose b)
    {
        V delta=a.Position-b.Position;
        if(delta.LengthSquared()>=4*(Length*Length+Width*Width)) return false;
        V f=a.Forward,g=b.Forward;
        bool Overlap(V axis) => MathF.Abs(V.Dot(delta,axis))<Radius(axis,f)+Radius(axis,g);
        return Overlap(f) && Overlap(Right(f)) && Overlap(g) && Overlap(Right(g));
    }

    public static void Check(int roundabouts=0)
    {
        var atlas=new CityAtlas(key=>File.ReadAllBytes(Path.Combine("Assets","Resources","Atlas",key+".bytes")));
        var poses=new VehiclePose[TrafficSimulation.Capacity];
        foreach(var map in new[]{CityMap.Touqian,CityMap.Tamsui,CityMap.Keelung})
        {
            var city=atlas.Open(map);
            var flow=city.Traffic;
            if(roundabouts>0)
            {
                V east=map==CityMap.Touqian ? TrafficExample.TouqianEast : new V(440,-130);
                foreach(var node in city.Roads.Nodes)
                    if(node.Degree==4 && (roundabouts==2 || V.DistanceSquared(node.Point,east)<.01f) && !city.Roads.ToggleRoundabout(node))
                        throw new InvalidOperationException($"Cannot convert {map} {node.Point}");
                if(city.Roads.RoundaboutCount!=roundabouts) throw new InvalidOperationException("Missing island");
                flow.Synchronize();
                Console.Write($"{roundabouts} roundabout(s) · ");
            }
            string label=map.ToString();
            long trips=0, queuedSteps=0;
            for(int tick=1;tick<=60000;tick++)
            {
                if(tick==6301) flow.SetDemand(TrafficDemand.Heavy);
                if(tick==24001)
                {
                    trips=flow.Count+flow.Completed;
                    flow.SetDemand(TrafficDemand.Off);
                }
                flow.Step();
                if(tick>6300 && tick<=9900) queuedSteps+=flow.Queued;
                if(tick==9900)
                    Console.WriteLine($"{map} 330 s: {flow.Count} vehicles, {flow.Completed} arrived, {flow.Queued} waiting, heavy mean queue {queuedSteps/3600d:F2}");
                if(tick>24000 && flow.Count==0) break;
                CheckBodies(flow,poses,label,tick);
            }
            if(trips==0 || flow.Count!=0 || flow.Completed!=trips)
                throw new InvalidOperationException($"{map} incomplete trips: {flow.Completed}/{trips}");
            Console.WriteLine($"PASS {map} {trips} arrivals, no overlapping footprints");
        }
    }

    static void CheckBodies(TrafficSimulation flow,VehiclePose[] poses,string map,int tick,RoadNode circle=null)
    {
        int n=0;
        for(int id=0;id<TrafficSimulation.Capacity;id++)
        {
            if(!flow.TryPose(id,1,out var pose)) continue;
            if(!float.IsFinite(pose.Position.LengthSquared()+pose.Forward.LengthSquared()))
                throw new InvalidOperationException($"{map} invalid pose at tick {tick}, slot {id}");
            if(circle!=null)
            {
                V delta=circle.Point-pose.Position;
                float along=Math.Max(0,Math.Abs(V.Dot(delta,pose.Forward))-Length);
                float across=Math.Max(0,Math.Abs(V.Dot(delta,Right(pose.Forward)))-Width);
                float kerb=circle.InnerRadius-2.65f;
                if(along*along+across*across<kerb*kerb)
                    throw new InvalidOperationException($"{map} island collision at tick {tick}, slot {id}");
            }
            for(int j=0;j<n;j++)
                if(Intersect(poses[j],pose))
                    throw new InvalidOperationException($"{map} overlap at tick {tick}: {poses[j].Position}, {pose.Position}");
            poses[n++]=pose;
        }
        if(n!=flow.Count) throw new InvalidOperationException($"{map} inconsistent count at tick {tick}");
    }

    public static void CheckManyArms()
    {
        var poses=new VehiclePose[TrafficSimulation.Capacity];
        // Isolate the Touqian south fork and feed all three approaches
        // from the boundary so that both turns face opposing traffic.
        foreach(int metres in new[]{29,44})
        {
            var net=new RoadNetwork((x,z)=>10);
            var path=new RoadPath();
            void Link(V a,V b,RoadKind kind,V? handle=null)
            {
                path.Trace(a,handle,b,kind,0);
                if(net.Build(path)!=RoadError.None) throw new InvalidOperationException("Cannot build south fork");
            }
            V start=new V(104,-578),seam=new V(-64,-904);
            Link(start,seam,RoadKind.Avenue,new V(-64,-802));
            V fork=path.At(path.Length-metres),branch=fork+new V(-110,176);
            Link(seam,new V(seam.X,-RegionMap.Limit),RoadKind.Avenue);
            Link(fork,branch,RoadKind.Boulevard);
            Link(start,new V(start.X,RegionMap.Limit),RoadKind.Avenue);
            Link(branch,new V(branch.X,RegionMap.Limit),RoadKind.Boulevard);
            ReplayJunction(net,net.JunctionNear(fork,1),$"South fork {metres} m",3,3,poses);
        }

        foreach(int count in new[]{5,6,8,10})
        {
            var net=new RoadNetwork((x,z)=>10);
            var path=new RoadPath();
            void Link(V start,V end)
            {
                path.Trace(start,null,end,RoadKind.Avenue,0);
                var error=net.Build(path);
                if(error!=RoadError.None) throw new InvalidOperationException($"{count} arms: {error}");
            }
            // Feed each arm from a perpendicular link at the map boundary.
            for(int i=0;i<count;i++)
            {
                float angle=.145f+i*2*MathF.PI/count;
                var d=new V(MathF.Cos(angle),MathF.Sin(angle));
                d*=910/Math.Max(Math.Abs(d.X),Math.Abs(d.Y));
                d=new V(MathF.Round(d.X),MathF.Round(d.Y));
                Link(V.Zero,d);
                Link(d,Math.Abs(d.X)>Math.Abs(d.Y) ? new V(Math.Sign(d.X)*RegionMap.Limit,d.Y)
                    : new V(d.X,Math.Sign(d.Y)*RegionMap.Limit));
            }
            ReplayJunction(net,net.JunctionNear(V.Zero,1),$"{count} arms",count,count,poses);
        }

        // Reproduce the oblique fifth arm on the north bank with two angles.
        foreach(int y in new[]{97,155})
        {
            var atlas=new CityAtlas(key=>File.ReadAllBytes(Path.Combine("Assets","Resources","Atlas",key+".bytes")));
            var net=atlas.Open(CityMap.Touqian).Roads;
            var path=new RoadPath();
            V centre=TrafficExample.TouqianEast;
            path.Trace(centre,null,new V(842,y),RoadKind.Avenue,0);
            if(net.Build(path)!=RoadError.None || net.JunctionNear(centre,1)?.Degree!=5)
                throw new InvalidOperationException($"Cannot add fifth arm at y={y}");
            ReplayJunction(net,net.JunctionNear(centre,1),$"Touqian 5 arms y={y}",15,4,poses);
        }
    }

    public static void CheckLocalStreet()
    {
        var poses=new VehiclePose[TrafficSimulation.Capacity];
        foreach(int sign in new[]{1,-1})
        {
            var net=new RoadNetwork((x,z)=>10);
            var path=new RoadPath();
            V street=V.UnitX*RegionMap.Limit;
            path.Trace(-street,null,street,RoadKind.Street,0);
            if(net.Build(path)!=RoadError.None) throw new InvalidOperationException("Cannot build through street");
            path.Trace(sign*V.UnitY*RegionMap.Limit,null,V.Zero,RoadKind.Alley,0);
            if(net.Build(path)!=RoadError.None) throw new InvalidOperationException("Cannot build minor alley");
            var node=net.JunctionNear(V.Zero,1);
            if(node?.HasStopSign!=true) throw new InvalidOperationException("Missing minor road stop");
            ReplayJunction(net,node,$"local T {sign}",0,3,poses);
        }
    }

    static void ReplayJunction(RoadNetwork net,RoadNode node,string name,int signals,int entries,VehiclePose[] poses)
    {
        var flow=new TrafficSimulation(net);
        foreach(bool ring in new[]{false,true})
        {
            if(ring && node.HasStopSign) break;
            string label=$"{name} · {(ring ? "roundabout" : node.HasStopSign ? "stop" : "signals")}";
            if(ring && !net.ToggleRoundabout(node)) throw new InvalidOperationException(label);
            flow.Synchronize();
            if(flow.SignalCount!=(ring ? signals-node.Degree : signals) || flow.EntranceCount!=entries)
                throw new InvalidOperationException($"Incorrect topology: {label}");
            flow.SetDemand(TrafficDemand.Heavy);
            long trips=0;
            for(int tick=1;tick<=95000;tick++)
            {
                if(tick==13501)
                {
                    trips=flow.Count+flow.Completed;
                    flow.SetDemand(TrafficDemand.Off);
                }
                flow.Step();
                CheckBodies(flow,poses,label,tick,ring ? node : null);
                if(tick>13500 && flow.Count==0) break;
            }
            if(trips==0 || flow.Count!=0 || flow.Completed!=trips)
                throw new InvalidOperationException($"{label} incomplete trips: {flow.Completed}/{trips}");
            Console.WriteLine($"PASS {label} {trips} arrivals, no overlapping footprints");
        }
    }
}
