using System;
using System.Collections.Generic;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    public enum RoadKind { Alley, Street, Avenue, Boulevard }
    public enum RoadError { None, Short, Bounds, Water, Grade, Bend, Conflict, Level, Funds, SameKind, Junction, Approach, BridgeJunction }
    public readonly struct RoadSpec
    {
        public readonly int Width, Lanes, Speed, PerMetre;
        RoadSpec(int width, int lanes, int speed, int cost)
        { Width = width; Lanes = lanes; Speed = speed; PerMetre = cost; }

        static readonly RoadSpec[] Catalog = {
            new RoadSpec(8,2,20,4), new RoadSpec(16,2,40,8),
            new RoadSpec(24,4,50,14), new RoadSpec(32,4,50,22)
        };
        public static RoadSpec Get(RoadKind kind) => Catalog[(int)kind];
        internal const float Curb=.74f, EdgeStripe=Curb*.91f;
        internal static float Divider(RoadKind kind) => kind==RoadKind.Boulevard ? .44f : .37f;
    }

    // A curve and its length table are sampled once. Drawing, snap and topology
    // all use the same centreline, including the endpoints of split sections.
    public sealed class RoadPath
    {
        public RoadKind Kind { get; private set; }
        public RoadSpec Spec => RoadSpec.Get(Kind);
        public int Level { get; private set; }
        public readonly List<V> Points = new List<V>();
        public readonly List<float> Metres = new List<float>();
        public float Length => Metres.Count==0 ? 0 : Metres[Metres.Count-1];
        internal readonly List<BridgeSpan> Spans=new List<BridgeSpan>();
        public IReadOnlyList<BridgeSpan> Bridges => Spans;
        public float BridgeMetres => BridgeLength(0,Length);
        public int Cost => (int)Math.Ceiling((Length+2*BridgeMetres)*Spec.PerMetre);
        internal float BridgeLength(float a,float b)
        {
            float length=0;
            foreach(var span in Spans)
                length+=Math.Max(0,Math.Min(b,span.End)-Math.Max(a,span.Start));
            return length;
        }

        public DeckSample DeckAt(float station)
        {
            foreach(var span in Spans)
                if(station>=span.Start && station<=span.End) return span.Sample(station);
            return default;
        }
        public V Min { get; private set; }
        public V Max { get; private set; }

        public void Trace(V a, V? handle, V b, RoadKind kind, int level)
        {
            Points.Clear(); Metres.Clear(); Spans.Clear();
            Min = Max = a; Kind = kind; Level = level;
            V c = handle ?? (a+b)*.5f;
            // An on-chord handle only changes parameter speed. Snap a sub-half-metre
            // deviation to a line, but never flatten a handle folded past an endpoint.
            if(handle.HasValue)
            {
                V chord=b-a;
                float len=chord.Length();
                if(len>0)
                {
                    V unit=chord/len;
                    float along=V.Dot(c-a,unit);
                    float remaining=V.Dot(b-c,unit);
                    float offset=Math.Abs(unit.X*(c.Y-a.Y)-unit.Y*(c.X-a.X));
                    if(along>=0 && remaining>=0)
                    {
                        if(offset<=1) handle=null;
                        else if(offset<=Math.Min(along,remaining)*.268f)
                        {
                            // Within 15 degrees, keep the bow but ease short handles
                            // along the chord. Endpoint radius = 2|c-a|³/(len*offset).
                            float reach=Math.Min(len*.5f,MathF.Pow(len*offset*Spec.Width*.33f,1f/3));
                            if(along<reach) c+=unit*(reach-along);
                            else if(remaining<reach) c-=unit*(reach-remaining);
                        }
                    }
                }
            }
            int steps = handle.HasValue ?
                Math.Clamp((int)Math.Ceiling(Math.Max(V.Distance(a,c),V.Distance(c,b))),2,4096) :
                Math.Clamp((int)Math.Ceiling(V.Distance(a,b)/2),1,2048);
            Points.Add(a); Metres.Add(0);
            for (int i=1; i<=steps; i++)
            {
                float t = i/(float)steps;
                V p = handle.HasValue ? V.Lerp(V.Lerp(a,c,t),V.Lerp(c,b,t),t) : V.Lerp(a,b,t);
                // Weighted interpolation can move a constant coordinate by one ULP.
                // Preserve exact axis alignment so the full width fits at the boundary.
                if(!handle.HasValue)
                {
                    if(a.X==b.X) p.X=a.X;
                    if(a.Y==b.Y) p.Y=a.Y;
                }
                float d = V.Distance(p,Points[Points.Count-1]);
                if (d < .0001f) continue;
                Metres.Add(handle.HasValue ? Length+d : V.Distance(a,b)*t); Points.Add(p);
                Min = V.Min(Min,p); Max = V.Max(Max,p);
            }
        }

        public V At(float distance)
        {
            int k = Metres.BinarySearch(distance);
            if (k>=0) return Points[k];
            k = ~k;
            if (k==0 || k==Points.Count) return k==0 ? Points[0] : Points[k-1];
            return V.Lerp(Points[k-1],Points[k],(distance-Metres[k-1])/(Metres[k]-Metres[k-1]));
        }

        public V Tangent(float d) => V.Normalize(At(d+.5f)-At(d-.5f));

        // Retain the exact sampled polyline, including fractional cuts through curves.
        public RoadPath Slice(float start,float end,RoadKind kind)
        {
            var r=new RoadPath { Kind=kind, Level=Level };
            r.Min=r.Max=At(start);
            r.Points.Add(r.Min); r.Metres.Add(0);
            for(int i=1;i<Points.Count && Metres[i]<end-.0001f;i++)
                if(Metres[i]>start+.0001f) Append(Points[i],Metres[i]-start);
            Append(At(end),end-start);
            foreach(var span in Spans)
                if(span.Start<end && span.End>start) r.Spans.Add(span.Shift(-start));
            return r;
            void Append(V point,float distance)
            {
                r.Points.Add(point); r.Metres.Add(distance);
                r.Min=V.Min(r.Min,point); r.Max=V.Max(r.Max,point);
            }
        }

        internal RoadPath Copy()
        {
            var r = new RoadPath { Kind=Kind, Level=Level, Min=Min, Max=Max };
            r.Points.AddRange(Points); r.Metres.AddRange(Metres); r.Spans.AddRange(Spans);
            return r;
        }
    }

    public sealed class RoadNode
    {
        public readonly V Point;
        public readonly int Level;
        public float CircleRadius { get; internal set; }
        // Multi-arm circles trim every ribbon at the same station. Keep the
        // original trims on the edges for instant restoration and undo.
        public float CircleSetback { get; internal set; }
        // CircleRadius is the outer lane centre. Keep a usable island even on a T.
        public const float RingSpacing=4;
        internal float OuterCurb => CircleRadius+(CircleSetback>0 ? 3.4f : 2.25f);
        public static int RingCount(float radius) => radius>=10 ? 2 : radius>0 ? 1 : 0;
        public int CircleLanes => RingCount(CircleRadius);
        public float InnerRadius => CircleLanes==2 ? CircleRadius-RingSpacing : CircleRadius;
        internal bool Seamless { get; set; }
        public bool HasStopSign { get; internal set; }
        public bool HasSignals => Degree>=3 && CircleRadius==0 && !HasStopSign;
        public int Degree { get; internal set; }
        public float Radius { get; internal set; }
        internal RoadNode(V point, int level) { Point=point; Level=level; }
    }

    public readonly struct RoadEdge
    {
        public readonly RoadNode From, To;
        public readonly RoadPath Path;
        public readonly float Start, End;
        readonly float startTrim,endTrim;
        internal float BaseTrim(RoadNode node) => node==From ? startTrim : endTrim;
        internal float Trim(RoadNode node) => node.CircleSetback>0 ? node.CircleSetback : BaseTrim(node);
        internal RoadEdge WithTrim(RoadNode node,float trim) =>
            new RoadEdge(this,node==From ? trim : startTrim,node==To ? trim : endTrim);
        RoadEdge(RoadEdge edge,float startTrim,float endTrim)
        {
            From=edge.From; To=edge.To; Path=edge.Path; Start=edge.Start; End=edge.End;
            this.startTrim=startTrim; this.endTrim=endTrim;
        }
        public float Length => End-Start;
        public RoadPath Segment => Path.Slice(Start,End,Path.Kind);
        internal RoadLeg Outgoing(RoadNode node) => From==node ?
            new RoadLeg(Path,Start,End) : new RoadLeg(Path,End,Start);
        public float BridgeMetres => Path.BridgeLength(Start,End);
        float Billable => Length+2*BridgeMetres;
        public int Price => (int)Math.Ceiling(Billable*Path.Spec.PerMetre);
        public float Monthly => Billable*Path.Spec.PerMetre*.1f;
        // Estimate at the current span length. The tool quotes the fitted replacement
        // because a wider deck may reach the shore at a different station.
        public int UpgradeCost(RoadKind kind) =>
            (int)Math.Ceiling(Billable*Math.Max(0,RoadSpec.Get(kind).PerMetre-Path.Spec.PerMetre));
        internal int UpgradeCost(RoadPath replacement) =>
            BridgeMetres>0 || replacement.Bridges.Count>0 ? Math.Max(0,replacement.Cost-Price) :
            UpgradeCost(replacement.Kind);

        internal RoadEdge(RoadNode from, RoadNode to, RoadPath path, float start, float end)
        {
            From=from; To=to; Path=path; Start=start; End=end;
            startTrim=endTrim=0;
            from.Degree++; to.Degree++;
            from.Radius=Math.Max(from.Radius,path.Spec.Width*.5f);
            to.Radius=Math.Max(to.Radius,path.Spec.Width*.5f);
        }
    }

    public sealed partial class RoadNetwork
    {
        readonly Func<float,float,float> height;
        readonly List<RoadPath> paths = new List<RoadPath>();
        readonly List<RoadNode> nodes = new List<RoadNode>();
        readonly List<RoadEdge> edges = new List<RoadEdge>();
        readonly List<float> cuts = new List<float>();
        // One splice is one command, even when a single path becomes three pieces.
        sealed class Edit
        {
            public int Index, Cost;
            public RoadPath[] Before, After;
            public V? Junction;
            public V[] CirclesBefore, CirclesAfter;
        }
        readonly Stack<Edit> history=new Stack<Edit>(), future=new Stack<Edit>();
        readonly Dictionary<RoadPath,float[]> splits=new Dictionary<RoadPath,float[]>();
        readonly Dictionary<(int,int),List<RoadNode>> nodeIndex=new Dictionary<(int,int),List<RoadNode>>();
        readonly List<List<RoadNode>> buckets=new List<List<RoadNode>>();
        public bool CanUndo => history.Count!=0;
        public bool CanRedo => future.Count!=0;
        public V ChangeMin { get; private set; }
        public V ChangeMax { get; private set; }
        public bool HasBridges { get; private set; }
        public int RaisedLevels { get; private set; }
        public int RecutCount { get; private set; }
        public readonly HashSet<int> DirtyBatches=new HashSet<int>();
        public static int Batch(V point) => (int)((point.X+1536)/256)+16*(int)((point.Y+1536)/256);
        public bool Affected(V min,V max,float padding=0) =>
            min.X<=ChangeMax.X+padding && min.Y<=ChangeMax.Y+padding &&
            max.X>=ChangeMin.X-padding && max.Y>=ChangeMin.Y-padding;
        public IReadOnlyList<RoadPath> Paths => paths;
        public IReadOnlyList<RoadEdge> Edges => edges;
        public IReadOnlyList<RoadNode> Nodes => nodes;
        public int Funds { get; private set; }
        public int Revision { get; private set; }

        public RoadNetwork(Func<float,float,float> terrain, int budget=1000000)
        {
            height=terrain ?? throw new ArgumentNullException(nameof(terrain));
            Funds=budget;
        }

        public static V Grid(V p) => new V(MathF.Round(p.X/8)*8,MathF.Round(p.Y/8)*8);
        // Snap one coordinate only. The normal footprint, water and slope checks still apply.
        public static V SnapBoundary(V p)
        {
            float x=Math.Abs(Math.Abs(p.X)-RegionMap.Limit);
            float z=Math.Abs(Math.Abs(p.Y)-RegionMap.Limit);
            if(Math.Min(x,z)>8) return p;
            return x<=z ? new V(Math.Sign(p.X)*RegionMap.Limit,p.Y) :
                new V(p.X,Math.Sign(p.Y)*RegionMap.Limit);
        }

        public static V Angle(V start, V end, V axis)
        {
            V v=end-start;
            float a=MathF.Atan2(axis.Y,axis.X);
            const float step=MathF.PI/12;
            a+=MathF.Round((MathF.Atan2(v.Y,v.X)-a)/step)*step;
            V direction=new V(MathF.Cos(a),MathF.Sin(a));
            if(Math.Abs(direction.X)<.000001f) direction.X=0;
            if(Math.Abs(direction.Y)<.000001f) direction.Y=0;
            return start+v.Length()*direction;
        }

        public static V Project(V p,V a,V b)
        {
            V d=b-a;
            return a+d*Math.Clamp(V.Dot(p-a,d)/Math.Max(.00000001f,d.LengthSquared()),0,1);
        }

        readonly List<RoadMouth> pickMouths=new List<RoadMouth>();
        internal bool PickJunction(V point,int level,out RoadPath road,out V hit,out V axis)
        {
            road=null; hit=point; axis=V.UnitX;
            float best=float.MaxValue;
            foreach(var node in nodes)
            {
                if(node.Level!=level || node.Degree<3) continue;
                float d=V.DistanceSquared(point,node.Point);
                if(d>=best || d>(MaxSetback+node.Radius)*(MaxSetback+node.Radius)) continue;
                var links=incident[node];
                float reach=0;
                foreach(int i in links)
                    reach=Math.Max(reach,edges[i].Trim(node)+edges[i].Path.Spec.Width*.5f);
                if(d>reach*reach) continue;
                RoadGeometry.CollectMouths(node,links,edges,pickMouths);
                if(!RoadGeometry.ContainsJunction(node,pickMouths,point)) continue;
                best=d;
                hit=node.Point;
                // Match the reference axis selected by Nearest at the node.
                var edge=edges[links[links.Count-1]];
                road=edge.Path;
                axis=road.Tangent(edge.From==node ? edge.Start : edge.End);
            }
            return road!=null;
        }

        public RoadPath Nearest(V p,float radius,out V hit,out V axis,bool preferNode=true)
        {
            float best=radius*radius;
            hit=p; axis=V.UnitX;
            RoadPath found=null;
            if (preferNode)
            {
                foreach (var edge in edges)
                {
                    float a=V.DistanceSquared(p,edge.From.Point), b=V.DistanceSquared(p,edge.To.Point);
                    if (Math.Min(a,b)>best) continue;
                    found=edge.Path; best=Math.Min(a,b);
                    hit=a<b?edge.From.Point:edge.To.Point;
                    axis=found.Tangent(a<b?edge.Start:edge.End);
                }
                if (found!=null) return found;
            }
            foreach (var road in paths)
            {
                if (V.DistanceSquared(V.Clamp(p,road.Min,road.Max),p)>best) continue;
                var pts=road.Points;
                for (int i=1;i<pts.Count;i++)
                {
                    V q=Project(p,pts[i-1],pts[i]);
                    float d=V.DistanceSquared(p,q);
                    if (d>best) continue;
                    best=d; found=road; hit=q; axis=V.Normalize(pts[i]-pts[i-1]);
                }
            }
            return found;
        }

        static float Cross(V a,V b) => a.X*b.Y-a.Y*b.X;
        readonly BridgePlanner bridges=new BridgePlanner();
        public RoadError Check(RoadPath path) => Validate(path,default,out _);

        RoadError Validate(RoadPath path,RoadEdge replacing,out int cost)
        {
            cost=0;
            if(splits.ContainsKey(path)) return RoadError.Conflict;
            path.Spans.Clear();
            float half=path.Spec.Width*.5f;
            if(path.Length<Math.Max(8,half*1.5f)) return RoadError.Short;
            if(path.Level<0 || path.Level>12) return RoadError.Level;
            var plan=bridges.Plan(path,height);
            if(plan!=RoadError.None) { path.Spans.Clear(); return plan; }
            cost=replacing.Path==null ? path.Cost : replacing.UpgradeCost(path);
            cuts.Clear();
            contacts.Clear();
            foreach (var other in paths)
            {
                if(other==replacing.Path) continue;
                RoadError error=Intersect(path,other,cuts,true);
                if (error!=RoadError.None) return error;
            }
            // New intersections must also clear existing junctions along the old road.
            foreach(float cut in cuts)
            {
                V point=path.At(cut);
                foreach(var n in nodes)
                {
                    float d=V.DistanceSquared(point,n.Point);
                    float minimum=Math.Max(5,half+n.Radius);
                    if (d>.0025f && d<minimum*minimum) return RoadError.Conflict;
                }
            }
            cuts.Sort();
            for (int i=1;i<cuts.Count;i++)
            {
                float gap=cuts[i]-cuts[i-1];
                if (gap>.05f && gap<Math.Max(5,half)) return RoadError.Conflict;
            }
            if(!JunctionsFit(path,replacing)) return RoadError.Junction;
            return cost>Funds ? RoadError.Funds : RoadError.None;
        }

        // Retain the other station too: a new intersection can shorten an
        // existing approach, including at the far end of a split edge.
        readonly List<(RoadPath path,float distance)> contacts=new List<(RoadPath,float)>();
        readonly HashSet<RoadNode> neighbours=new HashSet<RoadNode>();
        bool JunctionsFit(RoadPath path,RoadEdge replacing)
        {
            neighbours.Clear();
            cuts.Add(0);
            cuts.Add(path.Length);
            cuts.Sort();
            float previous=0;
            for(int i=0;i<cuts.Count;i++)
            {
                float d=cuts[i];
                while(i+1<cuts.Count && cuts[i+1]-d<=.05f) i++;
                float next=i+1<cuts.Count ? cuts[i+1] : path.Length;
                V point=path.At(d);
                RoadNode node=FindNode(point,path.Level);
                junction.Clear();
                if(d-previous>.05f) junction.Add(new RoadLeg(path,d,previous));
                if(next-d>.05f) junction.Add(new RoadLeg(path,d,next));
                if(node!=null) AddExisting(node);
                else if(contacts.Count>0)
                {
                    foreach(var contact in contacts)
                    {
                        var other=contact.path;
                        float at=contact.distance;
                        if(V.DistanceSquared(other.At(at),point)>.0025f) continue;
                        foreach(var edge in edges)
                        {
                            if(edge.Path!=other || at<=edge.Start || at>=edge.End) continue;
                            junction.Add(Clip(new RoadLeg(other,at,edge.Start)));
                            junction.Add(Clip(new RoadLeg(other,at,edge.End)));
                            neighbours.Add(edge.From);
                            neighbours.Add(edge.To);
                            break;
                        }
                        break;
                    }
                }
                if(!junction.Fit(node?.Point??point)) return false;
                previous=d;
            }
            foreach(var node in neighbours)
            {
                if(node.Degree<2) continue;
                junction.Clear();
                AddExisting(node);
                if(!junction.Fit(node.Point)) return false;
            }
            return true;

            void AddExisting(RoadNode node)
            {
                foreach(int index in incident[node])
                {
                    var edge=edges[index];
                    if(edge.Path==replacing.Path && edge.Start==replacing.Start) continue;
                    junction.Add(Clip(edge.Outgoing(node)));
                }
            }

            RoadLeg Clip(RoadLeg leg)
            {
                foreach(var contact in contacts)
                {
                    float d=contact.distance;
                    if(contact.path==leg.Path && Math.Abs(d-leg.Start)>.05f &&
                        (d-leg.Start)*(d-leg.End)<0) leg=new RoadLeg(leg.Path,leg.Start,d);
                }
                return leg;
            }
        }

        // Return distances along A. Collinear links may meet, but never share a span.
        RoadError Intersect(RoadPath a,RoadPath b,List<float> output,bool validate)
        {
            float clearance=(a.Spec.Width+b.Spec.Width)*.5f;
            V gap=V.Max(a.Min-b.Max,b.Min-a.Max);
            if (gap.X>clearance || gap.Y>clearance) return RoadError.None;
            int before=output.Count;
            for(int i=1;i<a.Points.Count;i++)
            {
                V p=a.Points[i-1], d=a.Points[i]-p;
                if (V.DistanceSquared(V.Clamp(p,b.Min,b.Max),p)>4.01f) continue;
                for(int j=1;j<b.Points.Count;j++)
                {
                    V q=b.Points[j-1], f=b.Points[j]-q;
                    if (V.DistanceSquared(p,q)>16.1f) continue;
                    float det=Cross(d,f);
                    if (Math.Abs(det)<.00001f)
                    {
                        if (!validate || Math.Abs(Cross(q-p,d))>.001f) continue;
                        float l=V.Dot(q-p,d), r=V.Dot(q+f-p,d);
                        if (Math.Min(Math.Max(l,r),d.LengthSquared())-Math.Max(Math.Min(l,r),0)>.001f)
                            return RoadError.Conflict;
                        continue;
                    }
                    float t=Cross(q-p,f)/det, u=Cross(q-p,d)/det;
                    if (t<-.0001f||t>1.0001f||u<-.0001f||u>1.0001f) continue;
                    float x=a.Metres[i-1]+Math.Clamp(t,0,1)*d.Length();
                    float y=b.Metres[j-1]+Math.Clamp(u,0,1)*f.Length();
                    if (validate)
                    {
                        if (a.Level!=b.Level) return RoadError.Level;
                        if(a.DeckAt(x).Weight>0 || b.DeckAt(y).Weight>0) return RoadError.BridgeJunction;
                        float ax=Math.Min(x,a.Length-x), by=Math.Min(y,b.Length-y);
                        if (ax>.05f && ax<clearance*.55f || by>.05f && by<clearance*.55f)
                            return RoadError.Conflict;
                        float cos=V.Dot(V.Normalize(d),V.Normalize(f));
                        bool bothEnds=ax<=.05f && by<=.05f;
                        if(bothEnds && (x<a.Length*.5f)!=(y<b.Length*.5f)) cos=-cos;
                        // For a new arm of an existing junction, JunctionsFit
                        // checks the actual widths and available approach lengths.
                        if((bothEnds ? cos : Math.Abs(cos))>.85f &&
                            !(ax<=.05f && FindNode(a.At(x),a.Level)?.Degree>=3))
                            return RoadError.Conflict;
                        contacts.Add((b,y));
                    }
                    output.Add(x);
                }
            }
            if (validate && output.Count==before)
            {
                bool joined=false;
                for(int i=0;i<2;i++) for(int j=0;j<2;j++)
                {
                    V p=a.At(a.Length*i), q=b.At(b.Length*j);
                    if (V.DistanceSquared(p,q)>.0025f) continue;
                    if (a.Level!=b.Level) return RoadError.Level;
                    if (V.Dot(a.Tangent(i*a.Length),b.Tangent(j*b.Length))*(i==j?1:-1)>.85f &&
                        !(FindNode(p,a.Level)?.Degree>=3))
                        return RoadError.Conflict;
                    joined=true;
                }
                if (!joined && (TooClose(a,b,clearance)||TooClose(b,a,clearance))) return RoadError.Conflict;
            }
            return RoadError.None;
        }

        static bool TooClose(RoadPath a,RoadPath b,float width)
        {
            foreach (V p in a.Points)
            {
                if (V.DistanceSquared(V.Clamp(p,b.Min,b.Max),p)>=width*width) continue;
                for(int j=1;j<b.Points.Count;j++)
                    if (V.DistanceSquared(p,Project(p,b.Points[j-1],b.Points[j]))<width*width)
                        return true;
            }
            return false;
        }

        public bool PickEdge(V point,out RoadEdge hit)
        {
            float best=float.MaxValue;
            hit=default;
            foreach(var edge in edges)
            {
                var p=edge.Path;
                float radius=p.Spec.Width*.5f+1;
                if(V.DistanceSquared(point,V.Clamp(point,p.Min,p.Max))>Math.Min(best,radius*radius)) continue;
                V a=p.At(edge.Start);
                int i=p.Metres.BinarySearch(edge.Start);
                for(i=i<0 ? ~i : i+1;i<p.Points.Count;i++)
                {
                    V b=p.Metres[i]>=edge.End ? p.At(edge.End) : p.Points[i];
                    float d=V.DistanceSquared(point,Project(point,a,b));
                    if(d<best && d<=radius*radius) { best=d; hit=edge; }
                    if(p.Metres[i]>=edge.End) break;
                    a=b;
                }
            }
            return hit.Path!=null;
        }

        public RoadError Build(RoadPath path)
        {
            RoadError e=Check(path);
            if(e==RoadError.None) Commit(paths.Count,null,new[]{path.Copy()},path.Cost);
            return e;
        }

        public bool Remove(RoadPath path)
        {
            int index=paths.IndexOf(path);
            if(index<0) return false;
            Commit(index,path,Array.Empty<RoadPath>(),0);
            return true;
        }

        public bool Remove(RoadEdge edge)
        {
            if(!edges.Contains(edge)) return false;
            Replace(edge,null,0);
            return true;
        }

        public RoadError Upgrade(RoadEdge edge,RoadKind kind,bool commit=true)
            => Upgrade(edge,kind,commit,out _,out _);

        public RoadError Upgrade(RoadEdge edge,RoadKind kind,bool commit,out RoadPath segment,out int cost)
        {
            segment=null; cost=0;
            if(!edges.Contains(edge)) return RoadError.Conflict;
            segment=edge.Path.Slice(edge.Start,edge.End,kind);
            if(kind==edge.Path.Kind) return RoadError.SameKind;
            RoadError error=Validate(segment,edge,out cost);
            if(commit && error==RoadError.None) Replace(edge,segment,cost);
            return error;
        }

        void Replace(RoadEdge edge,RoadPath replacement,int cost)
        {
            var path=edge.Path;
            var parts=new List<RoadPath>(3);
            if(edge.Start>.05f) parts.Add(path.Slice(0,edge.Start,path.Kind));
            if(replacement!=null) parts.Add(replacement);
            if(path.Length-edge.End>.05f) parts.Add(path.Slice(edge.End,path.Length,path.Kind));
            Commit(paths.IndexOf(path),path,parts.ToArray(),cost);
        }

        void Commit(int index,RoadPath old,RoadPath[] parts,int cost)
        {
            var edit=new Edit { Index=index, Before=old==null?Array.Empty<RoadPath>():new[]{old}, After=parts, Cost=cost };
            Apply(edit,true);
            history.Push(edit);
            future.Clear();
        }

        public bool Undo()
        {
            if(!CanUndo) return false;
            var edit=history.Pop();
            Apply(edit,false); future.Push(edit);
            return true;
        }

        public bool Redo()
        {
            if(!CanRedo) return false;
            var edit=future.Pop();
            Apply(edit,true); history.Push(edit);
            return true;
        }

        void Apply(Edit edit,bool forward)
        {
            if(edit.Junction.HasValue)
            {
                var centre=edit.Junction.Value;
                ChangeMin=centre-new V(32);
                ChangeMax=centre+new V(32);
                SetCircles(forward ? edit.CirclesAfter : edit.CirclesBefore);
                DirtyBatches.Clear();
                // Approach markings live in the batch at either end of a ribbon.
                MarkBatches();
                Revision++;
                return;
            }
            if(forward && edit.CirclesBefore==null) edit.CirclesBefore=circles;
            var remove=forward?edit.Before:edit.After;
            var insert=forward?edit.After:edit.Before;
            ChangeMin=new V(float.MaxValue); ChangeMax=new V(float.MinValue);
            foreach(var path in remove) { Include(path); splits.Remove(path); }
            foreach(var path in insert) Include(path);
            DirtyBatches.Clear();
            IncludeCircleBounds();
            MarkBatches();
            paths.RemoveRange(edit.Index,remove.Length);
            paths.InsertRange(edit.Index,insert);
            Funds+=forward?-edit.Cost:edit.Cost;
            Rebuild();
            SetCircles(forward ? edit.CirclesAfter ?? edit.CirclesBefore : edit.CirclesBefore);
            if(forward) edit.CirclesAfter=circles;
            MarkBatches();

            void Include(RoadPath p)
            {
                var margin=new V(p.Spec.Width*.5f+16);
                ChangeMin=V.Min(ChangeMin,p.Min-margin);
                ChangeMax=V.Max(ChangeMax,p.Max+margin);
            }
        }

        // The anchor of a continuous strip can be far from the edit. Follow
        // only degree-two continuations, before and after the graph changes.
        readonly Dictionary<RoadNode,List<int>> incident=new Dictionary<RoadNode,List<int>>();
        readonly List<List<int>> adjacency=new List<List<int>>();
        internal List<int> Incident(RoadNode node) => incident[node];
        readonly HashSet<int> marked=new HashSet<int>();
        readonly Queue<int> pending=new Queue<int>();
        void MarkBatches()
        {
            marked.Clear();
            for(int i=0;i<edges.Count;i++)
            {
                var p=edges[i].Path;
                if(!Affected(p.Min,p.Max,32)) continue;
                Enqueue(i);
                // A split just beyond the edit bounds can change stop control
                // or remove a circle. Repaint its other arms too, but do not
                // recursively invalidate the next neighbourhood.
                Approach(edges[i].From);
                Approach(edges[i].To);
            }
            while(pending.Count!=0)
            {
                var edge=edges[pending.Dequeue()];
                Visit(edge.From); Visit(edge.To);
            }
            void Enqueue(int index)
            {
                if(marked.Add(index)) pending.Enqueue(index);
            }
            void Approach(RoadNode node)
            {
                if(node.HasStopSign || node.CircleRadius>0)
                    foreach(int i in incident[node]) Enqueue(i);
            }
            void Visit(RoadNode node)
            {
                DirtyBatches.Add(Batch(node.Point));
                if(node.Degree!=2) return;
                foreach(int i in incident[node]) Enqueue(i);
            }
        }

        RoadNode FindNode(V point,int level)
        {
            int x=(int)MathF.Floor(point.X),y=(int)MathF.Floor(point.Y);
            for(int i=x-1;i<=x+1;i++)
            for(int j=y-1;j<=y+1;j++)
                if(nodeIndex.TryGetValue((i,j),out var nearby))
                    foreach(var n in nearby)
                        if(n.Level==level && V.DistanceSquared(n.Point,point)<.0025f) return n;
            return null;
        }

        RoadNode Node(V point,int level)
        {
            var existing=FindNode(point,level);
            if(existing!=null) return existing;
            int x=(int)MathF.Floor(point.X),y=(int)MathF.Floor(point.Y);
            if(!nodeIndex.TryGetValue((x,y),out var list))
            {
                if(nodeIndex.Count==buckets.Count) buckets.Add(new List<RoadNode>());
                list=buckets[nodeIndex.Count]; list.Clear(); nodeIndex.Add((x,y),list);
            }
            var result=new RoadNode(point,level);
            list.Add(result); nodes.Add(result);
            if(incident.Count==adjacency.Count) adjacency.Add(new List<int>(2));
            var links=adjacency[incident.Count];
            links.Clear();
            incident.Add(result,links);
            return result;
        }

        // A smooth construction seam has neither a junction surface nor a
        // queue boundary. Do not reserve a second mouth at the end of a short
        // approach when the same lanes continue into the next piece.
        bool IsSeamless(RoadNode node)
        {
            if(node.Degree!=2) return false;
            var links=incident[node];
            var a=edges[links[0]];
            var b=edges[links[1]];
            V Outward(RoadEdge edge) => edge.From==node ? edge.Path.Tangent(edge.Start) : -edge.Path.Tangent(edge.End);
            return a.Path.Kind==b.Path.Kind && V.Dot(Outward(a),Outward(b))<-.9999f;
        }

        readonly RoadJunction junction=new RoadJunction();
        void Rebuild()
        {
            nodes.Clear(); edges.Clear(); incident.Clear(); nodeIndex.Clear(); RecutCount=RaisedLevels=0; HasBridges=false;
            foreach(var path in paths)
            {
                HasBridges|=path.Bridges.Count>0;
                if(path.Level>0) RaisedLevels|=1<<path.Level;
                // Expensive polyline intersections are invalidated spatially.
                // Reassemble adjacency in path order for deterministic undo.
                if(!splits.TryGetValue(path,out var stations) || Affected(path.Min,path.Max))
                {
                    RecutCount++;
                    cuts.Clear(); cuts.Add(path.Length);
                    foreach(var other in paths) if(other!=path) Intersect(path,other,cuts,false);
                    cuts.Sort();
                    splits[path]=stations=cuts.ToArray();
                }
                float start=0;
                RoadNode from=Node(path.Points[0],path.Level);
                foreach(float end in stations)
                {
                    if(end-start<.05f) continue;
                    RoadNode to=Node(path.At(end),path.Level);
                    incident[from].Add(edges.Count); incident[to].Add(edges.Count);
                    edges.Add(new RoadEdge(from,to,path,start,end));
                    start=end; from=to;
                }
            }
            foreach(var node in nodes)
            {
                if(node.Degree<2) continue;
                node.Seamless=IsSeamless(node);
                if(node.Seamless) continue;
                junction.Clear();
                foreach(int i in incident[node]) junction.Add(edges[i].Outgoing(node));
                junction.Fit(node.Point);
                int leg=0;
                foreach(int i in incident[node]) edges[i]=edges[i].WithTrim(node,junction[leg++]);
            }
            foreach(var node in nodes)
                if(node.Degree==3) node.HasStopSign=RoadApproach.IsLocalT(this,node);
            Revision++;
        }
    }
}
