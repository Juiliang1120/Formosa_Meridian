#if UNITY_EDITOR || DEVELOPMENT_BUILD || FORMOSA_MERIDIAN_TEST_TOOLS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public partial class RoadDrawing
    {
        internal V ResolvedPoint => current;
        public RoadTrace Trace { get; set; }
        partial void RecordCommand(string id) => Trace?.Command(id,this);
        partial void TracePoint(V raw,float tolerance,bool click,Func<V,int,float> pixels,ref bool handled)
        {
            var trace=Trace;
            if(trace==null || trace.Full || trace.Fault!=null) return;
            handled=true;
            trace.Begin(raw,tolerance,click,ref pixels);
            try { Resolve(raw,tolerance,click,pixels); }
            catch(Exception error)
            {
                // Keep the input that triggered the exception and propagate it.
                trace.End(this,current,error.GetType().Name);
                throw;
            }
            trace.End(this,current);
        }
    }

    // Record terrain hits before snapping, not frame-by-frame mouse positions.
    // The screen-distance callback is camera-dependent. Preserve just its answers
    // so the same pointer checks can run without a camera or a Unity licence.
    public sealed class RoadTrace
    {
        const string Version="FM-road-v1";
        const int Limit=16384;
        const string Columns="action\tx\tz\tradius\tpixels\tresolvedX\tresolvedZ\tkind\tlevel\terror\trevision\tfunds\tedges\tcircles\tstate";
        static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
        static string F(float n) => n.ToString("G9",Invariant);
        readonly CityMap city;
        readonly bool traffic;
        readonly List<Entry> entries=new List<Entry>();
        readonly Func<V,int,float> measure;
        Func<V,int,float> project;
        Entry input,hover,rejected;
        public bool Full { get; private set; }
        public string Fault { get; private set; }
        public int Count => entries.Count+(hover.Action==null ? 0 : 1)+(rejected.Action==null ? 0 : 1);

        [Flags]
        enum DrawingState { Idle=0, Active=1, Drawing=2, NeedsHandle=4, AtStart=8, Snapped=16, Target=32, Junction=64 }

        struct Entry
        {
            public string Action;
            public V Raw,Resolved;
            public float Radius;
            public int Distances;
            public float P0,P1,P2,P3;
            public RoadKind Kind;
            public RoadError Error;
            public DrawingState State;
            public int Level,Revision,Funds,Edges,Circles;

            public void Observe(RoadDrawing tool)
            {
                var net=tool.Network;
                Kind=tool.Kind; Level=tool.Level; Error=tool.Error;
                Revision=net.Revision; Funds=net.Funds;
                Edges=net.Edges.Count; Circles=net.RoundaboutCount;
                State=(tool.Active ? DrawingState.Active : 0) | (tool.Drawing ? DrawingState.Drawing : 0)
                    | (tool.NeedsHandle ? DrawingState.NeedsHandle : 0) | (tool.AtStart ? DrawingState.AtStart : 0)
                    | (tool.Snapped ? DrawingState.Snapped : 0) | (tool.HasTarget ? DrawingState.Target : 0)
                    | (tool.Junction!=null ? DrawingState.Junction : 0);
            }

            public string Outcome() => FormattableString.Invariant(
                $"{Kind}\t{Level}\t{Error}\t{Revision}\t{Funds}\t{Edges}\t{Circles}\t{State}");

            public void Write(TextWriter writer)
            {
                string distances=Distances<0 ? "-" : string.Join(",",Array.ConvertAll(
                    new[]{P0,P1,P2,P3},F),0,Distances);
                writer.WriteLine(string.Join("\t",Action,F(Raw.X),F(Raw.Y),F(Radius),
                    distances,F(Resolved.X),F(Resolved.Y),Outcome()));
            }
        }

        public RoadTrace(CityMap city,bool traffic)
        {
            this.city=city;
            this.traffic=traffic;
            measure=Measure;
        }

        float Measure(V point,int level)
        {
            float value=project(point,level);
            switch(input.Distances++)
            {
                case 0: input.P0=value; break;
                case 1: input.P1=value; break;
                case 2: input.P2=value; break;
                case 3: input.P3=value; break;
                default: Full=true; break;
            }
            return value;
        }

        internal void Begin(V raw,float radius,bool click,ref Func<V,int,float> pixels)
        {
            input=new Entry { Action=click ? "click" : "preview", Raw=raw, Radius=radius,
                Distances=pixels==null ? -1 : 0 };
            project=pixels;
            if(project!=null) pixels=measure;
        }

        internal void End(RoadDrawing tool,V resolved,string fault=null)
        {
            project=null;
            if(Full) return;
            input.Resolved=tool.Demolish || tool.Upgrading || tool.Circles ? input.Raw : resolved;
            input.Observe(tool);
            if(input.Action!="preview" || fault!=null)
            {
                Append(input);
                Fault=fault;
                return;
            }
            // Moving to the export button can turn a red ghost green. Keep
            // the last rejected position as well as the final hover.
            if(input.Error!=RoadError.None) rejected=default;
            else if(hover.Error!=RoadError.None) rejected=hover;
            hover=input;
            if(Count>Limit) { hover=default; Full=true; }
        }

        internal void Command(string id,RoadDrawing tool)
        {
            var entry=new Entry { Action=id, Distances=-1 };
            entry.Observe(tool);
            Append(entry);
        }

        void Append(Entry entry)
        {
            if(Full || Fault!=null) return;
            if(Count>=Limit) { Full=true; return; }
            if(rejected.Action!=null) { entries.Add(rejected); rejected=default; }
            if(hover.Action!=null) { entries.Add(hover); hover=default; }
            entries.Add(entry);
        }

        // The city survives map changes, but a fresh drawing tool is mounted.
        public void Resume(RoadDrawing tool) => Command("mount",tool);

        public void Write(TextWriter writer)
        {
            writer.WriteLine($"{Version}\t{city}\t{(traffic ? "traffic" : "roads")}");
            writer.WriteLine(Columns);
            foreach(var entry in entries) entry.Write(writer);
            if(rejected.Action!=null) rejected.Write(writer);
            if(hover.Action!=null) hover.Write(writer);
            if(Full) writer.WriteLine("TRUNCATED");
            else if(Fault!=null) writer.WriteLine("fault\t"+Fault);
            else writer.WriteLine("end\t"+Count.ToString(Invariant));
        }

        internal static RoadDrawing Open(RegionMap map,CityMap city,bool traffic)
        {
            var net=traffic ? new CityRun(city,map).Roads : null;
            var tool=new RoadDrawing(map,net);
            map.Grade(tool.Network,true);
            return tool;
        }

        public static int Replay(TextReader reader,Func<string,byte[]> load,TextWriter log=null)
        {
            string[] header=(reader.ReadLine()??"").Split('\t');
            if(header.Length!=3 || header[0]!=Version || !Enum.TryParse(header[1],out CityMap city)
                || !Enum.IsDefined(typeof(CityMap),city) || header[1]!=city.ToString()
                || (header[2]!="traffic" && header[2]!="roads") || reader.ReadLine()!=Columns)
                throw new InvalidDataException("Unknown road trace format");
            var map=new CityAtlas(load).Terrain(city);
            bool traffic=header[2]=="traffic";
            var tool=Open(map,city,traffic);
            int step=0;
            string line;
            while((line=reader.ReadLine())!=null)
            {
                if(line.StartsWith("end\t",StringComparison.Ordinal))
                {
                    if(line!="end\t"+step.ToString(Invariant) || reader.ReadLine()!=null)
                        throw new InvalidDataException($"Unexpected trace end after {step} inputs");
                    return step;
                }
                if(line.StartsWith("fault\t",StringComparison.Ordinal))
                    throw new InvalidDataException($"Road trace step {step} threw {line.Substring(6)} in the Player");
                step++;
                try
                {
                    if(step>Limit || line=="TRUNCATED") throw new InvalidDataException("Incomplete road trace");
                    var cells=line.Split('\t');
                    if(cells.Length!=15) throw new InvalidDataException("Invalid column count");
                    string action=cells[0];
                    if(action=="click" || action=="preview")
                    {
                        var raw=new V(Number(cells[1]),Number(cells[2]));
                        float radius=Number(cells[3]);
                        if(!tool.Active || Math.Max(Math.Abs(raw.X),Math.Abs(raw.Y))>RegionMap.Half ||
                            radius<0 || radius>RegionMap.Limit) throw new InvalidDataException("Invalid hit");
                        string[] distances=cells[4].Length==0 || cells[4]=="-" ?
                            Array.Empty<string>() : cells[4].Split(',');
                        int index=0;
                        float Pixels(V point,int level) => index<distances.Length ? Number(distances[index++]) :
                            throw new InvalidOperationException("Extra pointer check");
                        tool.PointAt(raw,radius,action=="click",cells[4]=="-" ? null : Pixels);
                        if(index!=distances.Length) throw new InvalidOperationException("Missing pointer check");
                        var expected=new V(Number(cells[5]),Number(cells[6]));
                        if(!tool.Circles && !tool.Demolish && !tool.Upgrading &&
                            V.DistanceSquared(expected,tool.ResolvedPoint)>.0001f)
                            throw new InvalidOperationException($"Snap expected {expected}, got {tool.ResolvedPoint}");
                    }
                    else if(action=="mount" && traffic)
                    {
                        map.Grade(tool.Network,true);
                        tool=new RoadDrawing(map,tool.Network);
                    }
                    else if(action=="cancel") tool.Cancel();
                    else if(!tool.Command(action)) throw new InvalidDataException("Unknown tool command");
                    var result=new Entry();
                    result.Observe(tool);
                    string reference=string.Join("\t",cells,7,8);
                    if(result.Outcome()!=reference)
                        throw new InvalidOperationException($"Expected {reference}, got {result.Outcome()}");
                    if(log!=null)
                    {
                        string point=action=="click" || action=="preview"
                            ? $" ({cells[1]}, {cells[2]}) → ({cells[5]}, {cells[6]})" : "";
                        log.WriteLine($"{step} {action}{point} · {result.Kind} {result.Error} · {result.Edges} edges · {result.Funds}");
                    }
                }
                catch(Exception e)
                {
                    throw new InvalidDataException($"Road trace step {step}: {e.Message}",e);
                }
            }
            throw new InvalidDataException($"Incomplete road trace after {step} inputs");
        }

        static float Number(string text)
        {
            if(!float.TryParse(text,NumberStyles.Float,Invariant,out float value) || !float.IsFinite(value))
                throw new InvalidDataException("Invalid coordinate or distance");
            return value;
        }
    }
}
#endif
