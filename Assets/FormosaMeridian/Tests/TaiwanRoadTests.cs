using System;
using System.Linq;
using NUnit.Framework;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation.Tests
{
    // Measure the submitted triangles rather than repeating the layout algorithm.
    public sealed class TaiwanRoadTests
    {
        const int White=0xf5f2df, Yellow=0xf5cd80, Red=0xe7463d, Green=0x389776;
        const float Tolerance=.001f;
        RegionMap terrain;
        RoadGeometry mesh;
        RoadNetwork network;

        [SetUp] public void SetUp()
        {
            network=new RoadNetwork((x,y)=>10);
            terrain=new RegionMap();
            mesh=new RoadGeometry(terrain);
        }

        void Add(V a,V b,RoadKind kind=RoadKind.Avenue,int level=0)
        {
            var path=new RoadPath();
            path.Trace(a,null,b,kind,level);
            Assert.AreEqual(RoadError.None,network.Build(path));
        }

        void Cross(RoadKind kind,bool reversed=false,int level=0,float length=160)
        {
            var p=new V(reversed ? -length : length,0);
            Add(-p,p,kind,level);
            Add(-V.UnitY*length,V.UnitY*length,kind,level);
            mesh.Render(network,false);
        }

        V[] Ink(int color,float lift)
        {
            return mesh.Vertices.Where(v=>v.Rgb==color &&
                Math.Abs(v.Y-terrain.Surface(v.Point.X,v.Point.Y)-.28f-lift)<Tolerance)
                .Select(v=>v.Point).ToArray();
        }

        static void Same(float expected,float actual)
            => Assert.AreEqual(expected,actual,Tolerance);

        [TestCase(RoadKind.Street,Yellow,0f)]
        [TestCase(RoadKind.Avenue,White,4.44f)]
        [TestCase(RoadKind.Boulevard,White,7.04f)]
        public void LongitudinalDashesAreTenCentimetresWideWithFourMetresOnAndSixOff(
            RoadKind kind,int color,float offset)
        {
            Add(V.Zero,new V(200,0),kind);
            mesh.Render(network,false);
            var strokes=Ink(color,.12f).Where(p=>Math.Abs(p.Y-offset)<.2f).ToArray();
            Same(offset-.05f,strokes.Min(p=>p.Y));
            Same(offset+.05f,strokes.Max(p=>p.Y));
            var xs=strokes.Select(p=>p.X).Distinct().OrderBy(x=>x).ToArray();
            int count=1;
            float first=xs[0];
            for(int i=1;i<xs.Length;i++)
            {
                float gap=xs[i]-xs[i-1];
                if(gap<3) continue;
                Same(4,xs[i-1]-first);
                Same(6,gap);
                first=xs[i]; count++;
            }
            Same(4,xs.Last()-first);
            Assert.AreEqual(20,count);
        }

        [Test]
        public void TwoWayAvenueHasSeparateDoubleYellowAndSolidWhiteApproaches()
        {
            Cross(RoadKind.Avenue);
            var yellow=Ink(Yellow,.12f).Where(p=>p.X>30).Select(p=>p.Y).Distinct().OrderBy(y=>y).ToArray();
            Assert.AreEqual(4,yellow.Length);
            for(int i=0;i<4;i++) Same(-.15f+i*.1f,yellow[i]);
            var white=Ink(White,.12f).Where(p=>p.X>20 && Math.Abs(p.Y-4.29f)<Tolerance).ToArray();
            Same(12,white.Max(p=>p.X)-white.Min(p=>p.X));
            var edge=Ink(White,.10f).Where(p=>p.X>30 && p.Y>0).ToArray();
            Same(.15f,edge.Max(p=>p.Y)-edge.Min(p=>p.Y));
            var curb=Ink(Red,.15f).Where(p=>p.X>16 && p.Y>0).ToArray();
            Same(.10f,curb.Max(p=>p.Y)-curb.Min(p=>p.Y));
        }

        [TestCase(RoadKind.Alley,2f,false)]
        [TestCase(RoadKind.Street,3f,true)]
        [TestCase(RoadKind.Avenue,3f,true)]
        [TestCase(RoadKind.Boulevard,3f,true)]
        public void CrosswalkPitchAndCarStopFollowBothTravelDirections(RoadKind kind,float depth,bool box)
        {
            Cross(kind,true);
            foreach(int sign in new[]{-1,1})
            {
                var walk=Ink(White,.21f).Select(p=>p*sign).Where(p=>p.X>RoadSpec.Get(kind).Width*.5f).ToArray();
                var ys=walk.Select(p=>p.Y).Distinct().OrderBy(y=>y).ToArray();
                Assert.GreaterOrEqual(ys.Length,10);
                for(int i=0;i<ys.Length;i+=2)
                {
                    Same(.4f,ys[i+1]-ys[i]);
                    if(i>0) Same(.6f,ys[i]-ys[i-1]);
                }
                float end=walk.Max(p=>p.X);
                Same(depth,end-walk.Min(p=>p.X));
                var lines=Ink(White,.16f).Select(p=>p*sign).Where(p=>p.X>end).ToArray();
                Assert.IsTrue(lines.All(p=>p.Y>0),"Stop bars must only cover the inbound side.");
                float start=lines.Min(p=>p.X);
                Same(2.25f,start-end);
                Same(.35f,lines.Where(p=>p.X<start+1 && p.Y>1 && p.Y<RoadSpec.Get(kind).Width*.3f).Max(p=>p.X)-start);
                Same(box ? 3.85f : .35f,lines.Max(p=>p.X)-start);
                if(box)
                {
                    Assert.IsTrue(Ink(White,.17f).Select(p=>p*sign).Any(p=>p.X>start+.35f && p.X<start+3.85f));
                    Assert.IsTrue(Ink(Yellow,.17f).Select(p=>p*sign).Any(p=>p.X>end && p.Y<0));
                }
            }
            Assert.AreEqual(box,Ink(Green,.14f).Length>0);
            Assert.AreEqual(RoadSpec.Get(kind).Lanes==4,Ink(White,.215f).Length>0);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BoulevardIslandAndTreesClearTheWalk(bool reversed)
        {
            Cross(RoadKind.Boulevard,reversed);
            float end=Ink(Green,.14f).Max(p=>p.X);
            var tip=Ink(0xd4cbb8,.16f).Where(p=>Math.Abs(p.Y)<2.1f);
            Same(end+.5f,tip.Min(p=>Math.Abs(p.X)));
            Assert.IsTrue(mesh.Canopies.All(c=>Math.Max(Math.Abs(c.Point.X),Math.Abs(c.Point.Y))>=end+10));
            foreach(int sign in new[]{1,-1})
            {
                var line=Ink(Yellow,.13f).Where(p=>p.X>end && p.Y*sign>0);
                Same(2.15f,line.Min(p=>p.Y*sign));
                Same(2.25f,line.Max(p=>p.Y*sign));
                Assert.IsTrue(mesh.Vertices.Any(v=>v.Point.X*sign>end && v.Rgb==0x1453bb));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RecessedBaysKeepSidewalksOpenAndSeparateTheTwoVehicleTypes(bool reversed)
        {
            UseKeelungTerrain();
            var centre=V.UnitX*460;
            V p=V.UnitX*(reversed ? -220 : 220);
            Add(centre-p,centre+p,RoadKind.Boulevard);
            AssertNoParking();
            Add(centre,centre+V.UnitY*100);
            terrain.Grade(network,true);
            mesh.Render(network,false);
            var posts=mesh.Vertices.Where(v=>v.Rgb==0x134e9a && v.Point.X>centre.X).ToArray();
            Assert.AreEqual(8*6,posts.Length);
            Assert.IsTrue(posts.All(v=>Math.Abs(v.Point.Y)>11.84f && Math.Abs(v.Point.Y)<14.04f));
            foreach(int sign in new[]{1,-1})
            {
                var ticks=Ink(White,.135f).Where(v=>v.X>centre.X && sign*v.Y>12).ToArray();
                var cars=ticks.Where(v=>Math.Abs(Math.Abs(v.Y)-12.89f)<Tolerance).ToArray();
                var scooters=ticks.Where(v=>Math.Abs(Math.Abs(v.Y)-14.04f)<Tolerance).ToArray();
                Pitch(cars,3,6);
                Pitch(scooters,10,1.1f);
                Same(14.04f,scooters.Max(v=>Math.Abs(v.Y)));
                float first=ticks.Min(v=>v.X),last=ticks.Max(v=>v.X);
                Assert.IsFalse(mesh.Canopies.Any(c=>c.Point.X>=first && c.Point.X<=last && Math.Abs(c.Point.Y)>11));
                var walk=mesh.Vertices.Where(v=>v.Rgb==0xc9c8bb && v.Point.Y*sign>0 &&
                    (Inside(v.Point,cars) || Inside(v.Point,scooters)));
                Same(1.96f,walk.Max(v=>v.Point.Y*sign)-walk.Min(v=>v.Point.Y*sign));
                var red=Ink(Red,.135f).Where(v=>v.X>centre.X && v.Y*sign>0).ToArray();
                Assert.IsNotEmpty(red);
                Assert.IsFalse(red.Any(v=>Inside(v,cars) || Inside(v,scooters)));
            }
            Assert.IsTrue(network.Undo());
            AssertNoParking();

            bool Inside(V p,V[] ticks) => p.X>ticks.Min(v=>v.X) && p.X<ticks.Max(v=>v.X);
            void Pitch(V[] ticks,int stalls,float pitch)
            {
                var x=ticks.Select(v=>v.X).OrderBy(v=>v).ToArray();
                int first=0,count=0;
                for(int i=1;i<=x.Length;i++)
                {
                    // A stroke can straddle an extra ribbon sample.
                    if(i<x.Length && x[i]-x[i-1]<.2f) continue;
                    Same(.10f,x[i-1]-x[first]);
                    Same(count*pitch,x[first]-x[0]);
                    first=i;
                    count++;
                }
                Assert.AreEqual(stalls+1,count);
            }
        }

        void UseKeelungTerrain()
        {
            terrain=new RegionMap(new TaiwanTerrain(FoundationTests.SurveyBytes()));
            mesh=new RoadGeometry(terrain);
            network=new RoadNetwork(terrain.NaturalHeight);
        }

        [Test]
        public void SteepKerbOnlySuppressesTheAffectedGroup()
        {
            UseKeelungTerrain();
            Add(V.UnitX*580,V.UnitX*1020,RoadKind.Boulevard);
            Add(V.UnitX*800,new V(800,100));
            terrain.Grade(network,true);
            mesh.Render(network,false);
            var posts=mesh.Vertices.Where(v=>v.Rgb==0x134e9a).ToArray();
            Assert.AreEqual(8*6,posts.Length);
            Assert.IsTrue(posts.All(v=>v.Point.X<800));
        }

        void AssertNoParking()
        {
            mesh.Render(network,false);
            Assert.IsFalse(mesh.Vertices.Any(v=>v.Rgb==0x134e9a));
        }

        [TestCase(130,0)]
        [TestCase(210,8)]
        public void ShortAndRaisedBoulevardsKeepTheirFullSidewalk(float length,int level)
        {
            UseKeelungTerrain();
            Cross(RoadKind.Boulevard,level:level,length:length);
            AssertNoParking();
        }

        [Test]
        public void TwoStageBoxesAreClearOfCrossTrafficAndThroughGuides()
        {
            Cross(RoadKind.Avenue);
            var boxes=Ink(White,.16f).Where(p=>Math.Abs(p.X)<16 && Math.Abs(p.Y)<16).ToArray();
            Assert.AreEqual(4*4*4,boxes.Length);
            var east=boxes.Where(p=>p.X>9).ToArray();
            Assert.IsTrue(east.All(p=>p.Y>4.5f));
            Same(2.5f,east.Max(p=>p.X)-east.Min(p=>p.X));
            Same(3.25f,east.Max(p=>p.Y)-east.Min(p=>p.Y));
            float walk=Ink(Green,.14f).Where(p=>p.X>10).Min(p=>p.X);
            Assert.GreaterOrEqual(walk-east.Max(p=>p.X),.5f);
            var guides=Ink(White,.13f).Where(p=>p.X>9 && p.Y>0 && p.Y<5).ToArray();
            Same(.10f,guides.Max(p=>p.Y)-guides.Min(p=>p.Y));
            var xs=guides.Select(p=>p.X).Distinct().OrderBy(x=>x).ToArray();
            Assert.Greater(xs.Length,8);
            for(int i=1;i<xs.Length;i++) Same(.5f,xs[i]-xs[i-1]);
        }

        [Test]
        public void ShortArmsDropTheScooterBoxBeforeCrowdingTheStopLine()
        {
            Cross(RoadKind.Avenue,length:38);
            var paint=Ink(White,.16f).Where(p=>p.X>16).ToArray();
            Same(.35f,paint.Max(p=>p.X)-paint.Min(p=>p.X));
            Assert.IsEmpty(Ink(White,.17f));
            Assert.IsEmpty(Ink(Yellow,.17f));
            Assert.IsNotEmpty(Ink(Green,.14f));
        }

        [Test]
        public void ElevatedJunctionOmitsBothTypesOfScooterBoxes()
        {
            Cross(RoadKind.Avenue,level:8);
            var paint=Ink(White,8.16f).Where(p=>p.X>16).ToArray();
            Same(.35f,paint.Max(p=>p.X)-paint.Min(p=>p.X));
            Assert.IsFalse(Ink(White,8.16f).Any(p=>Math.Abs(p.X)<16 && Math.Abs(p.Y)<16));
        }

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(8)]
        public void EachRoundaboutArmGetsSignsAndYieldTrianglesInsteadOfStopBars(int count)
        {
            for(int i=0;i<count;i++)
            {
                float a=i*(2*MathF.PI/count);
                Add(V.Zero,new V(MathF.Cos(a),MathF.Sin(a))*180);
            }
            var node=network.JunctionNear(V.Zero,1);
            Assert.IsTrue(network.ToggleRoundabout(node));
            mesh.Render(network,false);
            Assert.AreEqual(0,new TrafficSimulation(network).SignalCount);
            Assert.AreEqual(3*count,mesh.Vertices.Count(v=>v.Rgb==0xd9252c));
            Assert.AreEqual(72*count,mesh.Vertices.Count(v=>v.Rgb==0x1453bb));
            Assert.IsEmpty(Ink(White,.16f));
            Assert.IsEmpty(Ink(Yellow,.17f));
            float walk=Ink(Green,.14f).Where(p=>Math.Abs(p.Y)<1).Max(p=>p.X);
            var triangles=Ink(White,.17f).Where(p=>p.X>walk && p.X<walk+6 && p.Y>0 && p.Y<8).ToArray();
            Assert.AreEqual(24,triangles.Length);
            Same(2.25f,triangles.Min(p=>p.X)-walk);
            Same(3,triangles.Max(p=>p.X)-triangles.Min(p=>p.X));
            var outer=triangles.Where(p=>p.Y>4.5f).ToArray();
            Same(1.2f,outer.Max(p=>p.Y)-outer.Min(p=>p.Y));
            Assert.IsTrue(network.ToggleRoundabout(network.JunctionNear(V.Zero,1)));
            mesh.Render(network,false);
            Assert.IsFalse(mesh.Vertices.Any(v=>v.Rgb==0xd9252c || v.Rgb==0x1453bb));
            Assert.IsNotEmpty(Ink(White,.16f));
            Assert.AreEqual(count,new TrafficSimulation(network).SignalCount);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LocalStreetAndAlleyUseOneStopSignAndNoSignalMasts(bool reverse)
        {
            V along=(reverse ? -1 : 1)*V.UnitX*150;
            Add(-along,along,RoadKind.Street);
            V stem=V.UnitY*120;
            Add(reverse ? stem : V.Zero,reverse ? V.Zero : stem,RoadKind.Alley);
            var node=network.JunctionNear(V.Zero,1);
            Assert.IsTrue(node.HasStopSign);
            Assert.IsFalse(node.HasSignals);
            mesh.Render(network,false);
            var bar=Ink(White,.16f);
            Assert.IsTrue(bar.All(p=>p.Y>12 && p.X<0));
            Same(.35f,bar.Max(p=>p.Y)-bar.Min(p=>p.Y));
            var word=Ink(White,.17f).Where(p=>p.Y>12).ToArray();
            Assert.GreaterOrEqual(word.Min(p=>p.Y)-bar.Max(p=>p.Y),2);
            Assert.AreEqual(24,mesh.Vertices.Count(p=>p.Rgb==0xd9252c));
            var outline=mesh.Vertices.Where(p=>p.Rgb==0x899291).ToArray();
            Assert.AreEqual(24,outline.Length);
            Same(.7f,outline.Max(a=>outline.Max(b=>MathF.Sqrt(V.DistanceSquared(a.Point,b.Point)+
                (a.Y-b.Y)*(a.Y-b.Y)))));
            var face=mesh.Vertices.Where(p=>p.Rgb==0xd9252c);
            Same(.025f,outline.Max(p=>p.Y)-face.Max(p=>p.Y));
            var foot=outline[0].Point+V.UnitY*.03f;
            Same(2.1f,outline.Min(p=>p.Y)-terrain.Surface(foot.X,foot.Y)-.28f);
            var flow=new TrafficSimulation(network);
            Assert.AreEqual(0,flow.SignalCount);
            mesh.RenderSignals(flow);
            Assert.IsEmpty(mesh.Vertices);
            Add(V.Zero,-stem,RoadKind.Alley);
            flow.Synchronize();
            Assert.AreEqual(4,flow.SignalCount);
            mesh.Render(network,false);
            Assert.IsFalse(mesh.Vertices.Any(p=>p.Rgb==0xd9252c));
            Assert.IsTrue(network.Undo());
            flow.Synchronize();
            Assert.AreEqual(0,flow.SignalCount);
        }

        [TestCase(3)]
        [TestCase(5)]
        [TestCase(6)]
        public void UnpairedAndSkewArmsStillHaveTwoMatchingRedFaces(int count)
        {
            if(count==3)
            {
                Add(-140*V.UnitX,140*V.UnitX,RoadKind.Street);
                Add(V.Zero,-120*V.UnitY,RoadKind.Street);
            }
            else
                for(int i=0;i<count;i++)
                {
                    float a=i*(2*MathF.PI/count);
                    Add(V.Zero,new V(MathF.Cos(a),MathF.Sin(a))*180);
                }
            var flow=new TrafficSimulation(network);
            mesh.RenderSignals(flow);
            Assert.AreEqual(2*count*17,mesh.Vertices.Count(v=>v.Rgb==0xff5740));
            if(count==3)
            {
                var anchors=mesh.Vertices.Where(v=>v.Rgb==0x596368 && v.Point.X<0 && v.Point.X> -8);
                Assert.AreEqual(8,anchors.Count());
                Assert.IsTrue(anchors.All(v=>v.Point.Y>5.92f && v.Point.Y<8));
            }
        }

        [Test]
        public void SharedSignalMastsShowThirtyCentimetreRedLensesOnTheDriversLeft()
        {
            Cross(RoadKind.Avenue);
            var flow=new TrafficSimulation(network);
            float bar=Ink(White,.16f).Where(p=>p.X>16).Min(p=>p.X)+.175f;
            mesh.RenderSignals(flow);
            Assert.AreEqual(4*8,mesh.Vertices.Count(v=>v.Rgb==0x596368),"One anchor per arm");
            var lenses=mesh.Vertices.Where(v=>v.Rgb==0xff5740).ToArray();
            Assert.AreEqual(8*17,lenses.Length,"Near and far faces");
            foreach(int sign in new[]{1,-1})
            {
                var near=lenses.Where(v=>sign*v.Point.X>bar).ToArray();
                var far=lenses.Where(v=>sign*v.Point.X< -16 && sign*v.Point.X> -bar && sign*v.Point.Y<0).ToArray();
                Assert.AreEqual(17,near.Length);
                Assert.AreEqual(17,far.Length);
                Assert.Greater(bar-sign*far[0].Point.X,10);
                float x=near[0].Point.X;
                var rim=mesh.Vertices.Where(v=>v.Rgb==0xff3529 && Math.Abs(v.Point.X-x)>.001f &&
                    Math.Abs(v.Point.X-x)<.004f).ToArray();
                Assert.AreEqual(17,rim.Length);
                Same(.30f,rim.Max(v=>v.Y)-rim.Min(v=>v.Y));
                Assert.IsTrue(mesh.Vertices.Any(v=>v.Rgb==0x202a30 && Math.Abs(v.Point.X-x)<Tolerance &&
                    (v.Point.Y-near[0].Point.Y)*sign>.3f),"Amber is to the right of red.");
            }
        }
    }
}
