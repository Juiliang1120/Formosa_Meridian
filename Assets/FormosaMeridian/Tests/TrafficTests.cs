using NUnit.Framework;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation.Tests
{
    public sealed class TrafficTests
    {
        const int Limit=RegionMap.Limit;
        static RoadNetwork Flat() => new RoadNetwork((x,z)=>10);
        static void Add(RoadNetwork graph,V a,V b,RoadKind kind=RoadKind.Street,V? bend=null,int level=0)
        {
            var path=new RoadPath();
            path.Trace(a,bend,b,kind,level);
            Assert.AreEqual(RoadError.None,graph.Build(path));
        }

        static TrafficSimulation Manual(RoadNetwork graph)
        {
            var flow=new TrafficSimulation(graph);
            flow.SetDemand(TrafficDemand.Off);
            return flow;
        }

        static void Run(TrafficSimulation flow,int ticks)
        {
            for(int i=0;i<ticks;i++) flow.Step();
        }

        [Test]
        public void FasterDetourWinsInBothDirections()
        {
            var net=Flat();
            V a=V.Zero,b=new V(200,0),c=new V(100,80);
            Add(net,a,b,RoadKind.Alley);
            Add(net,a,c,RoadKind.Avenue);
            Add(net,b,c,RoadKind.Avenue);
            var graph=new TrafficRoutes(net);
            var path=new int[3];
            Assert.AreEqual(2,graph.Find(0,1,path));
            Assert.AreEqual(2,path[0]); Assert.AreEqual(5,path[1]);
            Assert.AreEqual(2,graph.Find(1,0,path));
            Assert.AreEqual(4,path[0]); Assert.AreEqual(3,path[1]);
        }

        [Test]
        public void DisconnectedStopsNeverCreateAnInvalidTrip()
        {
            var net=Flat();
            var flow=new TrafficSimulation(net);
            Run(flow,60);
            Assert.IsFalse(flow.HasRoutes);
            Add(net,new V(-Limit,0),new V(-Limit+100,0));
            Add(net,new V(0,200),new V(100,200));
            Assert.IsFalse(flow.Dispatch(0,2));
            Assert.IsFalse(flow.Dispatch(0,0));
            Assert.IsFalse(flow.Dispatch(1,0));
            Assert.IsFalse(flow.Dispatch(2,3));
            Assert.AreEqual(0,flow.Count);
            Assert.AreEqual(1,flow.EntranceCount);
            for(int i=0;i<900;i++)
            {
                flow.Step();
                for(int j=0;j<TrafficSimulation.Capacity;j++)
                    if(flow.TryPose(j,1,out var pose))
                    {
                        Assert.Less(pose.Position.X,-Limit+100);
                        Assert.Greater(pose.Forward.X,0);
                    }
            }
            Assert.GreaterOrEqual(flow.Completed,2);
        }

        [TestCase(1,0,RoadKind.Alley)]
        [TestCase(-1,0,RoadKind.Street)]
        [TestCase(0,1,RoadKind.Avenue)]
        [TestCase(0,-1,RoadKind.Boulevard)]
        public void ReverseDrawnApproachOnlyAdmitsTrafficAtTheBoundary(int x,int z,RoadKind kind)
        {
            var net=Flat();
            V outward=new V(x,z);
            Add(net,outward*(Limit-100),outward*(Limit-1),kind);
            var flow=new TrafficSimulation(net);
            flow.SetDemand(TrafficDemand.Heavy);
            Run(flow,1200);
            Assert.IsFalse(flow.HasRoutes);
            Assert.AreEqual(0,flow.Count+flow.Completed);
            Assert.IsFalse(flow.Dispatch(1,0));
            Assert.AreEqual(outward*(Limit-9),RoadNetwork.SnapBoundary(outward*(Limit-9)));
            V edge=RoadNetwork.SnapBoundary(outward*(Limit-5));
            Assert.AreEqual(outward*Limit,edge);
            Assert.IsTrue(net.Undo());
            Add(net,outward*(Limit-100),edge,kind);
            flow.Step();
            Assert.IsTrue(flow.TryPose(0,0,out var car));
            Assert.AreEqual(Limit-2.3f,V.Dot(car.Position,outward),.001f);
            Assert.AreEqual(-outward,car.Forward);
        }

        [Test]
        public void CardinalSnapsAtFractionalCoordinatesStillRespectTheFullWidth()
        {
            var net=Flat();
            var path=new RoadPath();
            foreach(var axis in new[]{V.UnitX,V.UnitY,-V.UnitX,-V.UnitY})
            {
                V side=new V(axis.Y,-axis.X);
                for(int i=-500;i<500;i++)
                {
                    V a=axis*850+side*(i*1.7613f);
                    V b=RoadNetwork.SnapBoundary(RoadNetwork.Angle(a,a+axis*171,V.UnitX));
                    path.Trace(a,null,b,RoadKind.Boulevard,0);
                    Assert.AreEqual(RoadError.None,net.Check(path));
                    path.Trace(a,null,b+side*20,RoadKind.Boulevard,0);
                    Assert.AreEqual(RoadError.Bounds,net.Check(path));
                }
            }
        }

        [Test]
        public void RemovingLastEntranceStopsInlandTrafficUntilReconnected()
        {
            var net=Flat();
            Add(net,new V(800,0),new V(900,0));
            Add(net,new V(900,0),new V(Limit,0));
            var flow=new TrafficSimulation(net);
            flow.Step();
            Assert.AreEqual(1,flow.Count);
            Assert.IsTrue(net.Remove(net.Edges[1]));
            Run(flow,1800);
            Assert.AreEqual(1,net.Edges.Count);
            Assert.AreEqual(0,flow.EntranceCount);
            Assert.AreEqual(0,flow.Count+flow.Completed);
            Assert.IsTrue(net.Undo());
            flow.Step();
            Assert.IsTrue(flow.TryPose(0,0,out var car));
            Assert.Greater(car.Position.X,Limit-3);
            Assert.Less(car.Forward.X,0);
            Assert.IsTrue(net.Redo());
            Run(flow,1800);
            Assert.AreEqual(0,flow.Count+flow.Completed);
        }

        [TestCase(RoadKind.Alley)]
        [TestCase(RoadKind.Street)]
        [TestCase(RoadKind.Avenue)]
        [TestCase(RoadKind.Boulevard)]
        public void RightHandTrafficHonoursSpeedAndElevation(RoadKind kind)
        {
            var net=Flat();
            Add(net,new V(-Limit,0),new V(Limit,0),kind,null,6);
            var sim=Manual(net);
            Assert.IsTrue(sim.Dispatch(0,1)); Assert.IsTrue(sim.Dispatch(1,0));
            Run(sim,200);
            Assert.IsTrue(sim.TryPose(0,1,out var east));
            Assert.IsTrue(sim.TryPose(1,1,out var west));
            Assert.AreEqual(6,east.Level);
            Assert.AreEqual(RoadSpec.Get(kind).Speed,east.Speed*3.6f,.001);
            Assert.Less(east.Position.Y,0); Assert.Greater(west.Position.Y,0);
            Assert.AreEqual(-east.Position.Y,west.Position.Y,.001);
            Assert.Greater(east.Forward.X,0); Assert.Less(west.Forward.X,0);
        }

        [Test]
        public void FollowingDistanceSurvivesReuseOfDepartedSlot()
        {
            var net=Flat();
            Add(net,new V(-Limit,0),new V(-Limit+80,0));
            var sim=Manual(net);
            int launched=0;
            for(int i=0;i<1200;i++)
            {
                if(i%5==0 && sim.Dispatch(0,1)) launched++;
                sim.Step();
                for(int j=0;j<TrafficSimulation.Capacity;j++)
                {
                    if(!sim.TryPose(j,1,out var first)) continue;
                    for(int k=0;k<j;k++)
                        if(sim.TryPose(k,1,out var other))
                            Assert.GreaterOrEqual(V.Distance(first.Position,other.Position),TrafficSimulation.Spacing-.001f);
                }
            }
            Assert.Greater(launched,10);
            Run(sim,3000);
            Assert.AreEqual(launched,sim.Completed);
        }

        [TestCase(RoadKind.Alley)]
        [TestCase(RoadKind.Street)]
        [TestCase(RoadKind.Avenue)]
        [TestCase(RoadKind.Boulevard)]
        public void ReversedConstructionSeamDoesNotChangeFreeFlow(RoadKind kind)
        {
            var whole=Flat(); var split=Flat();
            V start=new V(Limit,0),end=start-new V(240,0),mid=start-new V(100,0);
            Add(whole,start,end,kind);
            Add(split,start,mid,kind);
            V next=mid-new V(kind==RoadKind.Boulevard?40:25,0);
            Add(split,next,mid,kind);
            Add(split,end,next,kind);
            var a=Manual(whole); var b=Manual(split);
            Assert.IsTrue(a.Dispatch(0,1)); Assert.IsTrue(b.Dispatch(0,3));
            for(int i=0;i<1800;i++)
            {
                a.Step(); b.Step();
                Assert.AreEqual(a.Count,b.Count);
                if(!a.TryPose(0,1,out var p)) break;
                Assert.IsTrue(b.TryPose(0,1,out var q));
                Assert.Less(V.Distance(p.Position,q.Position),.01f);
                Assert.AreEqual(p.Speed,q.Speed,.01f);
            }
            Assert.AreEqual(1,b.Completed);
            Assert.AreEqual(3,split.Edges.Count);
        }

        static int NodeAt(RoadNetwork net,V point)
        {
            for(int i=0;i<net.Nodes.Count;i++)
                if(net.Nodes[i].Point==point) return i;
            throw new System.ArgumentException("Missing test node: "+point);
        }

        [TestCase(RoadKind.Avenue,2.2f,6.2604f)]
        [TestCase(RoadKind.Boulevard,4.5f,8.9072f)]
        public void FourLaneRoadHasIndependentQueuesInBothDirections(RoadKind kind,float inner,float outer)
        {
            var net=Flat();
            Add(net,new V(Limit,0),new V(-Limit,0),kind);
            var flow=Manual(net);
            for(int from=0;from<2;from++)
            {
                Assert.IsTrue(flow.Dispatch(from,1-from));
                Assert.IsTrue(flow.Dispatch(from,1-from));
                Assert.IsFalse(flow.Dispatch(from,1-from));
            }
            Run(flow,300);
            for(int id=0;id<4;id++)
            {
                Assert.IsTrue(flow.TryPose(id,1,out var car));
                int sign=id<2 ? 1 : -1;
                Assert.AreEqual(sign*(id%2==0 ? inner : outer),car.Position.Y,.001);
                Assert.AreEqual(-sign,car.Forward.X,.001);
                Assert.AreEqual(50/3.6f,car.Speed,.001);
            }
            Run(flow,5000);
            Assert.AreEqual(4,flow.Completed);
        }

        [Test]
        public void LeftAndRightTurnsChooseSeparateLanesBeforeTheJoin()
        {
            var net=Flat();
            TrafficExample.Build(net);
            var flow=Manual(net);
            int north=NodeAt(net,new V(440,Limit)),east=NodeAt(net,new V(Limit,-130));
            int west=NodeAt(net,new V(270,Limit));
            Assert.IsTrue(flow.Dispatch(north,west));
            Assert.IsFalse(flow.Dispatch(north,west));
            Assert.IsTrue(flow.Dispatch(north,east));
            for(int tick=0;tick<2250;tick++)
            {
                flow.Step();
                Assert.IsTrue(flow.TryPose(0,1,out var right));
                Assert.IsTrue(flow.TryPose(1,1,out var left));
                Assert.AreEqual(433.7396f,right.Position.X,.001);
                Assert.AreEqual(437.8f,left.Position.X,.001);
            }
            // Both movements must leave the junction on the intended side.
            bool westward=false,eastward=false;
            for(int tick=0;tick<1200;tick++)
            {
                flow.Step();
                if(flow.TryPose(0,1,out var right))
                    westward|=right.Position.X<400 && right.Forward.X<-.99f;
                if(flow.TryPose(1,1,out var left))
                    eastward|=left.Position.X>480 && left.Forward.X>.99f;
            }
            Assert.IsTrue(westward && eastward);
            Run(flow,6000);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void ThroughTrafficPreparesForTheNextRightTurnOnTheBoulevard()
        {
            var net=Flat();
            TrafficExample.Build(net);
            var flow=Manual(net);
            int east=NodeAt(net,new V(Limit,-130)),northWest=NodeAt(net,new V(270,Limit));
            Assert.IsTrue(flow.Dispatch(east,northWest));
            bool inner=false,steered=false,outer=false,through=false,north=false;
            for(int tick=0;tick<6500;tick++)
            {
                flow.Step();
                if(!flow.TryPose(0,1,out var car)) break;
                V p=car.Position;
                if(p.X>700) inner|=System.Math.Abs(p.Y+125.5f)<.001f;
                if(p.X>500 && car.Forward.Y>.15f) steered=true;
                if(p.X>490 && p.X<550) outer|=System.Math.Abs(p.Y+121.0928f)<.001f;
                if(p.X<400 && p.X>320)
                {
                    Assert.AreEqual(-121.0928f,p.Y,.001f);
                    through=true;
                }
                if(p.Y>0) north|=car.Forward.Y>.99f;
            }
            Assert.IsTrue(inner && steered && outer && through && north);
            Assert.AreEqual(1,flow.Completed);
        }

        static RoadNetwork Narrowing()
        {
            var net=Flat();
            var start=new V(-Limit,0);
            Add(net,start,start+new V(130,0),RoadKind.Avenue);
            Add(net,start+new V(300,0),start+new V(130,0),RoadKind.Avenue);
            Add(net,start+new V(300,0),start+new V(600,0));
            return net;
        }

        [Test]
        public void LaneDropUsesAnOpenGapAndSteersAcrossAReversedJoin()
        {
            var flow=Manual(Narrowing());
            Assert.IsTrue(flow.Dispatch(0,3));
            Run(flow,100);
            Assert.IsTrue(flow.Dispatch(0,3));
            Run(flow,100);
            Assert.IsTrue(flow.Dispatch(0,3));
            Assert.IsTrue(flow.TryPose(1,1,out var before));
            Assert.AreEqual(-6.2604f,before.Position.Y,.001);
            bool steering=false,crossed=false;
            for(int tick=0;tick<400;tick++)
            {
                flow.Step();
                Assert.IsTrue(flow.TryPose(1,1,out var car));
                Assert.IsTrue(flow.TryPose(0,1,out var ahead));
                Assert.IsTrue(flow.TryPose(2,1,out var behind));
                Assert.GreaterOrEqual(ahead.Position.X-car.Position.X,TrafficSimulation.Spacing);
                Assert.GreaterOrEqual(car.Position.X-behind.Position.X,TrafficSimulation.Spacing);
                V movement=car.Position-before.Position;
                Assert.That(movement.Y,Is.InRange(0f,.1f));
                Assert.Less(movement.Length(),.5f);
                Assert.Greater(V.Dot(V.Normalize(movement),car.Forward),.999f);
                steering|=car.Forward.Y>.15f;
                if(before.Position.X<130-Limit && car.Position.X>=130-Limit)
                {
                    Assert.That(car.Position.Y,Is.InRange(-6.25f,-2.21f));
                    crossed=true;
                }
                before=car;
            }
            Assert.IsTrue(steering && crossed);
            Assert.AreEqual(-2.2f,before.Position.Y,.001);
            Assert.AreEqual(0,before.Forward.Y,.001);
            Run(flow,2400);
            Assert.AreEqual(3,flow.Completed);
        }

        [Test]
        public void SideBySideCarsWaitForTheirOwnMergeAndDoNotCutIn()
        {
            var flow=Manual(Narrowing());
            Assert.IsTrue(flow.Dispatch(0,3));
            Assert.IsTrue(flow.Dispatch(0,3));
            bool merged=false;
            for(int tick=0;tick<2200;tick++)
            {
                flow.Step();
                if(!flow.TryPose(0,1,out var a) || !flow.TryPose(1,1,out var b)) break;
                if(b.Position.X<265-Limit) Assert.AreEqual(-6.2604f,b.Position.Y,.001);
                if(b.Position.X>340-Limit)
                {
                    Assert.AreEqual(-2.8f,b.Position.Y,.001);
                    Assert.GreaterOrEqual(a.Position.X-b.Position.X,TrafficSimulation.Spacing-.001f);
                    merged=true;
                }
                Assert.Greater(V.Distance(a.Position,b.Position),4);
            }
            Assert.IsTrue(merged);
            Run(flow,1000);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void EditingDuringALaneChangeReleasesBothReservations()
        {
            var net=Narrowing();
            var flow=Manual(net);
            Assert.IsTrue(flow.Dispatch(0,3));
            Run(flow,100);
            Assert.IsTrue(flow.Dispatch(0,3));
            Run(flow,320);
            Assert.IsTrue(flow.TryPose(1,1,out var changing));
            Assert.Greater(changing.Forward.Y,.05f);
            Assert.IsTrue(net.Undo());
            flow.Synchronize();
            Assert.AreEqual(0,flow.Count);
            Assert.IsTrue(flow.Dispatch(0,2));
            Assert.IsTrue(flow.Dispatch(0,2));
            Run(flow,1200);
            Assert.AreEqual(2,flow.Completed);
        }

        [TestCase(437.8f)]
        [TestCase(433.7396f)]
        public void NorthAvenueQueueClosesAcrossTheThirtyMetreSeam(float x)
        {
            var net=Flat();
            TrafficExample.Build(net);
            var sim=Manual(net);
            int north=NodeAt(net,new V(440,Limit)),east=NodeAt(net,new V(Limit,-130));
            int west=NodeAt(net,new V(270,Limit));
            int compactTicks=0;
            for(int tick=0;tick<15000;tick++)
            {
                // Load both turn lanes until their queues extend across Z = 30.
                if(tick%65==0 && sim.Count<=TrafficSimulation.Capacity-2)
                {
                    sim.Dispatch(north,east);
                    sim.Dispatch(north,west);
                }
                sim.Step();
                float before=float.MaxValue,after=float.MinValue;
                bool upstreamStopped=false,downstreamStopped=false;
                for(int id=0;id<TrafficSimulation.Capacity;id++)
                {
                    if(!sim.TryPose(id,1,out var car) || car.Forward.Y>-.999f ||
                       System.Math.Abs(car.Position.X-x)>.01f) continue;
                    float z=car.Position.Y;
                    if(z>=30 && z<before) { before=z; upstreamStopped=car.Speed<.05f; }
                    if(z<30 && z>after) { after=z; downstreamStopped=car.Speed<.05f; }
                }
                if(before==float.MaxValue || after==float.MinValue) continue;
                Assert.GreaterOrEqual(before-after,TrafficSimulation.Spacing-.002f);
                if(upstreamStopped && downstreamStopped)
                {
                    Assert.AreEqual(TrafficSimulation.Spacing,before-after,.01f);
                    compactTicks++;
                }
            }
            Assert.Greater(compactTicks,30);
        }

        static RoadNetwork SignalCross(int arm)
        {
            var net=Flat();
            var center=new V(arm-Limit,arm-Limit);
            Add(net,center-arm*V.UnitX,center+arm*V.UnitX,RoadKind.Boulevard);
            Add(net,center-arm*V.UnitY,center+arm*V.UnitY,RoadKind.Boulevard);
            return net;
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void RoundaboutUsesTheCounterclockwiseLaneAndClearsTheIsland(int exit)
        {
            var net=SignalCross(100);
            var centre=new V(100-Limit);
            var node=net.JunctionNear(centre,1);
            Assert.IsTrue(net.ToggleRoundabout(node));
            var flow=Manual(net);
            Assert.AreEqual(0,flow.SignalCount);
            Assert.IsTrue(flow.Dispatch(0,exit));
            Assert.AreEqual(2,node.CircleLanes);
            float expected=exit==3 ? node.CircleRadius : node.InnerRadius;
            int arc=0;
            for(int i=0;i<1800 && flow.Count>0;i++)
            {
                flow.Step();
                if(!flow.TryPose(0,1,out var car)) continue;
                V d=car.Position-centre;
                Assert.GreaterOrEqual(d.Length(),expected-.01f);
                if(d.Length()>expected+.015f) continue;
                Assert.Greater(d.X*car.Forward.Y-d.Y*car.Forward.X,0);
                arc++;
            }
            Assert.Greater(arc,0);
            Assert.AreEqual(1,flow.Completed);
        }

        [Test]
        public void ThroughVehiclesShareTheCircleOnSeparateRings()
        {
            var net=SignalCross(100);
            var centre=new V(100-Limit);
            var node=net.JunctionNear(centre,1);
            Assert.IsTrue(net.ToggleRoundabout(node));
            var flow=Manual(net);
            Assert.IsTrue(flow.Dispatch(0,2));
            Assert.IsTrue(flow.Dispatch(0,2));
            int together=0;
            for(int tick=0;tick<1800 && flow.Count>0;tick++)
            {
                flow.Step();
                if(!flow.TryPose(0,1,out var a) || !flow.TryPose(1,1,out var b)) continue;
                if(System.Math.Abs(V.Distance(a.Position,centre)-node.InnerRadius)>.02f ||
                   System.Math.Abs(V.Distance(b.Position,centre)-node.CircleRadius)>.02f) continue;
                Assert.GreaterOrEqual(V.Distance(a.Position,b.Position),3.5f);
                together++;
            }
            Assert.Greater(together,30);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void IslandAndSignalsFollowEditsWithoutChangingFunds()
        {
            var net=SignalCross(100);
            var flow=Manual(net);
            var centre=new V(100-Limit);
            var node=net.JunctionNear(centre,1);
            var funds=net.Funds;
            Assert.IsTrue(net.ToggleRoundabout(node));
            flow.Synchronize();
            Assert.AreEqual(0,flow.SignalCount);
            var mesh=new RoadGeometry(new RegionMap());
            mesh.Render(net,false);
            Assert.IsTrue(mesh.Canopies.Exists(t=>t.Point==centre));
            Assert.IsFalse(mesh.Indices.Exists(i=>i<0 || i>=mesh.Vertices.Count));
            Assert.IsTrue(net.Undo());
            flow.Synchronize();
            Assert.AreEqual(4,flow.SignalCount);
            Assert.AreEqual(0,net.RoundaboutCount);
            Assert.IsTrue(net.Redo());
            Assert.AreEqual(1,net.RoundaboutCount);
            Assert.IsTrue(net.Remove(net.Paths[1]));
            Assert.AreEqual(0,net.RoundaboutCount);
            Assert.IsTrue(net.Undo());
            Assert.AreEqual(1,net.RoundaboutCount);
            Assert.IsTrue(net.ToggleRoundabout(net.JunctionNear(centre,1)));
            flow.Synchronize();
            Assert.AreEqual(4,flow.SignalCount);
            Assert.AreEqual(funds,net.Funds);
        }

        [Test]
        public void RoundaboutRejectsNarrowArmsWithoutTouchingHistory()
        {
            var net=Flat();
            Add(net,-100*V.UnitX,100*V.UnitX,RoadKind.Boulevard);
            Add(net,V.Zero,100*V.UnitY,RoadKind.Alley);
            int revision=net.Revision;
            Assert.IsFalse(net.ToggleRoundabout(net.JunctionNear(V.Zero,1)));
            Assert.IsFalse(net.ToggleRoundabout(net.JunctionNear(V.One*80,1)));
            Assert.AreEqual(revision,net.Revision);
            Assert.AreEqual(3,Manual(net).SignalCount);
        }

        [Test]
        public void ThreeWideApproachesCanShareAnIsland()
        {
            var net=Flat();
            Add(net,-100*V.UnitX,100*V.UnitX,RoadKind.Boulevard);
            Add(net,V.Zero,100*V.UnitY,RoadKind.Boulevard);
            Assert.IsTrue(net.ToggleRoundabout(net.JunctionNear(V.Zero,1)));
            var node=net.JunctionNear(V.Zero,1);
            Assert.AreEqual(1,node.CircleLanes);
            Assert.AreEqual(node.CircleRadius,node.InnerRadius);
            Assert.AreEqual(0,Manual(net).SignalCount);
        }

        [TestCase(5)]
        [TestCase(6)]
        [TestCase(8)]
        [TestCase(10)]
        public void RoundaboutSurvivesAddingMoreArmsAndRemovalPreservesRoads(int count)
        {
            var net=Flat();
            for(int i=0;i<count;i++)
            {
                float a=2*System.MathF.PI*i/count;
                var d=new V(System.MathF.Cos(a),System.MathF.Sin(a));
                Add(net,V.Zero,180*d,RoadKind.Avenue);
                if(i==3) Assert.IsTrue(net.ToggleRoundabout(net.JunctionNear(V.Zero,1)));
            }
            var flow=Manual(net);
            var centre=net.RoundaboutAt(V.Zero);
            Assert.IsNotNull(centre);
            Assert.AreEqual(count,centre.Degree);
            Assert.AreEqual(count,net.Paths.Count);
            Assert.Greater(centre.CircleSetback,centre.CircleRadius);
            Assert.AreEqual(2,centre.CircleLanes);
            Assert.AreEqual(0,flow.SignalCount);
            Assert.AreSame(centre,net.RoundaboutAt(centre.CircleRadius*V.UnitX));
            Assert.IsNull(net.RoundaboutAt((centre.CircleRadius+4)*V.UnitX));
            var funds=net.Funds;
            Assert.IsTrue(net.ToggleRoundabout(centre));
            flow.Synchronize();
            Assert.IsNull(net.RoundaboutAt(V.Zero));
            Assert.AreEqual(count,flow.SignalCount);
            Assert.AreEqual(count,net.Edges.Count);
            Assert.AreEqual(funds,net.Funds);
            Assert.IsTrue(net.Undo());
            Assert.AreEqual(1,net.RoundaboutCount);
            Assert.IsTrue(net.Redo());
            Assert.AreEqual(0,net.RoundaboutCount);
            Assert.IsTrue(net.ToggleRoundabout(net.JunctionNear(V.Zero,1)));
        }

        [Test]
        public void FoliageBlendsThroughMonthBoundariesAndLeapDay()
        {
            var epoch=FoliageCalendar.Epoch;
            for(int i=0;i<48;i++)
            {
                double seconds=(epoch.AddMonths(i)-epoch).TotalDays*1440-Daylight.StartMinute;
                var weights=FoliageCalendar.Weights(seconds);
                Assert.AreEqual(1,weights.X+weights.Y+weights.Z+weights.W,1e-6);
                Assert.Less((weights-FoliageCalendar.Weights(seconds-.1)).Length(),.00001f);
                if(i%3==0) Assert.AreEqual(FoliageCalendar.Weights(0,(i/3+1)%4),weights);
            }
        }

        [Test]
        public void OnlyTheConvertedJunctionLosesItsSignalsAndMasts()
        {
            var net=Flat();
            TrafficExample.Build(net);
            var flow=Manual(net);
            var east=net.JunctionNear(new V(440,-130),1);
            var west=net.JunctionNear(new V(270,-130),1);
            var mesh=new RoadGeometry(new RegionMap());
            Assert.AreEqual(14,flow.SignalCount);
            Assert.IsTrue(net.ToggleRoundabout(east));
            flow.Synchronize();
            Assert.IsFalse(east.HasSignals);
            Assert.IsTrue(west.HasSignals);
            Assert.AreEqual(10,flow.SignalCount);
            mesh.RenderSignals(flow);
            Assert.IsFalse(mesh.Vertices.Exists(v=>V.Distance(v.Point,east.Point)<40));
            Assert.IsTrue(mesh.Vertices.Exists(v=>V.Distance(v.Point,west.Point)<40 && v.Emissive));
            Assert.IsTrue(flow.Dispatch(NodeAt(net,new V(270,Limit)),NodeAt(net,new V(Limit,-130))));
            for(int i=0;i<150;i++)
            {
                Run(flow,30);
                mesh.RenderSignals(flow);
                if(mesh.Vertices.Exists(v=>V.Distance(v.Point,west.Point)<40 && v.Rgb==0xffc122)) break;
            }
            Assert.IsTrue(mesh.Vertices.Exists(v=>V.Distance(v.Point,west.Point)<40 && v.Rgb==0xffc122));
            Assert.IsFalse(mesh.Vertices.Exists(v=>V.Distance(v.Point,east.Point)<40));
            Assert.IsTrue(net.Undo());
            flow.Synchronize();
            Assert.AreEqual(14,flow.SignalCount);
            mesh.RenderSignals(flow);
            Assert.IsTrue(mesh.Vertices.Exists(v=>V.Distance(v.Point,east.Point)<40 && v.Emissive));
        }

        static void CheckLights(TrafficSimulation flow,SignalAspect eastWest,SignalAspect northSouth)
        {
            Assert.AreEqual(4,flow.SignalCount);
            for(int i=0;i<4;i++)
                Assert.AreEqual(flow.SignalApproach(i)<4 ? eastWest : northSouth,flow.SignalAt(i));
        }

        [Test]
        public void OnlyWaitingArmGetsTheFirstGreenAfterStartup()
        {
            var flow=Manual(SignalCross(90));
            Assert.IsTrue(flow.Dispatch(3,4));
            Run(flow,3*30-1);
            CheckLights(flow,SignalAspect.Red,SignalAspect.Red);
            flow.Step();
            CheckLights(flow,SignalAspect.Red,SignalAspect.Green);
            Run(flow,30*30);
            Assert.AreEqual(1,flow.Completed);
        }

        [Test]
        public void EmptyIntersectionRestsUntilSideDemandThenGapsOutEarly()
        {
            var flow=Manual(SignalCross(100));
            CheckLights(flow,SignalAspect.Red,SignalAspect.Red);
            Run(flow,3*30-1);
            CheckLights(flow,SignalAspect.Red,SignalAspect.Red);
            flow.Step();
            CheckLights(flow,SignalAspect.Green,SignalAspect.Red);
            int version=flow.SignalRevision;
            Run(flow,60*30);
            Assert.AreEqual(version,flow.SignalRevision);
            CheckLights(flow,SignalAspect.Green,SignalAspect.Red);
            Assert.IsTrue(flow.Dispatch(3,4));
            for(int i=0;i<4*30 && flow.SignalRevision==version;i++) flow.Step();
            CheckLights(flow,SignalAspect.Yellow,SignalAspect.Red);
            Run(flow,3*30-1);
            CheckLights(flow,SignalAspect.Yellow,SignalAspect.Red);
            flow.Step();
            CheckLights(flow,SignalAspect.Red,SignalAspect.Red);
            // A 32 m boulevard has a 20 m trim at each mouth and a
            // 5.75 m setback. Ceil((45.75 + 6) / (50 / 3.6) * 30) = 112.
            Run(flow,112-1);
            CheckLights(flow,SignalAspect.Red,SignalAspect.Red);
            flow.Step();
            CheckLights(flow,SignalAspect.Red,SignalAspect.Green);
            Run(flow,20*30);
            Assert.AreEqual(1,flow.Completed);
        }

        [Test]
        public void LeftCallUsesProtectedArrowWithNoOpposingThroughGreen()
        {
            var flow=Manual(SignalCross(100));
            Assert.IsTrue(flow.Dispatch(0,4));
            Run(flow,3*30-1);
            CheckLights(flow,SignalAspect.Red,SignalAspect.Red);
            flow.Step();
            CheckLights(flow,SignalAspect.Left,SignalAspect.Red);
            var mesh=new RoadGeometry(new RegionMap());
            mesh.RenderSignals(flow);
            Assert.IsTrue(mesh.Vertices.Exists(v=>v.Emissive && v.Rgb==0x21ffa1 && v.Y>5.7f));
            Assert.IsFalse(mesh.Vertices.Exists(v=>v.Emissive && v.Rgb==0x59ffbc));
            Run(flow,25*30);
            Assert.AreEqual(1,flow.Completed);
            CheckLights(flow,SignalAspect.Green,SignalAspect.Red);
        }

        [Test]
        public void LateArrivalWaitsAtYellowUntilNextGreen()
        {
            var flow=Manual(SignalCross(100));
            Run(flow,3*30);
            Assert.IsTrue(flow.Dispatch(3,4));
            Run(flow,6*30);
            CheckLights(flow,SignalAspect.Yellow,SignalAspect.Red);
            Assert.IsTrue(flow.Dispatch(0,2));
            Run(flow,10*30);
            Assert.AreEqual(1,flow.Queued);
            Assert.IsTrue(flow.TryPose(1,1,out var stopped));
            Assert.AreEqual(67.9f-Limit,stopped.Position.X,.01f);
            Run(flow,4*30);
            Assert.IsTrue(flow.TryPose(1,1,out var waiting));
            Assert.AreEqual(stopped.Position,waiting.Position);
            Run(flow,25*30);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void CommittedTrafficExtendsAllRedUntilExit()
        {
            var flow=Manual(SignalCross(100));
            Run(flow,14*30);
            Assert.IsTrue(flow.Dispatch(0,2));
            Assert.IsTrue(flow.Dispatch(3,4));
            Run(flow,13*30);
            CheckLights(flow,SignalAspect.Red,SignalAspect.Red);
            Assert.IsTrue(flow.TryPose(0,1,out var crossing));
            Assert.Less(System.Math.Abs(crossing.Position.X+Limit-100),25);
            Assert.AreEqual(1,flow.Queued);
            Run(flow,4*30);
            CheckLights(flow,SignalAspect.Red,SignalAspect.Green);
            Run(flow,20*30);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void OpposingPairsCanUseAllFourThroughLanesTogether()
        {
            var flow=Manual(SignalCross(Limit));
            for(int lane=0;lane<2;lane++)
            {
                Assert.IsTrue(flow.Dispatch(0,2));
                Assert.IsTrue(flow.Dispatch(2,0));
            }
            int concurrent=0;
            for(int tick=0;tick<210*30 && flow.Count>0;tick++)
            {
                flow.Step();
                int inside=0;
                for(int id=0;id<4;id++)
                    if(flow.TryPose(id,1,out var car) && System.Math.Abs(car.Position.X)<10) inside++;
                if(inside==4) concurrent++;
            }
            Assert.Greater(concurrent,30);
            Assert.AreEqual(4,flow.Completed);
        }

        [Test]
        public void LeftTurnAndOpposingThroughMovementCannotCrossTogether()
        {
            var flow=Manual(SignalCross(Limit));
            Assert.IsTrue(flow.Dispatch(0,4));
            Assert.IsTrue(flow.Dispatch(2,0));
            int visited=0;
            for(int tick=0;tick<230*30 && flow.Count>0;tick++)
            {
                flow.Step();
                int inside=0;
                for(int id=0;id<2;id++)
                {
                    if(!flow.TryPose(id,1,out var car) || car.Position.Length()>=24) continue;
                    inside++;
                    visited|=1<<id;
                }
                if(inside>1) Assert.Fail("Overlapping crossing permissions");
            }
            Assert.AreEqual(3,visited);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void LampsFollowThePhaseAndDisappearOnUndo()
        {
            var net=SignalCross(100);
            var flow=Manual(net);
            Run(flow,3*30);
            var mesh=new RoadGeometry(new RegionMap());
            mesh.RenderSignals(flow);
            int count=mesh.Vertices.Count;
            Assert.Greater(count,0);
            Assert.IsTrue(mesh.Vertices.Exists(v=>v.Finish==0 && v.Rgb==0x21ffa1));
            Assert.IsTrue(mesh.Vertices.Exists(v=>v.Finish==0 && v.Rgb==0xff3529));
            Assert.IsFalse(mesh.Indices.Exists(i=>i<0 || i>=count));
            Assert.IsTrue(flow.Dispatch(3,4));
            Run(flow,6*30);
            mesh.RenderSignals(flow);
            Assert.AreEqual(count,mesh.Vertices.Count);
            Assert.IsTrue(mesh.Vertices.Exists(v=>v.Finish==0 && v.Rgb==0xffc122));
            Assert.IsFalse(mesh.Vertices.Exists(v=>v.Rgb==0x21ffa1));
            int version=flow.SignalRevision;
            Assert.IsTrue(net.Undo());
            flow.Synchronize();
            Assert.Greater(flow.SignalRevision,version);
            Assert.AreEqual(0,flow.SignalCount);
            mesh.RenderSignals(flow);
            Assert.IsEmpty(mesh.Vertices);
            Assert.IsEmpty(mesh.Indices);
            Assert.IsTrue(net.Redo());
            flow.Synchronize();
            CheckLights(flow,SignalAspect.Red,SignalAspect.Red);
            Run(flow,3*30);
            CheckLights(flow,SignalAspect.Green,SignalAspect.Red);
        }

        [Test]
        public void ReversedTStemWaitsForBothThroughApproaches()
        {
            var net=Flat();
            var centre=new V(0,120-Limit);
            Add(net,centre+120*V.UnitX,centre-120*V.UnitX);
            Add(net,centre,new V(0,-Limit));
            var flow=Manual(net);
            Run(flow,3*30);
            Assert.IsTrue(flow.Dispatch(3,0));
            Assert.AreEqual(3,flow.SignalCount);
            for(int phase=0;phase<2;phase++)
            {
                for(int i=0;i<flow.SignalCount;i++)
                {
                    int arc=flow.SignalApproach(i);
                    RoadEdge edge=net.Edges[arc/2];
                    V from=(arc%2==0 ? edge.From : edge.To).Point;
                    Assert.AreEqual(phase==0 ? from.Y==centre.Y : from.Y!=centre.Y,flow.SignalAt(i)==SignalAspect.Green);
                }
                // Six seconds green, three yellow, then the 40 km/h
                // street clears 24 + 5.75 + 6 m in 97 clock ticks.
                Run(flow,9*30+97);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AlleyDriverStopsAndGivesTheStreetPriority(bool through)
        {
            var net=Flat();
            var centre=new V(200-Limit,100-Limit);
            Add(net,centre-200*V.UnitX,centre+160*V.UnitX);
            Add(net,centre-100*V.UnitY,centre,RoadKind.Alley);
            var flow=Manual(net);
            Assert.AreEqual(0,flow.SignalCount);
            Assert.IsTrue(flow.Dispatch(NodeAt(net,centre-100*V.UnitY),NodeAt(net,centre-200*V.UnitX)));
            if(through) Assert.IsTrue(flow.Dispatch(NodeAt(net,centre-200*V.UnitX),NodeAt(net,centre+160*V.UnitX)));
            int stopped=0;
            bool entered=false;
            for(int i=0;i<90*30;i++)
            {
                flow.Step();
                if(!flow.TryPose(0,1,out var car)) break;
                if(car.Speed<.01f && System.Math.Abs(car.Position.Y-centre.Y+19.6f)<.01f) stopped++;
                if(entered || car.Position.Y-centre.Y<=-19.5f) continue;
                Assert.GreaterOrEqual(stopped,30);
                if(through && flow.TryPose(1,1,out var main))
                    Assert.Greater(main.Position.X,centre.X+12);
                entered=true;
            }
            Assert.IsTrue(entered);
            Assert.AreEqual(through ? 2 : 1,flow.Completed);
        }

        [Test]
        public void FollowingCarsShareAThroughPathWithClearance()
        {
            var net=Flat();
            V center=new V(100-Limit,0);
            Add(net,center-100*V.UnitX,center+100*V.UnitX);
            Add(net,center-100*V.UnitY,center+100*V.UnitY,RoadKind.Boulevard);
            var flow=Manual(net);
            Assert.IsTrue(flow.Dispatch(0,2));
            Run(flow,2*30);
            Assert.IsTrue(flow.Dispatch(0,2));
            bool together=false;
            for(int i=0;i<30*30;i++)
            {
                flow.Step();
                if(!flow.TryPose(0,1,out var lead) || !flow.TryPose(1,1,out var next)) continue;
                float a=lead.Position.X-center.X,b=next.Position.X-center.X;
                if(a<20 && b> -20) together=true;
                Assert.GreaterOrEqual(a-b,TrafficSimulation.Spacing-.01f);
            }
            Assert.IsTrue(together);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void CrossingHoldsOneApproachThenReleasesBoth()
        {
            var net=Flat();
            V center=new V(80-Limit,80-Limit);
            Add(net,center-new V(80,0),center+new V(80,0));
            Add(net,center-new V(0,80),center+new V(0,80));
            var flow=Manual(net);
            Assert.IsTrue(flow.Dispatch(0,2)); Assert.IsTrue(flow.Dispatch(3,4));
            bool waited=false;
            for(int i=0;i<1200;i++)
            {
                flow.Step();
                if(flow.Queued>0)
                {
                    waited=true;
                    for(int id=0;id<2;id++)
                        if(flow.TryPose(id,1,out var car) && car.Speed<.5f)
                            Assert.Greater(System.Math.Max(System.Math.Abs(car.Position.X-center.X),System.Math.Abs(car.Position.Y-center.Y))-2.1f,
                                8+4+3,"Front bumper blocks crossing");
                }
                if(flow.TryPose(0,1,out var a) && flow.TryPose(1,1,out var b))
                    Assert.IsFalse(V.Distance(a.Position,center)<10 && V.Distance(b.Position,center)<10);
            }
            Assert.IsTrue(waited);
            Assert.AreEqual(2,flow.Completed);
        }

        [Test]
        public void ClosedLoopStaysEmptyAndCanBeReachedFromAnExternalRoad()
        {
            var net=Flat();
            V a=V.Zero,b=new V(100,0),c=new V(100,100),d=new V(0,100);
            Add(net,a,b); Add(net,c,b); Add(net,c,d); Add(net,d,a);
            var flow=new TrafficSimulation(net);
            Assert.IsFalse(flow.Dispatch(0,2));
            Run(flow,1500);
            Assert.IsFalse(flow.HasRoutes);
            Assert.AreEqual(0,flow.Completed+flow.Count);
            Add(net,new V(-Limit,0),a);
            flow.SetDemand(TrafficDemand.Off);
            Assert.IsTrue(flow.Dispatch(4,2));
            for(int i=0;i<4500;i++)
            {
                flow.Step();
                if(!flow.TryPose(0,0,out var p)) continue;
                flow.TryPose(0,1,out var q);
                Assert.Less(V.Distance(p.Position,q.Position),.55f);
                Assert.AreEqual(1,q.Forward.Length(),.001);
            }
            Assert.AreEqual(1,flow.Completed);
        }

        [Test]
        public void ReverseCurveFollowsSampledPath()
        {
            var net=Flat();
            V origin=new V(0,Limit-120);
            Add(net,origin,origin+new V(100,100),RoadKind.Street,origin+new V(100,0));
            Add(net,new V(100,Limit-20),new V(100,Limit));
            var flow=Manual(net);
            Assert.IsTrue(flow.Dispatch(2,0));
            for(int i=0;i<900;i++)
            {
                flow.Step();
                if(!flow.TryPose(0,1,out var pose)) continue;
                net.Nearest(pose.Position,8,out var hit,out _,false);
                Assert.AreEqual(2.8f,V.Distance(hit,pose.Position),.03);
            }
            Assert.AreEqual(1,flow.Completed);
        }

        [Test]
        public void RevisionsInvalidateTripsButDoNotTouchRoadHistory()
        {
            var net=Flat();
            Add(net,new V(-Limit,0),new V(-Limit+100,0));
            var flow=Manual(net);
            int balance=net.Funds;
            Assert.IsTrue(flow.Dispatch(0,1));
            Assert.AreEqual(RoadError.SameKind,net.Upgrade(net.Edges[0],RoadKind.Street));
            flow.Synchronize();
            Assert.AreEqual(1,flow.Count);
            Assert.AreEqual(RoadError.None,net.Upgrade(net.Edges[0],RoadKind.Avenue));
            flow.Synchronize();
            Assert.AreEqual(0,flow.Count);
            Assert.AreEqual(balance-600,net.Funds);
            Assert.IsTrue(flow.Dispatch(0,1));
            Assert.IsTrue(net.Remove(net.Edges[0]));
            flow.Synchronize();
            Assert.IsFalse(flow.HasRoutes); Assert.AreEqual(0,flow.Count);
            Assert.IsTrue(net.Undo()); Assert.IsTrue(net.Undo());
            Assert.IsTrue(flow.Dispatch(0,1));
            Assert.AreEqual(balance,net.Funds);
            Assert.IsTrue(net.Redo()); Assert.IsTrue(net.Redo());
            flow.Step();
            Assert.IsFalse(flow.HasRoutes); Assert.AreEqual(0,flow.Count);
            Assert.AreEqual(balance-600,net.Funds);
        }

        [TestCase(4)]
        [TestCase(SimulationClock.MaxSpeed)]
        public void PauseAndFastForwardPreserveDeterministicState(int speed)
        {
            var net=Flat();
            TrafficExample.Build(net);
            var a=new TrafficSimulation(net);
            var b=new TrafficSimulation(net);
            var clock=new SimulationClock();
            clock.Stepped+=_=>a.Step();
            clock.TogglePause();
            clock.Advance(5000000);
            Assert.AreEqual(0,a.Count);
            clock.SetSpeed(speed);
            for(int i=0;i<300;i++) clock.Advance(50000);
            Assert.AreEqual(0,clock.Backlog);
            Run(b,15*SimulationClock.Hz*speed);
            Assert.AreEqual(a.Count,b.Count); Assert.AreEqual(a.Completed,b.Completed);
            for(int i=0;i<TrafficSimulation.Capacity;i++)
            {
                Assert.AreEqual(a.TryPose(i,.5f,out var p),b.TryPose(i,.5f,out var q));
                Assert.AreEqual(p.Position,q.Position);
            }
        }

        [Test]
        public void ThroughTrafficUsesAllThreeBoundaryRoadsAndNeverTheInlandEnds()
        {
            var map=new RegionMap();
            var net=new RoadNetwork(map.NaturalHeight);
            TrafficExample.Build(net);
            var sim=new TrafficSimulation(net);
            int east=0,northStreet=0,northAvenue=0,eastOuter=0,northOuter=0;
            for(int i=0;i<30*60;i++)
            {
                int before=sim.Count;
                sim.Step();
                if(sim.Count==before) continue;
                // In the first minute no vehicle can finish a trip, so new slots are sequential.
                Assert.IsTrue(sim.TryPose(before,0,out var car));
                if(car.Forward.X<-.99f)
                {
                    Assert.AreEqual(Limit-2.3f,car.Position.X,.001);
                    if(car.Position.Y>-123)
                    {
                        Assert.AreEqual(-121.0928f,car.Position.Y,.001);
                        eastOuter++;
                    }
                    else Assert.AreEqual(-125.5f,car.Position.Y,.001);
                    east++;
                }
                else
                {
                    Assert.Less(car.Forward.Y,-.99f);
                    Assert.AreEqual(Limit-2.3f,car.Position.Y,.001);
                    if(car.Position.X<350)
                    {
                        Assert.AreEqual(267.2f,car.Position.X,.001);
                        northStreet++;
                    }
                    else
                    {
                        if(car.Position.X<436)
                        {
                            Assert.AreEqual(433.7396f,car.Position.X,.001);
                            northOuter++;
                        }
                        else Assert.AreEqual(437.8f,car.Position.X,.001);
                        northAvenue++;
                    }
                }
            }
            Assert.Greater(east,0); Assert.Greater(northStreet,0); Assert.Greater(northAvenue,0);
            Assert.AreEqual(0,sim.Completed);
            Assert.That(eastOuter,Is.InRange(1,east-1));
            Assert.That(northOuter,Is.InRange(1,northAvenue-1));
            Assert.AreEqual(east+northStreet+northAvenue,sim.Count);
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void VehicleFadesAreTimeBasedAndCrossBothBoundaries(int fps)
        {
            var fade=new DetailTransition();
            float dt=1f/fps;
            Assert.AreEqual(0,fade.Vehicle(60*60,dt));
            int frames=fps*3/10;
            float before=0;
            for(int i=1;i<=frames*2;i++)
            {
                float level=fade.Vehicle(230*230,dt);
                Assert.GreaterOrEqual(level,before);
                Assert.LessOrEqual(level-before,1.51f/frames);
                if(i==frames) Assert.AreEqual(1,level,.0001f);
                before=level;
            }
            Assert.AreEqual(2,before,.0001f);
            Assert.AreEqual(2,fade.Vehicle(150*150,dt),.0001f);
            for(int i=1;i<=frames*2;i++) before=fade.Vehicle(42*42,dt);
            Assert.AreEqual(0,before,.0001f);
            Assert.AreEqual(0,fade.Vehicle(100*100,dt),.0001f);
        }

        [Test]
        public void TreeFadeReversesWithoutJumpingOrChattering()
        {
            var fade=new DetailTransition();
            Assert.AreEqual(0,fade.Tree(100*100,.05f));
            float step=fade.Tree(210*210,.05f);
            Assert.That(step,Is.InRange(.07f,.08f));
            float next=fade.Tree(184*184,.05f);
            Assert.Greater(next,step);
            Assert.AreEqual(next,fade.Tree(140*140,0));
            Assert.AreEqual(step,fade.Tree(140*140,.05f),.0001f);
            Assert.AreEqual(0,fade.Tree(187*187,.05f),.0001f);
            Assert.AreEqual(1,fade.Tree(210*210,-1));
            Assert.AreEqual(0,fade.Tree(184*184,-1));
            Assert.AreEqual(2,fade.Vehicle(240*240,-1));
            Assert.AreEqual(0,fade.Vehicle(92*92,-1));
        }

        [Test]
        public void BlendedCarsHaveOneShadowAndComplementaryDetailMasks()
        {
            var mesh=new RoadGeometry(new RegionMap());
            var car=new VehiclePose(V.Zero,V.UnitY,0,0);
            foreach(float level in new[]{0f,.25f,1,1.75f,2})
            for(int id=0;id<VehicleModels.Count;id++)
            {
                mesh.Clear();
                VehicleModels.AppendBlended(mesh,id,level,car,0,0);
                int shadow=0,positive=0,negative=0;
                foreach(var v in mesh.Vertices)
                {
                    if(v.Alpha<255) { shadow++; Assert.AreEqual(0,v.SurfaceData.X); }
                    else if(v.SurfaceData.X>0) positive++;
                    else negative++;
                }
                Assert.AreEqual(4,shadow);
                Assert.AreEqual(level>1 && level<2,positive>0);
                Assert.AreEqual(level>0,negative>0);
                for(int k=6;k<mesh.Indices.Count;k++)
                {
                    int index=mesh.Indices[k];
                    if(index<4 || index>=mesh.Vertices.Count) Assert.Fail("Vehicle mesh crossed the shadow boundary");
                    float fade=mesh.Vertices[index].SurfaceData.X;
                    if(System.Math.Abs(fade)!=(level>1 ? level-1 : level)) Assert.Fail("Unmatched cutoff");
                }
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FleetGeometryFitsTheTrafficEnvelopeAndUsesValidIndices(bool detailed)
        {
            var mesh=new RoadGeometry(new RegionMap());
            var car=new VehiclePose(V.Zero,V.UnitY,0,8);
            for(int i=0;i<VehicleModels.Count;i++)
            {
                int start=mesh.Vertices.Count,offset=mesh.Indices.Count;
                VehicleModels.Append(mesh,i,detailed,car,0,0);
                int triangles=(mesh.Indices.Count-offset)/3;
                Assert.That(triangles,Is.InRange(detailed?200:1,detailed?800:100));
                for(int k=offset;k<mesh.Indices.Count;k++)
                {
                    int index=mesh.Indices[k];
                    var v=mesh.Vertices[index];
                    if(index<start || !(System.Math.Abs(v.Point.Y)<=2.13f &&
                        System.Math.Abs(v.Point.X)<=1.09f && v.Y>=.30f && v.Y<2.3f) ||
                        (uint)v.Rgb>0xffffff)
                        Assert.Fail($"Invalid vertex on vehicle {i} at {k}");
                }
            }
        }

        [Test]
        public void VehicleSlopeHeadingAndBrakeLampsFollowThePose()
        {
            var moving=new RoadGeometry(new RegionMap());
            var stopped=new RoadGeometry(new RegionMap());
            V center=new V(92,-11);
            var car=new VehiclePose(center,-V.UnitX,3,5);
            var idle=new VehiclePose(center,-V.UnitX,3,0);
            var flat=new RoadGeometry(new RegionMap());
            VehicleModels.Append(flat,0,true,new VehiclePose(V.Zero,V.UnitY,0,5),0,0);
            VehicleModels.Append(moving,0,true,car,10,.125f);
            VehicleModels.Append(stopped,0,true,idle,10,.125f);
            int brakes=0;
            for(int i=0;i<moving.Vertices.Count;i++)
            {
                var a=moving.Vertices[i]; var b=stopped.Vertices[i]; var local=flat.Vertices[i];
                Assert.AreEqual(a.Point,b.Point);
                Assert.AreEqual(center.X-local.Point.Y,a.Point.X,.0001f);
                Assert.AreEqual(center.Y+local.Point.X,a.Point.Y,.0001f);
                Assert.AreEqual(13+local.Y+.125f*local.Point.Y,a.Y,.0001f);
                if(a.Rgb==b.Rgb) continue;
                Assert.Less(local.Point.Y,0);
                Assert.AreEqual(0xff4537,b.Rgb);
                brakes++;
            }
            Assert.Greater(brakes,0);
        }

        [Test]
        public void PlayerReviewBuildsOnRealTerrainAndDrainsHeavyDemand()
        {
            var map=new RegionMap();
            var net=new RoadNetwork(map.NaturalHeight);
            TrafficExample.Build(net,()=>map.Grade(net));
            Assert.AreEqual(13,net.Edges.Count);
            var sim=new TrafficSimulation(net);
            Assert.AreEqual(3,sim.EntranceCount);
            Run(sim,210*30);
            Assert.Greater(sim.Count,0); Assert.Greater(sim.Completed,0);
            sim.SetDemand(TrafficDemand.Heavy);
            Run(sim,73*30);
            Assert.Greater(sim.Queued,0);
            Run(sim,56*30);
            int east=NodeAt(net,new V(440,-130));
            bool yellow=false;
            for(int i=0;i<sim.SignalCount;i++)
            {
                int arc=sim.SignalApproach(i);
                var edge=net.Edges[arc/2];
                if((arc%2==0 ? edge.To : edge.From)==net.Nodes[east] &&
                    (arc%2==0 ? edge.From : edge.To).Point.X>440)
                    yellow=sim.SignalAt(i)==SignalAspect.Yellow;
            }
            Assert.IsTrue(yellow,"02c must show yellow on the east approach");
            Run(sim,6*30);
            foreach(float laneX in new[]{437.8f,433.7396f})
            {
                bool head=false,follower=false;
                for(int id=0;id<TrafficSimulation.Capacity;id++)
                {
                    if(!sim.TryPose(id,1,out var car) || car.Speed>.05f ||
                        System.Math.Abs(car.Position.X-laneX)>.01f) continue;
                    head|=System.Math.Abs(car.Position.Y+97.9f)<.01f;
                    follower|=System.Math.Abs(car.Position.Y+91.9f)<.01f;
                }
                Assert.IsTrue(head && follower,"02d must show two compact stopped queues");
            }
            Run(sim,35*30);
            long trips=sim.Count+sim.Completed;
            sim.SetDemand(TrafficDemand.Off);
            for(int i=0;i<1200*30 && sim.Count>0;i++) sim.Step();
            Assert.AreEqual(0,sim.Count); Assert.AreEqual(0,sim.Queued);
            Assert.AreEqual(trips,sim.Completed); Assert.AreEqual(0,sim.MeanKph);
            Assert.AreEqual(951601,net.Funds);
        }
    }
}
