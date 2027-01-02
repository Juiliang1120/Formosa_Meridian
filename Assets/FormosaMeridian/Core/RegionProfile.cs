using System;

namespace FormosaMeridian.Foundation
{
    // Initial conditions only. Never open a city or inspect the player's edits.
    public readonly struct RegionProfile
    {
        public int East { get; }
        public int North { get; }
        public int BridgeCount { get; }
        public int EntranceCount { get; }
        public int Funds { get; }
        public float WaterPercent { get; }
        public float GentlePercent { get; }

        public RegionProfile(RegionMap terrain)
        {
            if(terrain==null) throw new ArgumentNullException(nameof(terrain));
            var survey=terrain.Survey ?? throw new ArgumentException("Expected a surveyed region.",nameof(terrain));
            East=survey.East;
            North=survey.North;

            var roads=CityRun.InitialRoads(survey.Map,terrain);
            Funds=roads.Funds;
            BridgeCount=0;
            foreach(var path in roads.Paths) BridgeCount+=path.Bridges.Count;
            EntranceCount=0;
            foreach(var group in new TrafficRoutes(roads).TripStops(roads)) EntranceCount+=group.Entrances.Length;

            // Horizontal area of the two equal-sized triangles in each playable
            // cell. A dry grade <=10% estimates gentle terrain, not buildability.
            const int limit=RegionMap.Limit, pitch=RegionMap.Pitch, side=2*limit/pitch;
            double water=0,gentle=0;
            for(int z=-limit;z<limit;z+=pitch)
            for(int x=-limit;x<limit;x+=pitch)
            {
                float east=terrain.NaturalHeight(x+pitch,z),north=terrain.NaturalHeight(x,z+pitch);
                Measure(terrain.NaturalHeight(x,z),east,north);
                Measure(terrain.NaturalHeight(x+pitch,z+pitch),north,east);
            }
            WaterPercent=(float)(100*water/(2*side*side));
            GentlePercent=(float)(100*gentle/(2*side*side));

            void Measure(float corner,float a,float b)
            {
                float wet=WetFraction(corner,a,b);
                water+=wet;
                float dx=a-corner,dz=b-corner;
                const float rise=.1f*pitch;
                if(dx*dx+dz*dz<=rise*rise) gentle+=1-wet;
            }
        }

        // At a shoreline the isolated corner's area fraction is the product
        // of the distances to the waterline along its two edges (in [0,1]).
        static float WetFraction(float a,float b,float c)
        {
            if(a>b) (a,b)=(b,a);
            if(b>c) (b,c)=(c,b);
            if(a>b) (a,b)=(b,a);
            if(c<=0) return 1;
            if(a>=0) return 0;
            return b>=0 ? a*a/((b-a)*(c-a)) : 1-c*c/((c-a)*(c-b));
        }
    }
}
