using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Metropolis.Foundation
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
                void Run(int seconds)
                {
                    for(int i=0;i<seconds*10;i++) clock.Advance(100000);
                    vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
                    ui.Refresh(clock,string.Empty);
                }
                yield return null;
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
                orbit.Focus(440,-130);
                orbit.Zoom(-.8f); orbit.Zoom(-.46f); orbit.Move(1,true);
                Run(73);
                if(flow.Queued==0) throw new InvalidOperationException("No traffic queue");
                yield return Capture(folder,"02-junction");
                // Same simulation tick, now close enough to inspect the high-detail models.
                orbit.Focus(482,-126);
                orbit.Zoom(-.8f);
                orbit.Drag(new Vector2(36/.27f,32/.22f),Screen.height,true);
                orbit.Move(1,true);
                vehicles.Draw(flow,(float)clock.Alpha,orbit.Eye);
                yield return Capture(folder,"02b-fleet");
                // Sample clearance and both queues before stopping demand at 330 s.
                var fleetView=orbit.View;
                orbit.View=(new Vector2(465,-125),65f,-77f,33f);
                Run(9);
                yield return Capture(folder,"02c-yellow");
                orbit.View=fleetView;
                orbit.Focus(435.75f,-91);
                orbit.Drag(new Vector2(-36/.27f,-39/.22f),Screen.height,true);
                orbit.Move(1,true);
                Run(7);
                yield return Capture(folder,"02d-dual-queues");
                orbit.Focus(440,-130);
                orbit.Zoom(.8f);
                orbit.Move(1,true);
                Run(31);
                yield return Capture(folder,"02e-signals");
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
                var jade=city;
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
                SwitchCity(CityMap.JadeInlet);
                if(city!=jade || clock.Tick!=tick || !orbit.View.Equals(view))
                    throw new InvalidOperationException("Failed to resume Jade Inlet");
                yield return Capture(folder,"07-resumed");
                // Use the player tool so the road batch, shadows and traffic
                // all rebuild together. Keep the west junction signalised.
                ui.RoadCommand("roundabout");
                roads.Point(new Vector3(440,0,-130),4,true);
                ui.RoadCommand("roundabout");
                if(city.Roads.RoundaboutCount!=1 || flow.SignalCount!=10)
                    throw new InvalidOperationException("Roundabout did not replace four signals");
                ui.RoadCommand("flowHeavy");
                orbit.View=(new Vector2(440,-130),88f,-16f,68f);
                int untilNoon=(720+1440-(int)((clock.Tick/SimulationClock.Hz+Daylight.StartMinute)%1440))%1440;
                while(untilNoon>0)
                {
                    int step=Math.Min(60,untilNoon);
                    Run(step);
                    untilNoon-=step;
                    yield return null;
                }
                yield return Capture(folder,"08-roundabout");
                orbit.View=(new Vector2(440,-130),184f,-38f,49f);
                Run(0);
                var names=new[]{"winter","spring","summer","autumn"};
                foreach(int season in new[]{1,2,3,0})
                {
                    ui.SetSeasonPreview(season);
                    ui.Refresh(clock,string.Empty);
                    yield return Capture(folder,"09-"+names[season]);
                }
                ui.SetSeasonPreview(-1);
                ui.Refresh(clock,string.Empty);
                Debug.Log("Traffic review captured: "+folder);
                Application.OpenURL(new Uri(folder+Path.DirectorySeparatorChar).AbsoluteUri);
            }
            finally
            {
                previous=sampleTime=Now;
                sampleTick=clock.Tick;
                reviewing=false;
            }
        }
    }
}
