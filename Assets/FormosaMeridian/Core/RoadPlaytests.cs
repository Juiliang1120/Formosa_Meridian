#if UNITY_EDITOR || DEVELOPMENT_BUILD || FORMOSA_MERIDIAN_TEST_TOOLS
using System;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    // Each case has its own stream. Running case 27 alone must give the same
    // inputs as running 1..27, even if case 26 failed half way through.
    public sealed class RoadPlaytests
    {
        static readonly string[] Families={
            "Touqian-fifth", "alley-fifth", "radial", "chain", "rejections",
            "river", "Taipei-fifth", "freehand"
        };
        public static int BatchSize => Families.Length;
        public static int NewSeed() => BitConverter.ToInt32(Guid.NewGuid().ToByteArray(),0)&int.MaxValue;
        public readonly int Seed;
        readonly CityAtlas atlas;
        readonly RoadGeometry[] meshes=new RoadGeometry[3];
        public RoadTrace Trace { get; private set; }
        public string Name { get; private set; }
        public int Builds { get; private set; }
        public int Rejections { get; private set; }
        public int Anchors { get; private set; }
        public int HandleRetries { get; private set; }
        public string Result => $"{Builds} built, {Rejections} rejected, {Anchors} returned to start, {HandleRetries} handle retries";
        uint state;
        RoadDrawing tool;
        RoadTestSheet sheet;
        RoadNetwork Net => tool.Network;
        float radius;

        public RoadPlaytests(int seed,Func<string,byte[]> load)
        {
            Seed=seed;
            atlas=new CityAtlas(load);
        }

        // Use integer mixing rather than relying on the host's System.Random version.
        uint Next()
        {
            unchecked
            {
                uint n=state+=0x9e3779b9u;
                n=(n^(n>>16))*0x7feb352d;
                n=(n^(n>>15))*0x846ca68b;
                return n^(n>>16);
            }
        }
        int Pick(int count) => (int)(Next()%(uint)count);
        bool Coin() => (Next()&1)!=0;
        int Between(int low,int high) => low+Pick(high-low+1);
        V Offset(int range) => new V(Between(-range,range),Between(-range,range));
        static V Unit(float degrees)
        {
            float a=degrees*(MathF.PI/180);
            return new V(MathF.Cos(a),MathF.Sin(a));
        }
        static void Require(bool ok,string reason)
        {
            if(!ok) throw new InvalidOperationException(reason);
        }

        public void Run(int number,RoadTestSheet output=null)
        {
            if(number<1) throw new ArgumentOutOfRangeException(nameof(number));
            int family=(number-1)%BatchSize;
            state=unchecked((uint)Seed^(uint)number*0x85ebca6bu);
            Name=Families[family];
            Builds=Rejections=Anchors=HandleRetries=0;
            Trace=null;
            var id=family==6 ? (Coin() ? CityMap.Tamsui : CityMap.Keelung) :
                family==7 ? (CityMap)Pick(3) : CityMap.Touqian;
            tool=null;
            output?.Begin(Seed);
            sheet=output;
            bool passed=false;
            try
            {
                Execute(family,id);
                passed=true;
            }
            finally
            {
                sheet=null;
                output?.Complete(number,id,tool?.Network,passed);
            }
        }

        void Execute(int family,CityMap id)
        {
            bool traffic=family==0 || family>=6;
            var map=atlas.Terrain(id);
            tool=RoadTrace.Open(map,id,traffic);
            Trace=tool.Trace=new RoadTrace(id,traffic);
            if(sheet!=null) foreach(var road in Net.Paths) sheet.Stroke(road,null);
            radius=Between(14,70)/10f;
            tool.Command("road");
            switch(family)
            {
                case 0: Fifth(); break;
                case 1: Alley(); break;
                case 2: Radial(); break;
                case 3: Chain(); break;
                case 4: Rejected(); break;
                case 5: River(); break;
                case 6: Taipei(); break;
                case 7: Freehand(); break;
            }
            var mesh=meshes[(int)id]??=new RoadGeometry(map);
            mesh.Render(Net,false);
            Require(mesh.Indices.Count>0 && mesh.Indices.Count%3==0,"Missing road triangles");
            foreach(int i in mesh.Indices) Require((uint)i<mesh.Vertices.Count,"Invalid road triangle");
            foreach(var v in mesh.Vertices)
                Require(float.IsFinite(v.Y+v.Point.X+v.Point.Y),"Non-finite road vertex");
            int degree=0,signals=0;
            foreach(var node in Net.Nodes)
            {
                degree+=node.Degree;
                if(node.HasSignals) signals+=node.Degree;
            }
            Require(degree==2*Net.Edges.Count,"Road degree mismatch");
            var flow=new TrafficSimulation(Net);
            Require(flow.SignalCount==signals,"Signal count mismatch");
            if(traffic)
            {
                flow.SetDemand((TrafficDemand)Between(1,3));
                for(int i=0;i<180;i++) flow.Step();
                Require(flow.Count>0,"No traffic after editing");
            }
        }

        void Kind(RoadKind kind) => tool.Command("road"+(int)kind);
        void Click(V p) => tool.PointAt(p,radius,true);
        void Start(V p,RoadKind kind,V? handle=null)
        {
            tool.Cancel();
            Kind(kind);
            tool.Command(handle.HasValue ? "curve" : "straight");
            Click(p);
            Require(tool.Drawing,"Start rejected: "+tool.Error);
            if(handle.HasValue)
            {
                Click(handle.Value);
                Require(!tool.NeedsHandle,"Control point rejected: "+tool.Error);
            }
        }

        void Finish(V end,RoadError? expected=RoadError.None)
        {
            int revision=Net.Revision,funds=Net.Funds,edges=Net.Edges.Count;
            tool.PointAt(end,radius,false);
            RoadError preview=tool.Error;
            int quote=tool.Preview.Cost;
            Require(Net.Revision==revision && Net.Funds==funds,"Preview mutated network");
            if(tool.AtStart)
            {
                // An exploratory endpoint may be inside the same enlarged
                // junction. A second click there must leave the anchor intact.
                Require(!expected.HasValue && tool.Snapped,"Unexpected return to the starting point");
                Click(end);
                Require(tool.AtStart && tool.Drawing && tool.Error==RoadError.None &&
                    Net.Funds==funds && Net.Revision==revision && Net.Edges.Count==edges,
                    "Re-clicking a junction changed the drawing");
                Anchors++;
                return;
            }
            sheet?.Stroke(tool.Preview,preview);
            Click(end);
            Require(tool.Error==preview,"Click disagreed with preview");
            if(expected.HasValue && preview!=expected.Value)
                throw new InvalidOperationException($"Expected {expected.Value}, got {preview} at {end}");
            if(preview==RoadError.None)
            {
                Require(Net.Revision==revision+1 && Net.Funds==funds-quote,"Build or quote mismatch");
                Builds++;
            }
            else
            {
                Require(Net.Revision==revision && Net.Funds==funds && Net.Edges.Count==edges,
                    "Rejected edit mutated network");
                Rejections++;
            }
        }

        void Link(V a,V b,RoadKind kind,V? handle=null)
        {
            if(Coin()) (a,b)=(b,a);
            Start(a,kind,handle);
            Finish(b);
        }

        void CheckHistory()
        {
            int funds=Net.Funds,edges=Net.Edges.Count,revision=Net.Revision,rings=Net.RoundaboutCount;
            tool.Command("undo");
            Require(Net.CanRedo && Net.Revision==revision+1,"Undo failed");
            tool.Command("redo");
            Require(Net.Revision==revision+2 && Net.Funds==funds && Net.Edges.Count==edges &&
                Net.RoundaboutCount==rings,"Redo did not restore the edit");
        }

        void Circle(V centre,int arms)
        {
            int edges=Net.Edges.Count,funds=Net.Funds;
            var node=Net.JunctionNear(centre,1);
            Require(node?.Degree==arms && node.HasSignals,"Missing signalised junction");
            tool.Command("roundabout");
            Click(centre+Offset(3));
            Require(node.CircleLanes==2 && !node.HasSignals && Net.RoundaboutCount==1,
                "Expected an unsignalised two-lane circle");
            CheckHistory();
            tool.Command("demo");
            Click(centre+Unit(Pick(360))*node.CircleRadius*.8f);
            Require(Net.Edges.Count==edges && Net.Funds==funds && node.HasSignals &&
                Net.RoundaboutCount==0,"Demolition changed an approach or left the island");
            tool.Command("undo");
            Require(Net.RoundaboutCount==1 && !node.HasSignals,"Undo lost the roundabout");
        }

        // Also used by the Mac screenshot review, through the live RoadTool.
        public void ReviewFifth(RoadDrawing drawing)
        {
            if(!drawing.Active || drawing.Drawing || drawing.Circles || drawing.Demolish || drawing.Upgrading)
                throw new InvalidOperationException("Start the fifth-arm review from the idle road tool");
            tool=drawing;
            state=unchecked((uint)Seed^0x85ebca6bu);
            radius=Between(14,70)/10f;
            Fifth();
        }

        void Fifth()
        {
            var centre=TrafficExample.TouqianEast;
            var end=centre+new V(Between(215,270),Between(37,67));
            var bend=V.Lerp(centre,end,.5f)+Offset(4);
            if(tool.Angle) tool.Command("angle");
            Link(centre+Offset(6),end,Coin()?RoadKind.Avenue:RoadKind.Street,Coin() ? bend : (V?)null);
            Require(Net.JunctionNear(centre,1)?.Degree==5,"Fifth arm missed the junction");
            CheckHistory();
            Circle(centre,5);
        }

        void Alley()
        {
            V c=new V(590,620)+Offset(130);
            float a=Pick(360);
            V x=Unit(a)*Between(102,136),z=Unit(a+90)*Between(59,95);
            tool.Command("angle");
            Link(c-x,c+x,RoadKind.Avenue);
            Link(c-z,c+z,RoadKind.Alley);
            Require(Net.JunctionNear(c,1)?.Degree==4,"Crossing did not split both roads");
            V end=c+Between(80,128)*Unit(a+90+(Coin()?1:-1)*Between(31,50));
            radius=Between(12,26)/10f;
            Link(c+Offset(5),end,RoadKind.Alley);
            Require(Net.JunctionNear(c,1)?.Degree==5 && Net.Edges.Count==5,"Fifth alley missed");
            CheckHistory();
        }

        void Radial()
        {
            V c=new V(560,660)+Offset(92);
            int n=Between(5,8),a=Pick(360);
            tool.Command("angle");
            // Shuffle the construction order as well as the physical angles.
            var order=new int[n];
            for(int i=0;i<n;i++)
            {
                int j=Pick(i+1);
                order[i]=order[j]; order[j]=i;
            }
            foreach(int i in order)
            {
                var end=c+Unit(a+360f*i/n+Between(-2,2))*Between(140,196);
                Link(c,end,Coin() ? RoadKind.Avenue : RoadKind.Street);
                if(Builds!=3) continue;
                // Test the intermediate fork without consuming another random
                // draw or changing the remaining arms of a recorded seed.
                tool.Command("roundabout");
                tool.PointAt(c,radius,false);
                float preview=tool.CircleSize;
                Click(c);
                Require(preview>0 && Net.RoundaboutAt(c)?.CircleRadius==preview,
                    "Three-way roundabout disagreed with its preview");
                tool.Command("undo");
                Require(Net.RoundaboutCount==0 && Net.Edges.Count==3,"Undo changed the fork");
            }
            Circle(c,n);
        }

        void Chain()
        {
            V c=new V(560,600)+Offset(92);
            int sign=Coin()?1:-1;
            if(Coin()) tool.Command("grid");
            for(int i=Pick(5);i>0;i--) tool.Command("raise");
            V first=c-new V(sign*Between(142,191),0);
            Start(first,RoadKind.Street);
            Finish(c);
            tool.Command("curve");
            Click(c+new V(sign*68,0));
            tool.Command("escape");
            Require(tool.NeedsHandle,"Escape lost chain anchor");
            Click(c+new V(sign*Between(62,87),0));
            Finish(c+new V(sign*151,Between(39,79)));
            tool.Cancel();
            Kind(Coin()?RoadKind.Boulevard:RoadKind.Avenue);
            tool.Command("upgrade");
            V mid=Net.Paths[0].At(Net.Paths[0].Length*.5f);
            tool.PointAt(mid,radius,false);
            int before=Net.Funds,cost=tool.Difference;
            Require(tool.HasTarget && cost>0 && tool.Error==RoadError.None,"No upgrade quote");
            Click(mid);
            Require(Net.Funds==before-cost && Net.Edges.Count==2,"Upgrade price or topology");
            CheckHistory();
            tool.Command("demo");
            Click(mid);
            Require(Net.Edges.Count==1,"Segment removal failed");
            CheckHistory();
        }

        void Rejected()
        {
            V c=new V(560,620)+Offset(133);
            V d=V.UnitX*Between(70,143);
            if(Coin()) d=-d;
            tool.Command("snap");
            tool.Command("angle");
            var kind=(RoadKind)Pick(4);
            Start(c-d,kind); Finish(c+d);
            Start(c+d,kind); Finish(c-d,RoadError.Conflict);
            Start(c+V.UnitY*40,kind); Finish(c+V.UnitY*Between(42,46),RoadError.Short);
            Start(c+V.UnitY*90,kind,c+V.UnitY*108); Finish(c+V.UnitY*50,RoadError.Bend);
            tool.Command("raise");
            Start(c-V.UnitY*110,kind); Finish(c+V.UnitY*110,RoadError.Level);
            Start(c+V.UnitY*120,kind); Finish(new V(RegionMap.Limit+Between(1,15),c.Y+120),RoadError.Bounds);
            CheckHistory();
        }

        void River()
        {
            var along=new V(.8f,-.6f);
            var across=new V(.6f,.8f);
            V c=along*Between(-140,140);
            V a=c-across*Between(305,440),b=c+across*Between(310,436);
            var handle=V.Lerp(a,b,Between(8,91)*.01f)+along*(Between(-9,9)*.1f);
            var kind=(RoadKind)Pick(4);
            if(Coin()) (a,b)=(b,a);
            // A sub-metre bow must give the same result as the straight chord,
            // even where the levee exceeds the grade limit on the real survey.
            var chord=new RoadPath();
            chord.Trace(a,null,b,kind,0);
            RoadError reference=Net.Check(chord);
            Require(reference==RoadError.None || reference==RoadError.Grade,"Unexpected river chord: "+reference);
            Start(a,kind,handle);
            Finish(b,reference);
            if(reference==RoadError.None)
                Require(Net.HasBridges && Net.Paths[0].Cost==chord.Cost,"Near-straight bridge cost mismatch");
            // The surveyed east corridor is a separate mandatory positive control.
            var south=new V(104,-578);
            var north=TrafficExample.TouqianEast;
            Link(south,north,RoadKind.Avenue,V.Lerp(south,north,Between(2,98)*.01f)+along*.5f);
            Require(Net.HasBridges && Net.Paths[Net.Paths.Count-1].BridgeMetres>0,"River crossing has no bridge");
            CheckHistory();
        }

        void Taipei()
        {
            var c=new V(440,-130);
            tool.Command("angle");
            Link(c+Offset(5),c+new V(Between(74,96),Between(81,106)),RoadKind.Street);
            Require(Net.JunctionNear(c,1)?.Degree==5,"Taipei fifth arm missed");
            CheckHistory();
        }

        void FreehandHandle(V a,V b)
        {
            var start=tool.ResolvedPoint;
            var handle=V.Lerp(a,b,.5f)+Offset(12);
            var point=tool.Grid ? RoadNetwork.Grid(handle) : handle;
            float distance=V.Distance(start,point);
            int revision=Net.Revision,funds=Net.Funds;
            tool.PointAt(handle,radius,false);
            RoadError expected=distance>=.05f && distance<4 ? RoadError.Short : RoadError.None;
            Require(tool.Error==expected && tool.AtStart==(distance<.05f),"Incorrect handle preview");
            Click(handle);
            Require(tool.Error==expected && tool.NeedsHandle==(distance<4),"Incorrect handle rejection");
            if(distance<4)
            {
                // A grid cell can pull a near-start handle onto the anchor. A
                // second, more distant click must still control the same curve.
                Click(V.Lerp(a,b,.65f));
                HandleRetries++;
            }
            Require(tool.Drawing && !tool.NeedsHandle && tool.Error==RoadError.None &&
                Net.Revision==revision && Net.Funds==funds,"Handle changed the road network or lost its anchor");
        }

        void Freehand()
        {
            // An exploratory path may legitimately fail. Always require quote /
            // commit parity and isolation, alongside the positive and negative cases.
            for(int i=0;i<12;i++)
            {
                if(Coin()) tool.Command("angle");
                if(Coin()) tool.Command("grid");
                if(Coin()) tool.Command("snap");
                var a=Net.Nodes[Pick(Net.Nodes.Count)].Point;
                var b=a+Unit(Pick(360))*Between(41,217);
                tool.Cancel();
                Kind((RoadKind)Pick(4));
                tool.Command(Coin() ? "curve" : "straight");
                Click(a);
                Require(tool.Drawing,"Existing endpoint rejected");
                if(tool.NeedsHandle) FreehandHandle(a,b);
                Finish(b,null);
                if(Coin() && Net.Revision>0) CheckHistory();
            }
        }
    }
}
#endif
