using System;
using System.Collections.Generic;
using NUnit.Framework;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation.Tests
{
    public sealed class WelcomeTests
    {
        readonly Dictionary<CityMap,RegionProfile> profiles=new Dictionary<CityMap,RegionProfile>();

        [OneTimeSetUp]
        public void LoadSurveys()
        {
            var atlas=new CityAtlas(name=>FoundationTests.SurveyBytes(name));
            foreach(CityMap id in Enum.GetValues(typeof(CityMap)))
                profiles[id]=new RegionProfile(atlas.Terrain(id));
        }

        [TestCase(1080,800)]
        [TestCase(1280,800)]
        [TestCase(1920,800)]
        public void IslandFramesAllThreeSurveysAndSeparatesTheirButtons(float width,float height)
        {
            var journey=new WelcomeJourney();
            journey.Skip();
            var (origin,size)=journey.Frame(width,height);
            Assert.AreEqual(9f/16,size.X/size.Y,.0001f);
            Assert.GreaterOrEqual(origin.X,0);
            Assert.GreaterOrEqual(origin.Y,0);
            Assert.LessOrEqual(origin.X+size.X,width);
            Assert.LessOrEqual(origin.Y+size.Y,height);
            float w=WelcomeJourney.PinWidth,h=WelcomeJourney.PinHeight;
            var labels=new List<V>();
            foreach(var item in profiles)
            {
                var p=item.Value;
                var uv=WelcomeJourney.AtlasPoint(p);
                Assert.AreEqual(p.East,136070+uv.X*230400,1);
                Assert.AreEqual(p.North,2815470-uv.Y*409600,1);
                Assert.That(uv.X,Is.InRange(0f,1f));
                Assert.That(uv.Y,Is.InRange(0f,1f));
                var label=WelcomeJourney.LabelCenter(item.Key,width,height);
                Assert.That(label.X,Is.InRange(w/2,width-w/2));
                Assert.That(label.Y,Is.InRange(h/2,height-h/2));
                foreach(var other in labels)
                    Assert.IsTrue(Math.Abs(label.X-other.X)>=w || Math.Abs(label.Y-other.Y)>=h);
                labels.Add(label);
            }
        }

        [TestCase(CityMap.Touqian)]
        [TestCase(CityMap.Tamsui)]
        [TestCase(CityMap.Keelung)]
        public void ApproachSlowsToRestAtTheSurveyBeforeStart(CityMap id)
        {
            var journey=new WelcomeJourney();
            var profile=profiles[id];
            var uv=WelcomeJourney.AtlasPoint(profile);
            const float width=1280,height=800;
            var target=new V((width-WelcomeJourney.CardWidth-48)*.5f,height*.5f);
            float Distance()
            {
                var (origin,size)=journey.Frame(width,height);
                return V.Distance(origin+size*uv,target);
            }
            Assert.AreEqual(Arrival.Intro,journey.Step);
            journey.Advance(5);
            Assert.AreEqual(Arrival.Island,journey.Step);
            journey.Start();
            Assert.AreEqual(Arrival.Island,journey.Step);
            float last=Distance(),speed=float.MaxValue;
            journey.Choose(id,profile);
            journey.Start();
            Assert.AreEqual(Arrival.Approach,journey.Step);
            Assert.AreEqual(last,Distance(),.001f);
            for(int i=0;i<8;i++)
            {
                journey.Advance(.1f);
                float now=Distance();
                Assert.Greater(last-now,0);
                Assert.Less(last-now,speed);
                if(journey.Focus<.95f) Assert.AreEqual(0,journey.Detail);
                speed=last-now;
                last=now;
            }
            journey.Advance(2);
            Assert.AreEqual(Arrival.Region,journey.Step);
            Assert.AreEqual(id,journey.Selected);
            Assert.AreEqual(1,journey.Detail);
            Assert.AreEqual(0,Distance(),.001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BackDuringZoomOrPanDoesNotJump(bool pan)
        {
            var journey=new WelcomeJourney();
            journey.Skip();
            var overview=journey.Frame(1080,800);
            if(pan)
            {
                journey.Choose(CityMap.Tamsui,profiles[CityMap.Tamsui]);
                journey.Advance(2);
            }
            var previous=journey.Frame(1080,800);
            journey.Choose(CityMap.Keelung,profiles[CityMap.Keelung]);
            Assert.AreEqual(previous,journey.Frame(1080,800));
            journey.Advance(.25f);
            var interrupted=journey.Frame(1080,800);
            Assert.AreNotEqual(previous,interrupted);
            journey.Back();
            Assert.AreEqual(Arrival.Return,journey.Step);
            Assert.AreEqual(interrupted,journey.Frame(1080,800));
            journey.Advance(2);
            Assert.AreEqual(Arrival.Island,journey.Step);
            Assert.AreEqual(overview,journey.Frame(1080,800));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StartLocksTheSelectionUntilMountAndSupportsRetry(bool reduced)
        {
            var journey=new WelcomeJourney();
            journey.ReduceMotion(reduced);
            if(!reduced) journey.Skip();
            Assert.AreEqual(Arrival.Island,journey.Step);
            journey.Choose(CityMap.Touqian,profiles[CityMap.Touqian]);
            if(!reduced) journey.Advance(2);
            journey.Choose(CityMap.Tamsui,profiles[CityMap.Tamsui]);
            if(!reduced) journey.Advance(2);
            journey.Start();
            if(!reduced) journey.Advance(1);
            Assert.AreEqual(Arrival.Loading,journey.Step);
            journey.Back();
            journey.Start();
            journey.Choose(CityMap.Keelung,profiles[CityMap.Keelung]);
            journey.Advance(30);
            Assert.AreEqual(Arrival.Loading,journey.Step);
            Assert.AreEqual(1,journey.Curtain);
            Assert.AreEqual(CityMap.Tamsui,journey.Selected);
            journey.Mounted(false);
            Assert.AreEqual(Arrival.Region,journey.Step);
            Assert.AreEqual(0,journey.Curtain);
            journey.Start();
            if(!reduced) journey.Advance(1);
            journey.Mounted(true);
            if(!reduced)
            {
                Assert.AreEqual(Arrival.Reveal,journey.Step);
                journey.ReduceMotion(true);
            }
            Assert.AreEqual(Arrival.Playing,journey.Step);
            Assert.IsFalse(journey.Moving);
            Assert.AreEqual(0,journey.Curtain);
        }
    }
}
