using System;
using System.IO;
using Metropolis.Foundation;
using V = System.Numerics.Vector2;

// Optional offline replay of the demonstration maps. Keep pair checks outside
// the measured simulation loop and out of the Player.
static class TrafficReplay
{
    // The fleet tests bound all models by a 4.26 m x 2.18 m footprint.
    const float Length=2.13f, Width=1.09f;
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
                int n=0;
                for(int id=0;id<TrafficSimulation.Capacity;id++)
                {
                    if(!flow.TryPose(id,1,out var pose)) continue;
                    if(!float.IsFinite(pose.Position.LengthSquared()+pose.Forward.LengthSquared()))
                        throw new InvalidOperationException($"{map} invalid pose at tick {tick}, slot {id}");
                    for(int j=0;j<n;j++)
                        if(Intersect(poses[j],pose))
                            throw new InvalidOperationException($"{map} overlap at tick {tick}: {poses[j].Position}, {pose.Position}");
                    poses[n++]=pose;
                }
                if(n!=flow.Count) throw new InvalidOperationException($"{map} inconsistent count at tick {tick}");
            }
            if(trips==0 || flow.Count!=0 || flow.Completed!=trips)
                throw new InvalidOperationException($"{map} incomplete trips: {flow.Completed}/{trips}");
            Console.WriteLine($"PASS {map} {trips} arrivals, no overlapping footprints");
        }
    }
}
