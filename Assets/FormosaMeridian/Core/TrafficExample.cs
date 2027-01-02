using System;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public static class TrafficExample
    {
        // Two crossings between Hsinchu and Zhubei, joined by riverside
        // routes. These are editable gameplay roads, not survey features.
        public static readonly V TouqianEast=new V(584,62);
        public static readonly V TouqianWest=new V(-160,620);

        // The same paid builds and terrain checks run in the Player and the regression suite.
        public static void Build(RoadNetwork network,Action changed=null) => Build(network,CityMap.Keelung,changed);

        public static void Build(RoadNetwork network,CityMap map,Action changed=null)
        {
            var path=new RoadPath();
            void Add(RoadKind kind,V start,V end,V? bend=null)
            {
                path.Trace(start,bend,end,kind,0);
                var result=network.Build(path);
                if(result!=RoadError.None) throw new InvalidOperationException($"{map} {kind} {start} to {end}: {result}");
                changed?.Invoke();
            }

            if(map==CityMap.Touqian)
            {
                V west=new V(-448,-164), east=new V(104,-578);
                // North-bank boulevard and south-bank route along the floodplain.
                Add(RoadKind.Boulevard,new V(-320,740),new V(752,-64));
                Add(RoadKind.Avenue,west,east);
                Add(RoadKind.Avenue,west,TouqianWest);
                Add(RoadKind.Avenue,east,TouqianEast);
                // Curve into the boundary at right angles, leaving room for edits.
                Add(RoadKind.Avenue,TouqianEast,new V(924,320),new V(777.5f,320));
                Add(RoadKind.Avenue,TouqianWest,new V(-88,904),new V(-88,816));
                Add(RoadKind.Avenue,west,new V(-592,-864),new V(-592,-556));
                Add(RoadKind.Avenue,east,new V(-64,-904),new V(-64,-802));
                Add(RoadKind.Avenue,new V(924,320),new V(RegionMap.Limit,320));
                Add(RoadKind.Avenue,new V(-88,904),new V(-88,RegionMap.Limit));
                Add(RoadKind.Avenue,new V(-592,-864),new V(-592,-RegionMap.Limit));
                Add(RoadKind.Avenue,new V(-64,-904),new V(-64,-RegionMap.Limit));
                return;
            }
            Add(RoadKind.Boulevard,new V(170,-130),new V(550,-130));
            Add(RoadKind.Street,new V(270,-290),new V(270,30));
            Add(RoadKind.Avenue,new V(440,30),new V(440,-290));
            Add(RoadKind.Alley,new V(270,-224),new V(440,-224),new V(352,-262));
            Add(RoadKind.Boulevard,new V(550,-130),new V(RegionMap.Limit,-130));
            Add(RoadKind.Street,new V(270,30),new V(270,RegionMap.Limit));
            Add(RoadKind.Avenue,new V(440,30),new V(440,RegionMap.Limit));
        }
    }
}
