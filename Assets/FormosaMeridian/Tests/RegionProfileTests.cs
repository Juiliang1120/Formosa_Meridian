using System;
using NUnit.Framework;

namespace FormosaMeridian.Foundation.Tests
{
    public sealed class RegionProfileTests
    {
        [TestCase(CityMap.Touqian,82.779,8.454)]
        [TestCase(CityMap.Tamsui,75.913,20.682)]
        [TestCase(CityMap.Keelung,81.768,6.890)]
        public void PreviewMatchesTheSurveyAndStartingNetworkWithoutOpeningACity(CityMap id,double gentle,double water)
        {
            var atlas=new CityAtlas(name=>FoundationTests.SurveyBytes(name));
            var terrain=atlas.Terrain(id);
            var profile=new RegionProfile(terrain);
            Assert.IsFalse(atlas.Visited(id));
            Assert.AreEqual(terrain.Survey.East,profile.East);
            Assert.AreEqual(terrain.Survey.North,profile.North);
            Assert.AreEqual(gentle,profile.GentlePercent,.01);
            Assert.AreEqual(water,profile.WaterPercent,.01);

            var city=atlas.Open(id);
            Assert.AreEqual(city.Roads.Funds,profile.Funds);
            Assert.AreEqual(city.Traffic.EntranceCount,profile.EntranceCount);
            int bridges=0;
            foreach(var path in city.Roads.Paths) bridges+=path.Bridges.Count;
            Assert.AreEqual(bridges,profile.BridgeCount);
        }

        [Test]
        public void PreviewIgnoresGradingAndLeavesEditsIntact()
        {
            var atlas=new CityAtlas(name=>FoundationTests.SurveyBytes(name));
            var city=atlas.Open(CityMap.Tamsui);
            var initial=new RegionProfile(city.Terrain);
            Assert.IsTrue(city.Roads.Undo());
            city.Terrain.Grade(city.Roads,true);
            var funds=city.Roads.Funds;
            Assert.AreNotEqual(initial.Funds,funds);

            Assert.AreEqual(initial,new RegionProfile(city.Terrain));
            Assert.AreEqual(funds,city.Roads.Funds);
            Assert.IsTrue(city.Roads.CanRedo);
        }

        [Test]
        public void PreviewRequiresASurvey()
        {
            Assert.Throws<ArgumentNullException>(()=>new RegionProfile(null));
            Assert.Throws<ArgumentException>(()=>new RegionProfile(new RegionMap()));
        }
    }
}
