using System;
using NUnit.Framework;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation.Tests
{
    public sealed class FoundationTests
    {
        [Test]
        public void TwoFingerScrollAccumulatesBothAxesWithoutZoom()
        {
            var frame = new MapGestures();
            frame.Scroll(8,0,true,true,false);
            frame.Scroll(0,-6,true,true,false);
            frame.Scroll(-2,3,true,true,false);
            frame.Resolve(false,out var x,out var y,out var zoom,out var pinch);
            Assert.AreEqual(6,x);
            Assert.AreEqual(-3,y);
            Assert.AreEqual(0,zoom);
            Assert.IsFalse(pinch);
        }

        [Test]
        public void SpreadZoomsInAndPinchZoomsOutWithoutMomentum()
        {
            var frame = new MapGestures();
            frame.Scroll(11,-2,true,false,true);
            frame.Magnify(.15);
            frame.Magnify(.05);
            frame.Resolve(false,out var x,out var y,out var zoom,out var pinch);
            Assert.IsTrue(pinch);
            Assert.AreEqual(-.2,zoom,.00001);
            Assert.AreEqual(0,x);
            Assert.AreEqual(0,y);
            frame = default;
            frame.Magnify(-.2);
            frame.Resolve(false,out _,out _,out zoom,out pinch);
            Assert.IsTrue(pinch);
            Assert.AreEqual(.2,zoom,.00001);
        }

        [Test]
        public void MouseWheelChangesRangeOnly()
        {
            var frame = new MapGestures();
            frame.Scroll(3,1,false,false,false);
            frame.Resolve(false,out var x,out var y,out var zoom,out var pinch);
            Assert.AreEqual(0,x);
            Assert.AreEqual(0,y);
            Assert.IsFalse(pinch);
            Assert.AreEqual(-.14,zoom,.00001);
            frame = default;
            frame.Scroll(0,-10,true,false,false);
            frame.Resolve(false,out _,out _,out zoom,out _);
            Assert.Greater(zoom,0);
        }

        [Test]
        public void ReducedMotionIgnoresInertiaButKeepsFingerMovement()
        {
            var frame = new MapGestures();
            frame.Scroll(double.NaN,0,true,true,false);
            frame.Magnify(double.PositiveInfinity);
            Assert.IsFalse(frame.HasInput);
            frame.Scroll(1,2,true,true,false);
            frame.Scroll(3,4,true,false,true);
            frame.Resolve(false,out var x,out var y,out _,out _);
            Assert.AreEqual(4,x);
            Assert.AreEqual(6,y);
            frame.Resolve(true,out x,out y,out _,out _);
            Assert.AreEqual(1,x);
            Assert.AreEqual(2,y);
        }

        [Test]
        public void FramePercentilesUseTheLatestSamplesOnly()
        {
            var history = new FrameTimes();
            history.Record(9000000);
            for (int i = 1; i <= 200; i++) history.Record(1000*i);
            history.Percentiles(out var p95, out var p99);
            Assert.AreEqual(190d,p95);
            Assert.AreEqual(198d,p99);
            history.Clear();
            history.Record(1234);
            history.Percentiles(out p95, out p99);
            Assert.AreEqual(1.234,p95,.00001);
            Assert.AreEqual(p95,p99);
        }

        [TestCase(24)]
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void SameTenSecondsAtDifferentFrameRates(int fps)
        {
            var c = new SimulationClock();
            long prior = 0;
            for (long i = 1; i <= 10*fps; i++)
            {
                long now = 1000000*i/fps;
                c.Advance(now-prior);
                prior = now;
            }
            Assert.AreEqual(300L,c.Tick);
            Assert.AreEqual(0L,c.Backlog);
            Assert.AreEqual(0d,c.Alpha);
        }

        [TestCase(24)]
        [TestCase(60)]
        [TestCase(144)]
        public void TopSpeedRunsAFullDayInThreeMinutes(int fps)
        {
            var clock = new SimulationClock();
            clock.SetSpeed(SimulationClock.MaxSpeed);
            long prior = 0;
            for (long i = 1; i <= 180*fps; ++i)
            {
                long now = 1000000*i/fps;
                clock.Advance(now-prior);
                prior = now;
            }
            Assert.AreEqual(1440*SimulationClock.Hz,clock.Tick);
            Assert.AreEqual(0,clock.Backlog);
            Assert.AreEqual(0,clock.Alpha);
        }

        [Test]
        public void FastForwardRecoversFromAStallWithoutSkippingTicks()
        {
            var clock = new SimulationClock();
            clock.Advance(50000);
            clock.TogglePause();
            clock.SetSpeed(SimulationClock.MaxSpeed);
            Assert.AreEqual(12,clock.Advance(250000));
            Assert.AreEqual(48,clock.Backlog);
            for(int i=0;i<7;i++) clock.Advance(16667);
            Assert.AreEqual(0,clock.Backlog);
            Assert.AreEqual(89,clock.Tick);
            clock.SetSpeed(1);
            clock.Advance(20000);
            Assert.AreEqual(90,clock.Tick);
            Assert.AreEqual(.10056,clock.Alpha,1e-6);
        }

        [Test]
        public void PauseAndSpeedPreserveFractionalProgress()
        {
            var c = new SimulationClock();
            c.Advance(50000);
            Assert.AreEqual(.5,c.Alpha);
            c.TogglePause();
            double render = c.RenderSeconds;
            Assert.AreEqual(0,c.Advance(10000000));
            Assert.AreEqual(render,c.RenderSeconds);
            c.SetSpeed(2);
            c.Advance(25000);
            Assert.AreEqual(3L,c.Tick);
            Assert.AreEqual(0d,c.Alpha);
            c.SetSpeed(4);
            c.Advance(25000);
            Assert.AreEqual(6L,c.Tick);
        }

        [Test]
        public void BacklogIsBoundedPerFrameButNeverDiscarded()
        {
            var c = new SimulationClock();
            c.SetSpeed(4);
            Assert.AreEqual(12,c.Advance(1000000));
            Assert.AreEqual(108L,c.Backlog);
            c.TogglePause();
            Assert.AreEqual(0,c.Advance(1000000));
            Assert.AreEqual(108L,c.Backlog);
            c.TogglePause();
            for (int i = 0; i < 9; ++i) c.Advance(0);
            Assert.AreEqual(120L,c.Tick);
            Assert.AreEqual(0L,c.Backlog);
        }

        [Test]
        public void CadencesMatchSimulationTime()
        {
            var c = new SimulationClock();
            var s = new TickScheduler();
            c.Stepped += s.Dispatch;
            int a=0,b=0,d=0,e=0,f=0;
            s.EveryTick += tick => a++;
            s.EveryThird += tick => b++;
            s.EverySixth += tick => d++;
            s.EachSecond += tick => e++;
            s.EveryFiveSeconds += tick => f++;
            for (int i = 0; i < 100; i++) c.Advance(100000);
            Assert.AreEqual(300,a); Assert.AreEqual(100,b); Assert.AreEqual(50,d);
            Assert.AreEqual(10,e); Assert.AreEqual(2,f);
        }

        [Test]
        public void InvalidCommandsLeaveClockUnchanged()
        {
            var c = new SimulationClock();
            Assert.Throws<ArgumentOutOfRangeException>(() => c.SetSpeed(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Advance(-1));
            Assert.Throws<OverflowException>(() => c.Advance(long.MaxValue));
            Assert.AreEqual(1,c.Speed);
            Assert.AreEqual(0L,c.Tick);
            Assert.AreEqual(0L,c.Backlog);
        }

        [Test]
        public void RebuiltRegionMatchesAcrossAllTileBoundaries()
        {
            var a = new RegionMap();
            var b = new RegionMap();
            int wet = 0, dry = 0;
            for (int j=0; j<=RegionMap.Cells; j++)
            for (int i=0; i<=RegionMap.Cells; i++)
            {
                float h = a.Vertex(i,j);
                if (h != b.Vertex(i,j)) Assert.Fail("Non-repeatable height");
                if (h > 0) dry++; else wet++;
                if (i%RegionMap.Tile == 0 || j%RegionMap.Tile == 0)
                {
                    if (h != a.Height(i*RegionMap.Pitch-RegionMap.Half,j*RegionMap.Pitch-RegionMap.Half))
                        Assert.Fail("Tile boundary mismatch");
                }
            }
            Assert.IsTrue(wet>0 && dry>0);
        }

        [Test]
        public void GroundSamplingUsesBothMeshTriangles()
        {
            var map = new RegionMap();
            int i=150, j=175;
            float x=i*RegionMap.Pitch-RegionMap.Half, z=j*RegionMap.Pitch-RegionMap.Half;
            float shared = .25f*(map.Vertex(i+1,j)+map.Vertex(i,j+1));
            Assert.AreEqual(shared+.5f*map.Vertex(i,j),map.Height(x+2,z+2),.0001);
            Assert.AreEqual(shared+.5f*map.Vertex(i+1,j+1),map.Height(x+6,z+6),.0001);
            Assert.AreEqual(0f,map.Surface(-2000,-2000));
        }

        internal static byte[] SurveyBytes(string name="Taipei",[System.Runtime.CompilerServices.CallerFilePath] string source="")
        {
            var dir=System.IO.Path.GetDirectoryName(source);
            return System.IO.File.ReadAllBytes(System.IO.Path.Combine(dir,"../../Resources/Atlas/"+name+".bytes"));
        }

        [Test]
        public void AtlasValidatesSurveysBeforeOpeningAndKeepsTheCurrentCity()
        {
            var bytes=SurveyBytes("Tamsui");
            var grid=new TaiwanTerrain(bytes,CityMap.Tamsui);
            Assert.AreEqual(301560,grid.East);
            Assert.AreEqual(2773100,grid.North);
            Assert.AreEqual(2.43f,grid.Elevation(0,0),.001f);
            Assert.AreEqual(-.97f,grid.Elevation(-400,0),.001f);
            Assert.AreEqual(2.45f,grid.Elevation(-1000,0),.001f);
            Assert.Throws<System.IO.InvalidDataException>(()=>new TaiwanTerrain(bytes));
            var atlas=new CityAtlas(name=>SurveyBytes(name=="Tamsui" ? "Taipei" : name));
            var touqian=atlas.Open(CityMap.Touqian);
            Assert.Throws<System.IO.InvalidDataException>(()=>atlas.Open(CityMap.Tamsui));
            Assert.IsFalse(atlas.Visited(CityMap.Tamsui));
            Assert.AreSame(touqian,atlas.Open(CityMap.Touqian));
            Assert.AreEqual(306200,atlas.Terrain(CityMap.Keelung).Survey.East);
            Assert.IsFalse(atlas.Visited(CityMap.Keelung));
        }

        [Test]
        public void TouqianKeepsSurveyElevationsSeparateFromTheRiverSurface()
        {
            byte[] bytes=SurveyBytes("Touqian");
            Assert.Throws<System.IO.InvalidDataException>(()=>new TaiwanTerrain(bytes,CityMap.Tamsui));
            var grid=new TaiwanTerrain(bytes,CityMap.Touqian);
            Assert.AreEqual(251480,grid.East);
            Assert.AreEqual(2744820,grid.North);
            Assert.AreEqual(26.9f,grid.Elevation(0,0),.001f);
            Assert.AreEqual(17.63f,grid.Elevation(-1000,1000),.001f);
            Assert.AreEqual(35.8f,grid.Elevation(1000,-1000),.001f);
            var map=new RegionMap(grid);
            Assert.Less(map.Height(0,0),0);
            Assert.Greater(map.Height(500,500),0);
            Assert.Greater(map.Height(-500,-500),0);
            for(int x=-1024;x<=1024;x+=8)
            {
                bool water=false;
                for(int z=-1024;z<=1024;z+=8)
                    if(map.Height(x,z)<0) { water=true; break; }
                Assert.IsTrue(water,$"No channel at X={x}");
            }
            foreach(int side in new[]{-RegionMap.Half,RegionMap.Half})
            for(int i=-RegionMap.Half;i<=RegionMap.Half;i+=RegionMap.Pitch)
            {
                Assert.AreEqual(grid.LocalHeight(i,side),map.Height(i,side),.001f);
                Assert.AreEqual(grid.LocalHeight(side,i),map.Height(side,i),.001f);
            }
        }

        [Test]
        public void TouqianTrafficUsesBothBridgesAndReplacesOnlyTheSelectedSignals()
        {
            var city=new CityAtlas(name=>SurveyBytes(name)).Open(CityMap.Touqian);
            var roads=city.Roads;
            var flow=city.Traffic;
            Assert.AreEqual(4,flow.EntranceCount);
            Assert.AreEqual(14,flow.SignalCount);
            Assert.AreEqual(889977,roads.Funds);
            int bridges=0;
            foreach(var path in roads.Paths) if(path.BridgeMetres>0) bridges++;
            Assert.AreEqual(2,bridges);
            bool west=false,east=false;
            for(int tick=1;tick<=9900;tick++)
            {
                if(tick==6301) flow.SetDemand(TrafficDemand.Heavy);
                flow.Step();
                if(tick==90)
                {
                    Assert.IsTrue(flow.TryPose(0,1,out var first));
                    Assert.Greater(first.Position.X,RegionMap.Limit-20);
                    Assert.Less(first.Forward.X,0);
                }
                if(tick==294*30 || tick==301*30)
                {
                    var junction=roads.JunctionNear(TrafficExample.TouqianEast,1);
                    bool visible=false;
                    for(int i=0;i<flow.SignalCount;i++)
                    {
                        int arc=flow.SignalApproach(i);
                        var edge=roads.Edges[arc/2];
                        if((arc%2==0 ? edge.To : edge.From)!=junction) continue;
                        var from=(arc%2==0 ? edge.From : edge.To).Point;
                        if(tick==294*30 && (from.X<=junction.Point.X || from.Y<=junction.Point.Y)) continue;
                        visible|=flow.SignalAt(i)==(tick==294*30 ? SignalAspect.Yellow : SignalAspect.Left);
                    }
                    Assert.IsTrue(visible,"Mac review must capture clearance and protected left turns");
                }
                if(tick%30!=0 || (east && west)) continue;
                for(int slot=0;slot<TrafficSimulation.Capacity;slot++)
                {
                    if(!flow.TryPose(slot,1,out var pose)) continue;
                    V p=pose.Position;
                    if(city.Terrain.NaturalHeight(p.X,p.Y)>=0) continue;
                    east|=p.X>0;
                    west|=p.X<0;
                }
            }
            Assert.IsTrue(east && west);
            Assert.Greater(flow.Queued,0);
            long trips=flow.Count+flow.Completed;
            flow.SetDemand(TrafficDemand.Off);
            for(int i=0;i<36000 && flow.Count>0;i++) flow.Step();
            Assert.AreEqual(trips,flow.Completed);
            var node=roads.JunctionNear(TrafficExample.TouqianEast,1);
            Assert.IsTrue(roads.ToggleRoundabout(node));
            flow.Synchronize();
            Assert.AreEqual(10,flow.SignalCount);
            Assert.IsTrue(roads.Undo());
            flow.Synchronize();
            Assert.AreEqual(14,flow.SignalCount);
            for(int left=3;left>=0;left--)
            {
                Assert.IsTrue(roads.Undo());
                flow.Synchronize();
                Assert.AreEqual(left,flow.EntranceCount);
            }
        }

        [Test]
        public void TouqianDiagonalUsesOneCircularCurbAndRestoresBothJunctions()
        {
            var city=new CityAtlas(key=>SurveyBytes(key)).Open(CityMap.Touqian);
            var net=city.Roads;
            V south=new V(104,-578),north=new V(-160,620);
            var link=new RoadPath();
            link.Trace(south,null,north,RoadKind.Boulevard,0);
            Assert.AreEqual(RoadError.None,net.Build(link));
            int edges=net.Edges.Count;
            foreach(var centre in new[]{south,north})
            {
                var node=net.JunctionNear(centre,1);
                Assert.AreEqual(centre==south ? 4 : 5,node.Degree);
                Assert.IsTrue(net.ToggleRoundabout(node));
                Assert.AreEqual(2,node.CircleLanes);
                Assert.Greater(node.CircleRadius,30);
                Assert.AreEqual(node.CircleRadius+8,node.CircleSetback,.01f);
                Assert.AreSame(node,net.RoundaboutAt(centre-V.UnitX*28));
                Assert.AreEqual(edges,net.Edges.Count);
            }
            var shape=new RoadGeometry(city.Terrain) { InstancedStreets=true };
            shape.Render(net,false);
            foreach(var centre in new[]{south,north})
            {
                var island=shape.Props.Find(p=>p.Kind==RoadGeometry.Prop.Garden && V.Distance(p.Point,centre)<1);
                Assert.AreEqual(1,island.Scale);
                foreach(var crown in shape.Canopies)
                    Assert.GreaterOrEqual(V.Distance(crown.Point,centre),7+crown.Radius);
            }
            Assert.IsTrue(net.Undo());
            Assert.IsTrue(net.Undo());
            Assert.AreEqual(0,net.RoundaboutCount);
            shape.Render(net,false);
            Assert.IsFalse(shape.Props.Exists(p=>p.Kind==RoadGeometry.Prop.Garden));
            Assert.AreEqual(edges,net.Edges.Count);
        }

        [TestCase("StreetProps",11)]
        [TestCase("TaiwanFleet",2)]
        public void StreetCatalogContainsCompleteIndexedMeshes(string key,int count)
        {
            using var data=new System.IO.BinaryReader(new System.IO.MemoryStream(SurveyBytes(key)));
            Assert.AreEqual(0x31525453u,data.ReadUInt32());
            Assert.AreEqual(count,data.ReadInt32());
            for(int model=0;model<count;model++)
            {
                int n=data.ReadInt32(),size=data.ReadInt32(),finishes=0;
                Assert.That(n,Is.InRange(3,65535));
                Assert.That(size,Is.InRange(3,300000));
                Assert.AreEqual(0,size%3);
                if(model>=6) Assert.Less(size/3,200);
                for(int i=0;i<n;i++)
                {
                    float x=data.ReadSingle(),y=data.ReadSingle(),z=data.ReadSingle();
                    float a=data.ReadSingle(),b=data.ReadSingle(),c=data.ReadSingle();
                    if(!(Math.Abs(x)<=7.1f && Math.Abs(z)<=7.1f && y>=-.01f && y<11 &&
                        Math.Abs(a*a+b*b+c*c-1)<.002f)) Assert.Fail($"Invalid {key} model {model} vertex {i}");
                    if(key=="TaiwanFleet" && (Math.Abs(x)>1.1f || Math.Abs(z)>2.13f || y>2))
                        Assert.Fail("Vehicle exceeds lane envelope");
                    int kind=(int)(data.ReadUInt32()>>24);
                    if(kind>9) Assert.Fail("Unknown material");
                    finishes|=1<<kind;
                }
                if(key=="TaiwanFleet") Assert.AreEqual(63,finishes);
                if(model==2) Assert.AreNotEqual(0,finishes&(1<<7));
                if(model==4) Assert.AreNotEqual(0,finishes&(1<<8));
                for(int j=0;j<size;j++) if(data.ReadUInt16()>=n) Assert.Fail("Invalid street index");
            }
            Assert.AreEqual(data.BaseStream.Length,data.BaseStream.Position);
        }

        [TestCase(97,RoadKind.Avenue)]
        [TestCase(155,RoadKind.Avenue)]
        [TestCase(97,RoadKind.Boulevard)]
        public void TouqianEastAcceptsASecondEastboundArmAndRoundabout(int y,RoadKind kind)
        {
            var city=new CityAtlas(name=>SurveyBytes(name)).Open(CityMap.Touqian);
            var net=city.Roads;
            var p=new RoadPath();
            var centre=TrafficExample.TouqianEast;
            p.Trace(centre,null,new V(842,y),kind,0);
            Assert.AreEqual(RoadError.None,net.Build(p));
            var node=net.JunctionNear(centre,1);
            Assert.AreEqual(5,node.Degree);
            var mesh=new RoadGeometry(city.Terrain);
            mesh.Render(net,false);
            Assert.IsFalse(mesh.Vertices.Exists(v=>v.Rgb==0xffc44b),"No keep-clear grid at a signal (article 173)");
            Assert.IsTrue(mesh.Vertices.Exists(v=>v.Rgb==0x389776));
            Assert.IsTrue(mesh.Vertices.Exists(v=>v.Rgb==0xe7463d));
            int edges=net.Edges.Count,paths=net.Paths.Count;
            Assert.IsTrue(net.ToggleRoundabout(node));
            Assert.AreEqual(paths,net.Paths.Count);
            Assert.AreEqual(edges,net.Edges.Count);
            Assert.AreEqual(2,node.CircleLanes);
            Assert.Greater(node.CircleRadius,17.75f);
            Assert.That(node.CircleSetback-node.CircleRadius,Is.InRange(5f,10f));
            mesh.Render(net,false);
            Assert.IsFalse(mesh.Vertices.Exists(v=>v.Rgb==0xffc44b));
            // The five crossings should all begin just outside the same ring.
            foreach(var edge in net.Edges)
            {
                if(edge.From!=node && edge.To!=node) continue;
                float start=edge.From==node ? edge.Start : edge.End;
                float sign=edge.From==node ? 1 : -1;
                float station=start+sign*(node.CircleSetback+.5f);
                V direction=edge.Path.Tangent(station)*sign;
                V side=new V(-direction.Y,direction.X);
                V corner=edge.Path.At(station)+side*(edge.Path.Spec.Width*.37f);
                Assert.IsTrue(mesh.Vertices.Exists(v=>v.Rgb==0x389776 && V.Distance(corner,v.Point)<.2f),
                    "Missing crossing at "+corner);
            }
            Assert.IsTrue(net.ToggleRoundabout(net.RoundaboutAt(centre)));
            Assert.AreEqual(0,node.CircleSetback);
            city.Traffic.Synchronize();
            Assert.AreEqual(15,city.Traffic.SignalCount);
        }

        [Test]
        public void TouqianRoadReviewFitsTheNorthBank()
        {
            var map=new CityAtlas(name=>SurveyBytes(name)).Terrain(CityMap.Touqian);
            var roads=new RoadNetwork(map.NaturalHeight);
            var path=new RoadPath();
            void Build(V start,V end,RoadKind kind,V? bend=null)
            {
                path.Trace(start,bend,end,kind,0);
                Assert.AreEqual(RoadError.None,roads.Build(path),$"{kind} at {start}");
                Assert.AreEqual(0,path.BridgeMetres);
            }
            Build(new V(240,10),new V(240,440),RoadKind.Street);
            var junction=new V(240,200);
            path.Trace(junction,null,new V(-220,200),RoadKind.Street,0);
            Assert.AreEqual(RoadError.Water,roads.Check(path));
            Build(junction,new V(480,370),RoadKind.Boulevard,new V(380,200));
            Assert.AreEqual(3,roads.Edges.Count);
            for(int i=0;i<4;i++)
            {
                float z=240-52*i;
                var kind=(RoadKind)i;
                Build(new V(685,z),new V(756,z),kind);
                Build(new V(756,z),new V(818,z),kind);
                Build(new V(818,z),new V(910,z+24),kind,new V(865,z));
            }
        }

        [Test]
        public void TamsuiStartsWithACrossingAndFourWorkingBoundaryEntrances()
        {
            var atlas=new CityAtlas(name=>SurveyBytes(name));
            var terrain=atlas.Terrain(CityMap.Tamsui);
            Assert.IsFalse(atlas.Visited(CityMap.Tamsui));
            var city=atlas.Open(CityMap.Tamsui);
            Assert.AreSame(terrain,city.Terrain);
            Assert.AreEqual(8,city.Roads.Paths.Count);
            Assert.AreEqual(480,city.Roads.Paths[7].BridgeMetres,.01);
            Assert.AreEqual(904213,city.Roads.Funds);
            Assert.AreEqual(4,city.Traffic.EntranceCount);
            for(int i=0;i<2000;i++) city.Clock.Advance(100000);
            Assert.Greater(city.Traffic.Count,0);
            long trips=city.Traffic.Completed+city.Traffic.Count;
            city.Traffic.SetDemand(TrafficDemand.Off);
            for(int i=0;i<10000 && city.Traffic.Count>0;i++) city.Clock.Advance(100000);
            Assert.AreEqual(0,city.Traffic.Count);
            Assert.AreEqual(trips,city.Traffic.Completed);
        }

        [Test]
        public void ReturningToACityRestoresItsClockRoadHistoryAndTraffic()
        {
            var atlas=new CityAtlas(name=>SurveyBytes(name));
            var touqian=atlas.Open(CityMap.Touqian);
            var funds=touqian.Roads.Funds;
            Assert.IsTrue(touqian.Roads.Undo());
            touqian.Traffic.Synchronize();
            touqian.Clock.SetSpeed(SimulationClock.MaxSpeed);
            for(int i=0;i<100;i++) touqian.Clock.Advance(50000);
            int cars=touqian.Traffic.Count;
            Assert.Greater(cars,0);
            var tamsui=atlas.Open(CityMap.Tamsui);
            tamsui.Clock.TogglePause();
            for(int i=0;i<20;i++)
            {
                atlas.Open(CityMap.Keelung).Clock.Advance(100000);
                Assert.AreSame(tamsui,atlas.Open(CityMap.Tamsui));
                Assert.AreSame(touqian,atlas.Open(CityMap.Touqian));
            }
            Assert.AreEqual(1200,touqian.Clock.Tick);
            Assert.AreEqual(8,touqian.Clock.Speed);
            Assert.AreEqual(cars,touqian.Traffic.Count);
            Assert.AreEqual(60,atlas.Open(CityMap.Keelung).Clock.Tick);
            Assert.IsTrue(tamsui.Clock.Paused);
            Assert.AreEqual(0,tamsui.Clock.Tick);
            Assert.AreEqual(0,tamsui.Traffic.Count);
            Assert.IsFalse(tamsui.Roads.CanRedo);
            Assert.IsTrue(touqian.Roads.Redo());
            Assert.AreEqual(funds,touqian.Roads.Funds);
            Assert.AreEqual(904213,tamsui.Roads.Funds);
        }

        [Test]
        public void CompleteGradingMatchesIncrementalConstructionAwayFromTheLastEdit()
        {
            var atlas=new CityAtlas(name=>SurveyBytes(name));
            var city=atlas.Open(CityMap.Touqian);
            var reference=new RegionMap(city.Terrain.Survey);
            var graph=new RoadNetwork(reference.NaturalHeight);
            TrafficExample.Build(graph,CityMap.Touqian,()=>reference.Grade(graph));
            city.Terrain.Grade(city.Roads,true);
            for(int z=0;z<=RegionMap.Cells;z++)
            for(int x=0;x<=RegionMap.Cells;x++)
                if(Math.Abs(reference.Vertex(x,z)-city.Terrain.Vertex(x,z))>.001f)
                    Assert.Fail($"Different ground level at {x}, {z}");
        }

        [Test]
        public void TaipeiPreservesSurveyOrientationAndInterpolatesBetweenSamples()
        {
            var grid=new TaiwanTerrain(SurveyBytes());
            Assert.AreEqual(6.01f,grid.Elevation(0,0),.001f);
            Assert.AreEqual(5.92f,grid.Elevation(20,20),.001f);
            Assert.AreEqual(6.32f,grid.Elevation(-20,-20),.001f);
            Assert.AreEqual(50.21f,grid.Elevation(0,1000),.001f);
            Assert.AreEqual(-2.08f,grid.Elevation(0,-440),.001f);
            float mid=(6.01f+grid.Elevation(20,0)+grid.Elevation(0,20)+5.92f)/4;
            Assert.AreEqual(mid,grid.Elevation(10,10),.001f);
            var map=new RegionMap(grid);
            Assert.AreEqual(6.01f-TaiwanTerrain.WaterLevel,map.Height(0,0),.001f);
            Assert.AreEqual(0,map.Surface(0,-440));
            for(int i=-RegionMap.Half;i<=RegionMap.Half;i+=RegionMap.Pitch)
            foreach(int side in new[]{-RegionMap.Half,RegionMap.Half})
            {
                Assert.AreEqual(grid.Elevation(i,side)-TaiwanTerrain.WaterLevel,map.Height(i,side),.001f);
                Assert.AreEqual(grid.Elevation(side,i)-TaiwanTerrain.WaterLevel,map.Height(side,i),.001f);
            }
        }

        [Test]
        public void TaipeiCrossesKeelungRiverOnAllFourRoadTypes()
        {
            var map=new RegionMap(new TaiwanTerrain(SurveyBytes()));
            foreach(RoadKind kind in Enum.GetValues(typeof(RoadKind)))
            {
                var graph=new RoadNetwork(map.NaturalHeight);
                var path=new RoadPath();
                path.Trace(new System.Numerics.Vector2(0,-160),null,new System.Numerics.Vector2(0,-950),kind,0);
                Assert.AreEqual(RoadError.None,graph.Build(path));
                Assert.AreEqual(1,path.Bridges.Count);
                Assert.GreaterOrEqual(path.DeckAt(280).Surface(0),6);
                map.Grade(graph);
                Assert.AreEqual(map.NaturalHeight(0,-440),map.Height(0,-440));
            }
        }

        [Test]
        public void TaipeiCurvedBridgeFitsLeveeAndExtendsTheDemoNetwork()
        {
            var map=new RegionMap(new TaiwanTerrain(SurveyBytes()));
            var graph=new RoadNetwork(map.NaturalHeight);
            TrafficExample.Build(graph,()=>map.Grade(graph));
            var path=new RoadPath();
            path.Trace(new System.Numerics.Vector2(440,-290),new System.Numerics.Vector2(440,-625),
                new System.Numerics.Vector2(278,-975),RoadKind.Avenue,0);
            Assert.AreEqual(RoadError.None,graph.Check(path));
            var quote=path.Cost;
            var budget=graph.Funds;
            Assert.Greater(path.BridgeMetres,200);
            Assert.AreEqual(RoadError.None,graph.Build(path));
            map.Grade(graph);
            Assert.AreEqual(budget-quote,graph.Funds);
            var bridge=graph.Paths[7];
            Assert.AreEqual(RoadError.Conflict,graph.Check(bridge));
            Assert.AreEqual(path.BridgeMetres,bridge.BridgeMetres);
            var mesh=new RoadGeometry(map);
            mesh.Render(graph,false);
            Assert.IsTrue(mesh.Indices.TrueForAll(i=>i>=0 && i<mesh.Vertices.Count));
            Assert.AreEqual(3,new TrafficSimulation(graph).EntranceCount);
            Assert.IsTrue(graph.Undo());
            Assert.AreEqual(budget,graph.Funds);
            Assert.IsFalse(graph.HasBridges);
        }

        [Test]
        public void TaipeiRejectsInvalidSurveyData()
        {
            Assert.Throws<System.IO.InvalidDataException>(()=>new TaiwanTerrain(Array.Empty<byte>()));
            byte[] bytes=SurveyBytes();
            bytes[4]++;
            Assert.Throws<System.IO.InvalidDataException>(()=>new TaiwanTerrain(bytes));
            bytes[4]--;
            Array.Copy(BitConverter.GetBytes(-32767f),0,bytes,16,4);
            Assert.Throws<System.IO.InvalidDataException>(()=>new TaiwanTerrain(bytes));
        }

        [Test]
        public void TaipeiExampleRetainsRoadEditingAndBoundaryTraffic()
        {
            var map=new RegionMap(new TaiwanTerrain(SurveyBytes()));
            var graph=new RoadNetwork(map.NaturalHeight);
            TrafficExample.Build(graph,()=>map.Grade(graph));
            Assert.AreEqual(7,graph.Paths.Count);
            var cash=graph.Funds;
            Assert.IsTrue(graph.Undo());
            map.Grade(graph);
            Assert.AreEqual(6,graph.Paths.Count);
            Assert.IsTrue(graph.Redo());
            map.Grade(graph);
            Assert.AreEqual(cash,graph.Funds);
            var flow=new TrafficSimulation(graph);
            Assert.AreEqual(3,flow.EntranceCount);
            for(int i=0;i<6000;i++) flow.Step();
            Assert.Greater(flow.Count,0);
            long trips=flow.Completed+flow.Count;
            flow.SetDemand(TrafficDemand.Off);
            for(int i=0;i<30000 && flow.Count>0;i++) flow.Step();
            Assert.AreEqual(0,flow.Count);
            Assert.AreEqual(trips,flow.Completed);
        }

        [Test]
        public void MinimapRoundTripsAndCameraStaysInsideSurvey()
        {
            for (int x=-1536; x<=1536; x+=8)
                Assert.AreEqual(x,RegionMap.ToWorld(RegionMap.ToMap(x)),.001);
            Assert.AreEqual(1024f,RegionMap.Bound(2400));
            Assert.AreEqual(-1024f,RegionMap.Bound(-2500));
        }
    }
}
