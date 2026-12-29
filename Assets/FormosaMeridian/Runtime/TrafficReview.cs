using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace FormosaMeridian.Foundation
{
    public sealed partial class WorldSession
    {
        IEnumerator ReviewTraffic()
        {
            reviewing=true;
            try
            {
                string folder=Path.Combine(Application.persistentDataPath,"TrafficReviews",
                    DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(folder);
                welcome.Automated=true;
                while(welcome.Step==Arrival.Intro && welcome.Progress<.54f) yield return null;
                yield return Capture(folder,"00a-title");
                while(welcome.Step==Arrival.Intro) yield return null;
                yield return Capture(folder,"00b-taiwan");
                foreach(var map in new[]{CityMap.Keelung,CityMap.Tamsui,CityMap.Touqian})
                {
                    welcome.Choose(map);
                    while(welcome.Step==Arrival.Approach) yield return null;
                    if(welcome.Step!=Arrival.Region || welcome.Selected!=map || maps.Atlas.Visited(map))
                        throw new InvalidOperationException("Unexpected welcome selection: "+map);
                    yield return Capture(folder,"00c-"+map);
                }
                welcome.StartCity();
                while(welcome!=null)
                {
                    if(welcome.Step==Arrival.Region) throw new InvalidOperationException("Welcome mount failed");
                    yield return null;
                }
                if(city.Id!=CityMap.Touqian || clock.Tick!=0)
                    throw new InvalidOperationException("Expected a fresh Touqian start");
                void Run(int seconds)
                {
                    for(int i=0;i<seconds*10;i++) clock.Advance(100000);
                    vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
                    ui.Refresh(clock,string.Empty);
                }
                yield return null;
                var junction=TrafficExample.TouqianEast;
                var centre=new Vector2(junction.X,junction.Y);
                yield return Capture(folder,"00-bridges");
                orbit.View=(new Vector2(RegionMap.Limit-56,320),192f,0f,65f);
                Run(3);
                if(!flow.TryPose(0,1,out var first) || first.Position.X<RegionMap.Limit-20 || first.Forward.X>=0)
                    throw new InvalidOperationException("Missing inbound traffic at east boundary");
                yield return Capture(folder,"00-entry");
                TrafficView();
                Run(207);
                if(flow.Completed==0 || flow.Count==0) throw new InvalidOperationException("No test traffic");
                yield return Capture(folder,"01-traffic");
                ui.RoadCommand("flowHeavy");
                ui.Handle("language");
                orbit.View=(centre,112f,0f,74f);
                Run(73);
                if(flow.Queued==0) throw new InvalidOperationException("No traffic queue");
                yield return Capture(folder,"02-junction");
                // Same simulation tick, now close enough to inspect the high-detail models.
                orbit.View=(centre+new Vector2(20,34),65f,69f,32f);
                vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
                yield return Capture(folder,"02b-fleet");
                // Sample clearance and both queues before stopping demand at 330 s.
                orbit.View=(centre+new Vector2(17,-12),65f,-53f,30f);
                Run(11);
                yield return Capture(folder,"02c-yellow");
                orbit.View=(centre,92f,-12f,65f);
                Run(7);
                yield return Capture(folder,"02c-left");
                orbit.View=(centre+new Vector2(18,31),65f,37f,81f);
                Run(8);
                yield return Capture(folder,"02d-dual-queues");
                orbit.View=(centre,118f,0f,75f);
                Run(21);
                yield return Capture(folder,"02e-signals");
                // North bank, looking across the boulevard at the parking bays.
                orbit.View=(new Vector2(471,146),68f,37f,72f);
                Run(0);
                yield return Capture(folder,"02f-parking");
                ui.Handle("language");
                TrafficView();
                ui.RoadCommand("flowOff");
                for(int i=0;i<120 && flow.Count>0;i++)
                {
                    Run(10);
                    if(i%10==0) yield return null;
                }
                if(flow.Count!=0) throw new InvalidOperationException("Queue did not drain");
                yield return Capture(folder,"03-drained");
                ui.RoadCommand("flowNormal");
                var touqian=city;
                long tick=clock.Tick;
                var view=orbit.View;
                ui.Modal("maps");
                yield return Capture(folder,"04-maps");
                SwitchCity(CityMap.Tamsui);
                if(city.Id!=CityMap.Tamsui || flow.EntranceCount!=4)
                    throw new InvalidOperationException("Missing Tamsui crossing");
                yield return Capture(folder,"05-tamsui");
                SwitchCity(CityMap.Keelung);
                if(city.Id!=CityMap.Keelung || flow.EntranceCount!=3)
                    throw new InvalidOperationException("Missing Keelung network");
                yield return Capture(folder,"06-keelung");
                SwitchCity(CityMap.Touqian);
                if(city!=touqian || clock.Tick!=tick || !orbit.View.Equals(view))
                    throw new InvalidOperationException("Failed to resume Touqian");
                yield return Capture(folder,"07-resumed");
                // Use the player tool so the road batch, shadows and traffic
                // all rebuild together. Keep the west junction signalised.
                ui.RoadCommand("road");
                int funds=city.Roads.Funds;
                ui.RoadCommand("road1");
                roads.Point(new Vector3(440,0,564),4,true);
                roads.Point(new Vector3(740,0,564),4,true);
                roads.Cancel();
                ui.RoadCommand("road0");
                roads.Point(new Vector3(590,0,564),4,true);
                roads.Point(new Vector3(590,0,427),4,true);
                roads.Cancel();
                flow.Synchronize();
                var local=new System.Numerics.Vector2(590,564);
                if(city.Roads.JunctionNear(local,1)?.HasStopSign!=true || flow.SignalCount!=14)
                    throw new InvalidOperationException("Missing stop-controlled alley");
                orbit.View=(new Vector2(590,556),65f,0f,64f);
                Run(0);
                yield return Capture(folder,"07a-alley-stop");
                ui.RoadCommand("undo");
                ui.RoadCommand("undo");
                if(city.Roads.Funds!=funds || city.Roads.JunctionNear(local,1)!=null)
                    throw new InvalidOperationException("Temporary alley not removed");
                ui.RoadCommand("road2");
                bool angle=roads.Angle;
                if(angle) ui.RoadCommand("angle");
                var point=new Vector3(centre.x,0,centre.y);
                roads.Point(point,4,true);
                roads.Point(new Vector3(842,0,97),4,true);
                if(angle) ui.RoadCommand("angle");
                flow.Synchronize();
                if(city.Roads.JunctionNear(junction,1)?.Degree!=5 || flow.SignalCount!=15)
                    throw new InvalidOperationException("Missing fifth approach");
                orbit.View=(centre,135f,0f,68f);
                Run(0);
                yield return Capture(folder,"07b-five-way");
                ui.RoadCommand("roundabout");
                roads.Point(point,4,true);
                ui.RoadCommand("roundabout");
                if(city.Roads.RoundaboutCount!=1 || flow.SignalCount!=10 ||
                    city.Roads.JunctionNear(junction,1).CircleLanes!=2)
                    throw new InvalidOperationException("Roundabout did not replace five signals");
                int edges=city.Roads.Edges.Count;
                ui.RoadCommand("demo");
                roads.Point(point,4,false);
                if(roads.HasTarget || roads.Junction==null)
                    throw new InvalidOperationException("Remove tool missed the island");
                roads.Point(point,4,true);
                ui.RoadCommand("demo");
                if(city.Roads.RoundaboutCount!=0 || flow.SignalCount!=15 || city.Roads.Edges.Count!=edges)
                    throw new InvalidOperationException("Removing island must keep all roads");
                ui.RoadCommand("undo");
                if(city.Roads.RoundaboutCount!=1 || flow.SignalCount!=10 || city.Roads.Edges.Count!=edges)
                    throw new InvalidOperationException("Undo did not restore the roundabout");
                ui.RoadCommand("testTools");
                ui.RoadCommand("flowHeavy");
                float setback=city.Roads.RoundaboutAt(junction).CircleSetback;
                if(setback<=0) throw new InvalidOperationException("Missing shared five-way curb");
                ui.RoadCommand("roundabout");
                orbit.View=(centre,Math.Max(114f,setback*3.4f),-16f,68f);
                int untilNoon=(720+1440-(int)((clock.Tick/SimulationClock.Hz+Daylight.StartMinute)%1440))%1440;
                while(untilNoon>0)
                {
                    int step=Math.Min(60,untilNoon);
                    Run(step);
                    untilNoon-=step;
                    yield return null;
                }
                yield return Capture(folder,"08-roundabout");
                ui.RoadCommand("testTools");
                orbit.View=(centre,184f,-38f,49f);
                Run(0);
                var names=new[]{"winter","spring","summer","autumn"};
                foreach(int season in new[]{1,2,3,0})
                {
                    ui.RoadCommand("season"+season);
                    ui.Refresh(clock,string.Empty);
                    yield return Capture(folder,"09-"+names[season]);
                }
                ui.RoadCommand("seasonPreview");
#if UNITY_EDITOR || DEVELOPMENT_BUILD || FORMOSA_MERIDIAN_TEST_TOOLS
                int seed=ReviewSeed();
                yield return RunBatch(Path.Combine(folder,"RoadTests"),seed,false);
                // Preserve the original photographs and the failure report
                // even when the first generated layout exposes a regression.
                if(fifthPassed) yield return PhotographFifth(folder,seed);
                SavePlayerTrace(folder);
#endif
                PackReview(folder);
                ui.Refresh(clock,string.Empty);
                Debug.Log("Traffic review captured: "+folder);
                Application.OpenURL(new Uri(folder+Path.DirectorySeparatorChar).AbsoluteUri);
            }
            finally
            {
                previous=sampleTime=Now;
                if(welcome!=null) welcome.Automated=false;
                sampleTick=clock?.Tick ?? 0;
                reviewing=false;
            }
        }
    }
}
