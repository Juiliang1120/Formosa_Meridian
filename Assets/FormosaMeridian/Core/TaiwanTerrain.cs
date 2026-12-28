using System;
using System.IO;

namespace FormosaMeridian.Foundation
{
    // TWD97 / TM2 zone 121. X east, Z north. The source contains terrain, not bathymetry.
    public sealed class TaiwanTerrain
    {
        public const int Pitch=20, Radius=4000;
        public readonly int East,North;
        public const float WaterLevel=.8f;
        public readonly CityMap Map;
        const int Side=2*Radius/Pitch+1;
        readonly float[] samples=new float[Side*Side];

        public TaiwanTerrain(byte[] bytes,CityMap map=CityMap.Keelung)
        {
            Map=map;
            if(map==CityMap.Touqian) { East=251480; North=2744820; }
            else if(map==CityMap.Keelung) { East=306200; North=2774600; }
            else if(map==CityMap.Tamsui) { East=301560; North=2773100; }
            else throw new ArgumentOutOfRangeException(nameof(map));
            if(bytes==null || bytes.Length!=16+samples.Length*4)
                throw new InvalidDataException("Incomplete Taiwan elevation grid.");
            using var reader=new BinaryReader(new MemoryStream(bytes,false));
            if(reader.ReadUInt32()!=0x30325754 || reader.ReadInt32()!=East ||
                reader.ReadInt32()!=North || reader.ReadInt32()!=Side)
                throw new InvalidDataException("Unexpected Taiwan grid registration.");
            for(int i=0;i<samples.Length;i++)
            {
                float h=reader.ReadSingle();
                if(!(h>=-100 && h<=4000)) throw new InvalidDataException("Invalid elevation.");
                samples[i]=h;
            }
        }

        // The renderer and bridge planner share y=0 for water. The Touqian
        // rises upstream, so use a local datum along its NW-SE valley. Keep
        // the original DTM untouched for TWD97 elevation readouts.
        // (station, lateral offset, reference level, channel half-width), metres.
        static readonly (float s,float n,float level,float width)[] River={
            (-5700,-1640,1,130),(-3800,-830,6,105),(-3100,-360,9,100),
            (-2300,-40,13,110),(-1850,115,16,104),(-1220,15,17,71),
            (-800,50,18,62),(-540,-18,20,64),(-330,10,24,111),
            (-130,40,25,83),(140,22,25.5f,53),(300,12,26,48),
            (530,42,27,98),(960,60,29,112),(1320,-64,32,121),
            (1870,0,34,100),(2480,25,37,110),(3100,310,43,116),
            (3600,510,45,120),(4400,340,50,140),(5700,100,56,150)
        };

        public float LocalHeight(float x,float z)
        {
            float h=Elevation(x,z);
            if(Map!=CityMap.Touqian) return h-WaterLevel;

            float s=.8f*x-.6f*z, n=.6f*x+.8f*z;
            int i=1;
            while(s>River[i].s) i++;
            var a=River[i-1]; var b=River[i];
            float t=(s-a.s)/(b.s-a.s);
            float offset=n-(a.n+(b.n-a.n)*t);
            float distance=Math.Abs(offset)-(a.width+(b.width-a.width)*t);
            float ground=h-(a.level+(b.level-a.level)*t);
            float bank=Math.Max(ground,1.4f);
            if(distance>=100) return bank;

            // The DTM does not resolve the shallow side channels. Model
            // tapered gravel bars off the main thread, clear of both bridges.
            float bed=distance*.076f+Math.Clamp(ground,-2,3)*.46f;
            bed=Math.Max(bed,Bar((s+56)/207,(offset-41)/18));
            bed=Math.Max(bed,Bar((s-850)/178,(offset+52)/23));
            bed=Math.Max(bed,Bar((s-1120)/65,(offset+49)/14));
            float blend=Math.Clamp(distance/100,0,1);
            return bed+(bank-bed)*blend*blend*(3-2*blend);
        }

        static float Bar(float along,float across) => 1.2f*(1-along*along-across*across);

        public float Elevation(float x,float z)
        {
            if(Math.Abs(x)>Radius || Math.Abs(z)>Radius) throw new ArgumentOutOfRangeException();
            float u=(x+Radius)/Pitch, v=(z+Radius)/Pitch;
            int i=Math.Min((int)u,Side-2), j=Math.Min((int)v,Side-2);
            int k=j*Side+i;
            u-=i; v-=j;
            float south=samples[k]*(1-u)+samples[k+1]*u;
            float north=samples[k+Side]*(1-u)+samples[k+Side+1]*u;
            return south*(1-v)+north*v;
        }
    }
}
