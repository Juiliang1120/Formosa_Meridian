using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation.Tests
{
    public sealed class RoadPlaytestTests
    {
        static byte[] Survey(string key) => FoundationTests.SurveyBytes(key);
        static string Save(RoadTrace trace)
        {
            using var writer=new StringWriter(CultureInfo.GetCultureInfo("fr-FR"));
            trace.Write(writer);
            return writer.ToString();
        }

        [TestCase(0)]
        [TestCase(715)]
        [TestCase(int.MaxValue)]
        public void EveryFamilyCanRunAndReplayOnItsOwn(int seed)
        {
            var tests=new RoadPlaytests(seed,Survey);
            for(int i=1;i<=RoadPlaytests.BatchSize;i++)
            {
                tests.Run(i);
                Assert.IsFalse(tests.Trace.Full);
                Assert.That(tests.Trace.Count,Is.GreaterThan(5));
                Assert.AreEqual(tests.Trace.Count,RoadTrace.Replay(new StringReader(Save(tests.Trace)),Survey),tests.Name);
            }
        }

        [Test]
        public void SeedAndCaseIdentifyTheSameRouteRegardlessOfPriorTests()
        {
            var tests=new RoadPlaytests(42,Survey);
            tests.Run(27);
            var saved=Save(tests.Trace);
            tests.Run(1);
            tests.Run(27);
            Assert.AreEqual(saved,Save(tests.Trace));
            var other=new RoadPlaytests(43,Survey);
            other.Run(27);
            Assert.AreNotEqual(saved,Save(other.Trace));
        }

        [Test]
        public void ReportIncludesEveryLayoutAndDoesNotChangeTheInputSequence()
        {
            var suite=new RoadPlaytests(715,Survey);
            var sheet=new RoadTestSheet(suite.Seed);
            for(int i=1;i<=RoadPlaytests.BatchSize;i++)
            {
                suite.Run(i);
                string saved=Save(suite.Trace);
                suite.Run(i,sheet);
                Assert.AreEqual(saved,Save(suite.Trace));
            }
            string svg=sheet.Svg();
            StringAssert.Contains("715",svg);
            StringAssert.Contains("8 / 8",svg);
            StringAssert.Contains("<circle",svg);
            StringAssert.Contains("stroke-dasharray",svg);
            StringAssert.Contains("Grade",svg);
            StringAssert.DoesNotContain("NaN",svg);
            StringAssert.DoesNotContain("Infinity",svg);
            var doc=new System.Xml.XmlDocument();
            doc.LoadXml(svg);
            Assert.AreEqual("svg",doc.DocumentElement.LocalName);
            Assert.AreEqual(8,doc.SelectNodes("//*[@clip-path]").Count);
        }

        [Test]
        public void AFreehandEndpointInsideTheStartingJunctionIsANoOp()
        {
            var tests=new RoadPlaytests(904981,Survey);
            tests.Run(5032);
            Assert.AreEqual(1,tests.Anchors);
            Assert.AreEqual(12,tests.Builds+tests.Rejections+tests.Anchors);
        }

        [Test]
        public void ShortGridHandleCanBeRetriedWithoutPayingTwice()
        {
            var tests=new RoadPlaytests(20261229,Survey);
            tests.Run(6912);
            Assert.AreEqual(1,tests.HandleRetries);
            Assert.AreEqual(12,tests.Builds+tests.Rejections+tests.Anchors);
            Assert.AreEqual(tests.Trace.Count,RoadTrace.Replay(new StringReader(Save(tests.Trace)),Survey));
        }

        [Test]
        public void MacReviewUsesTheSameFifthArmAndCanRestoreItsIsland()
        {
            var tests=new RoadPlaytests(321,Survey);
            tests.Run(1);
            var city=new CityAtlas(Survey).Open(CityMap.Touqian);
            city.Terrain.Grade(city.Roads,true);
            var tool=new RoadDrawing(city.Terrain,city.Roads) { Trace=new RoadTrace(city.Id,true) };
            tool.Command("road");
            tests.ReviewFifth(tool);
            Assert.AreEqual(Save(tests.Trace),Save(tool.Trace));
            tool.Command("demo");
            tool.Command("undo");
            city.Traffic.Synchronize();
            Assert.AreEqual(15,city.Traffic.SignalCount);
            tool.Command("redo");
            city.Traffic.Synchronize();
            Assert.AreEqual(10,city.Traffic.SignalCount);
            Assert.AreEqual(1,city.Roads.RoundaboutCount);
        }

        [TestCase(0)]
        [TestCase(715)]
        [TestCase(20261229)]
        public void GeneratedFifthArmFollowsTheFixedReviewWithoutAnExtraApproach(int seed)
        {
            var city=new CityAtlas(Survey).Open(CityMap.Touqian);
            city.Terrain.Grade(city.Roads,true);
            var tool=new RoadDrawing(city.Terrain,city.Roads) { Trace=new RoadTrace(city.Id,true) };
            var centre=TrafficExample.TouqianEast;
            var net=city.Roads;
            int funds=net.Funds,edges=net.Edges.Count;
            void Click(V p) => tool.PointAt(p,4,true);
            void Expect(int degree,int circles,int signals)
            {
                city.Traffic.Synchronize();
                Assert.AreEqual(degree,net.JunctionNear(centre,1).Degree);
                Assert.AreEqual(circles,net.RoundaboutCount);
                Assert.AreEqual(signals,city.Traffic.SignalCount);
                Assert.AreEqual(edges+degree-4,net.Edges.Count);
            }

            // TrafficReview 07a: build and undo the temporary alley.
            tool.Command("road"); tool.Command("road1");
            Click(new V(440,564)); Click(new V(740,564)); tool.Cancel();
            tool.Command("road0");
            Click(new V(590,564)); Click(new V(590,427)); tool.Cancel();
            tool.Command("undo"); tool.Command("undo");
            Expect(4,0,14);

            // 07b–09: the fixed fifth branch, roundabout, removal and undo.
            tool.Command("road2"); tool.Command("angle");
            Click(centre); Click(new V(842,97)); tool.Command("angle");
            Expect(5,0,15);
            tool.Command("roundabout"); Click(centre); tool.Command("roundabout");
            tool.Command("demo"); tool.PointAt(centre,4,false); Click(centre); tool.Command("demo");
            tool.Command("undo");
            tool.Command("roundabout"); tool.Command("roundabout");
            Expect(5,1,10);

            tool.Command("undo"); tool.Command("undo");
            Expect(4,0,14);
            Assert.AreEqual(funds,net.Funds);
            tool.Command("road");
            new RoadPlaytests(seed,Survey).ReviewFifth(tool);
            tool.Command("demo");
            if(!tool.Angle) tool.Command("angle");
            if(tool.Curve) tool.Command("straight");
            if(tool.Kind!=RoadKind.Avenue) tool.Command("road2");
            tool.Command("undo");
            Expect(5,0,15);
            tool.Command("redo");
            Expect(5,1,10);
            Assert.IsFalse(tool.Active);
            Assert.AreEqual(tool.Trace.Count,RoadTrace.Replay(new StringReader(Save(tool.Trace)),Survey));
        }

        [Test]
        public void CaptureKeepsTheLastRejectionEvenWhenPointerMovesAway()
        {
            var tool=new RoadDrawing(new CityAtlas(Survey).Terrain(CityMap.Touqian));
            tool.Trace=new RoadTrace(CityMap.Touqian,false);
            tool.Command("road");
            tool.PointAt(new V(510,600),3,true);
            for(int i=0;i<200;i++) tool.PointAt(new V(511+i*.01f,600),3,false);
            Assert.AreEqual(RoadError.Short,tool.Error);
            tool.PointAt(new V(630,600),3,false);
            Assert.AreEqual(RoadError.None,tool.Error);
            tool.Command("escape");
            string trace=Save(tool.Trace);
            Assert.AreEqual(5,tool.Trace.Count);
            StringAssert.Contains("Short",trace);
            Assert.AreEqual(5,RoadTrace.Replay(new StringReader(trace),Survey));
        }

        [Test]
        public void ScreenSpaceSnapReplaysAfterSwitchingAwayAndBack()
        {
            var city=new CityAtlas(Survey).Open(CityMap.Touqian);
            city.Terrain.Grade(city.Roads,true);
            var trace=new RoadTrace(city.Id,true);
            var tool=new RoadDrawing(city.Terrain,city.Roads) {Trace=trace};
            tool.Command("road");
            V raw=new V(925.25f,322.5f);
            tool.PointAt(raw,6,true,(p,h)=>11.75f);
            tool.PointAt(new V(895.25f,530),6,true,(p,h)=>6.5f);
            var next=new RoadDrawing(city.Terrain,city.Roads) {Trace=trace};
            trace.Resume(next);
            next.Command("road");
            next.PointAt(raw,6,true,(p,h)=>2);
            next.Cancel();
            string saved=Save(trace);
            StringAssert.Contains("11.75",saved);
            StringAssert.Contains("mount",saved);
            Assert.AreEqual(trace.Count,RoadTrace.Replay(new StringReader(saved),Survey));
            string changed=saved.Replace("11.75","1");
            var error=Assert.Throws<InvalidDataException>(()=>RoadTrace.Replay(new StringReader(changed),Survey));
            StringAssert.Contains("step 2",error.Message);
        }

        [Test]
        public void AThrowingInputIsPreservedEvenIfThePlayerKeepsMoving()
        {
            var city=new CityAtlas(Survey).Open(CityMap.Touqian);
            var tool=new RoadDrawing(city.Terrain,city.Roads) { Trace=new RoadTrace(city.Id,true) };
            tool.Command("road");
            Assert.Throws<InvalidOperationException>(()=>tool.PointAt(new V(925.25f,322.5f),6,false,
                (p,h)=>throw new InvalidOperationException("pointer check")));
            string saved=Save(tool.Trace);
            StringAssert.Contains("preview\t925.25\t322.5",saved);
            StringAssert.Contains("fault\tInvalidOperationException",saved);
            tool.PointAt(new V(590,600),6,true);
            tool.Cancel();
            Assert.AreEqual(saved,Save(tool.Trace));
            var error=Assert.Throws<InvalidDataException>(()=>RoadTrace.Replay(new StringReader(saved),Survey));
            StringAssert.Contains("step 2",error.Message);
        }

        [Test]
        public void FullTraceRetainsOnlyABoundedPrefixAndCannotReportSuccess()
        {
            var tool=new RoadDrawing(new CityAtlas(Survey).Terrain(CityMap.Touqian));
            tool.Trace=new RoadTrace(CityMap.Touqian,false);
            for(int i=0;i<17000;i++) tool.Command("angle");
            Assert.IsTrue(tool.Trace.Full);
            Assert.AreEqual(16384,tool.Trace.Count);
            string saved=Save(tool.Trace);
            StringAssert.Contains("TRUNCATED",saved);
            Assert.Throws<InvalidDataException>(()=>RoadTrace.Replay(new StringReader(saved),Survey));
        }

        [Test]
        public void TruncatedOrInvalidTraceCannotPassAsACompleteReplay()
        {
            var tool=new RoadDrawing(new CityAtlas(Survey).Terrain(CityMap.Touqian));
            tool.Trace=new RoadTrace(CityMap.Touqian,false);
            tool.Command("road");
            tool.PointAt(new V(600,500),3,true);
            string saved=Save(tool.Trace);
            foreach(string corrupt in new[]{"",saved+"TRUNCATED\n",saved.Replace("600","NaN"),
                saved.Substring(0,saved.IndexOf("end\t",StringComparison.Ordinal)),
                saved.Replace("end\t2","end\t1"),saved.Replace("Touqian","0"),
                saved.Replace("1000000","1000001"),saved.Replace("click","unknown")})
                Assert.Throws<InvalidDataException>(()=>RoadTrace.Replay(new StringReader(corrupt),Survey));
        }
    }
}
