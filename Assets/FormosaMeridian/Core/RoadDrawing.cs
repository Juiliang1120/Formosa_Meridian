using System;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    // Both the Player and offline playtests drive this same tool, starting at
    // the terrain hit. Only mesh uploads and landscape refresh need Unity.
    public partial class RoadDrawing
    {
        public readonly RoadNetwork Network;
        public readonly RoadPath Preview=new RoadPath();
        public RoadKind Kind { get; private set; } = RoadKind.Street;
        public bool Active { get; private set; }
        public bool Circles { get; private set; }
        public RoadNode Junction { get; private set; }
        public float CircleSize { get; private set; }
        public bool Demolish { get; private set; }
        public bool Curve { get; private set; }
        public bool Snap { get; private set; }=true;
        public bool Grid { get; private set; }
        public bool Angle { get; private set; }=true;
        public bool Overlay { get; private set; }
        public bool Drawing => start.HasValue;
        public bool NeedsHandle => Drawing && Curve && !handle.HasValue;
        public bool Continuous { get; private set; }=true;
        public bool Upgrading { get; private set; }
        public bool HasTarget => target.Path!=null;
        public int Difference { get; private set; }
        public float TargetLength => target.Length;
        public bool Snapped { get; private set; }
        public RoadError Error { get; private set; }
        public int Level { get; private set; }
        public float Degrees { get; private set; }
        public bool Visible { get; private set; }
        public bool AtStart { get; private set; }
        V? start,handle;
        V axis, current;
        RoadEdge target;
        protected readonly RegionMap map;
        readonly bool boundary;
        RoadGeometry ghost;
        protected RoadGeometry Ghost { get => ghost??=new RoadGeometry(map); set => ghost=value; }

        public RoadDrawing(RegionMap region,RoadNetwork network=null)
        {
            map=region;
            Network=network ?? new RoadNetwork(map.NaturalHeight);
            boundary=network!=null;
        }

        protected virtual void ClearGhost() => Ghost.Clear();
        protected virtual void UploadGhost() {}
        protected virtual void Redraw(bool all) {}
        protected virtual void RefreshNetwork(bool full) => map.Grade(Network,full);

        protected void Changed(bool full=false)
        {
            ResetDrawing();
            RefreshNetwork(full);
        }

        partial void RecordCommand(string id);
        partial void TracePoint(V raw,float tolerance,bool click,Func<V,int,float> pixels,ref bool handled);

        public void Cancel()
        {
            ResetDrawing();
            RecordCommand("cancel");
        }

        public void Hide()
        {
            if(Visible) ClearGhost();
            Visible=false; Junction=null; CircleSize=0; target=default; Snapped=AtStart=false;
        }

        void ResetDrawing()
        {
            start=handle=null;
            Hide(); Error=RoadError.None;
        }

        public bool Command(string id)
        {
            switch(id)
            {
                case "road":
                    Active=Circles||Demolish||!Active; Circles=Demolish=Upgrading=false; ResetDrawing(); break;
                case "roundabout":
                    Active=Circles=!Circles; Demolish=Upgrading=false; ResetDrawing(); break;
                case "demo":
                    Circles=false;
                    Upgrading=false; Demolish=!Demolish; Active=Demolish; ResetDrawing(); break;
                case "road0": case "road1": case "road2": case "road3":
                    Circles=false; Kind=(RoadKind)(id[4]-'0'); break;
                case "straight": case "curve": Circles=Upgrading=false; Curve=id=="curve"; handle=null; break;
                case "chain": Continuous=!Continuous; if(!Continuous) ResetDrawing(); break;
                case "upgrade": Circles=false; Upgrading=!Upgrading; ResetDrawing(); break;
                case "snap": Snap=!Snap; break;
                case "angle": Angle=!Angle; break;
                case "grid": Grid=!Grid; break;
                case "raise": Level=Math.Min(12,Level+3); break;
                case "lower": Level=Math.Max(0,Level-3); break;
                case "network": Overlay=!Overlay; Redraw(true); break;
                case "undo": if(Network.Undo()) Changed(); else ResetDrawing(); break;
                case "redo": if(Network.Redo()) Changed(); else ResetDrawing(); break;
                case "escape":
                    if(!Active) return false;
                    if(handle.HasValue) handle=null;
                    else if(Drawing) ResetDrawing();
                    else if(Upgrading) { Upgrading=false; ResetDrawing(); }
                    else { Active=Circles=Demolish=false; ResetDrawing(); }
                    break;
                default: return false;
            }
            Hide();
            RecordCommand(id);
            return true;
        }

        public void PointAt(V raw,float tolerance,bool click,Func<V,int,float> pixels=null)
        {
            if(!Active) return;
            bool handled=false;
            TracePoint(raw,tolerance,click,pixels,ref handled);
            if(!handled) Resolve(raw,tolerance,click,pixels);
        }

        void Resolve(V raw,float tolerance,bool click,Func<V,int,float> pixels)
        {
            var island=Demolish || Circles ? Network.RoundaboutAt(raw) : null;
            if(Circles || island!=null)
            {
                var node=island ?? Network.JunctionNear(raw,Math.Max(13,tolerance));
                if(!click && Visible && node==Junction) return;
                ClearGhost();
                Visible=true;
                target=default;
                Junction=node;
                CircleSize=island!=null ? island.CircleRadius : Network.RoundaboutRadius(node);
                if(node==null) return;
                if(click && CircleSize>0 && Network.ToggleRoundabout(node)) { Changed(); return; }
                Ghost.Ring(node.Point,0,CircleSize>0 ? CircleSize : 4,
                    Demolish || CircleSize==0 ? 0xff7769 : node.CircleRadius>0 ? 0xffcd78 : 0x98ffce);
                UploadGhost();
                return;
            }
            if(Demolish || Upgrading)
            {
                bool hitRoad=Network.PickEdge(raw,out var edge);
                if(!click && Visible && Junction==null && edge.Path==target.Path && edge.Start==target.Start) return;
                ClearGhost(); Junction=null; target=edge; Visible=true; Error=RoadError.None;
                if(!hitRoad) return;
                RoadPath preview=null;
                Difference=0;
                if(Upgrading)
                {
                    Error=Network.Upgrade(edge,Kind,click,out preview,out int cost);
                    Difference=cost;
                }
                if(click && (Demolish ? Network.Remove(edge) : Error==RoadError.None))
                {
                    Changed();
                    return;
                }
                preview??=edge.Segment;
                Ghost.Preview(preview,Demolish || Error!=RoadError.None,true);
                UploadGhost();
                return;
            }
            var pointer=new RoadPointer(raw,tolerance,Level,pixels);
            V p=pointer.Resolve(Network,start,axis,NeedsHandle,Snap,Grid,Angle&&!Curve,
                boundary,out var road,out var tangent,out bool snapped);
            bool onRoad=road!=null;
            if(!click && Visible && Snapped==snapped && current==p) return;
            current=p; Snapped=snapped; Visible=true;
            var shape=Ghost;
            shape.Clear();
            Error=map.Height(p.X,p.Y)<=0 ? RoadError.Water : RoadError.None;
            // A completed chain rests on its own snapped endpoint. Keep the
            // anchor visible without reporting a zero-length construction error.
            AtStart=Drawing && !handle.HasValue && V.DistanceSquared(start.Value,p)<.0025f;
            if(AtStart)
            {
                Error=RoadError.None;
                shape.Ring(p,Level,tolerance*.72f,0x98ffce);
                UploadGhost();
                return;
            }
            if(!Drawing)
            {
                if(click && Error==RoadError.None)
                {
                    start=p; axis=onRoad?tangent:V.UnitX;
                    if(onRoad) Level=road.Level;
                    Hide(); return;
                }
            }
            else
            {
                V a=start.Value;
                V direction=(handle??p)-a;
                Degrees=MathF.Abs(MathF.Atan2(axis.X*direction.Y-axis.Y*direction.X,V.Dot(axis,direction))*180/MathF.PI);
                if(NeedsHandle)
                {
                    // A control point can be over water; only the actual carriageway must be legal.
                    Error=V.Distance(a,p)<4?RoadError.Short:RoadError.None;
                    if(click && Error==RoadError.None){ handle=p; Hide(); return; }
                    shape.Guide(a,p,Level);
                }
                else
                {
                    Preview.Trace(a,handle,p,Kind,Level);
                    Error=click?Network.Build(Preview):Network.Check(Preview);
                    if(click && Error==RoadError.None)
                    {
                        Changed();
                        if(Continuous)
                        {
                            start=p;
                            axis=Preview.Tangent(Preview.Length);
                        }
                        return;
                    }
                    shape.Preview(Preview,Error!=RoadError.None);
                    if(handle.HasValue)
                    {
                        shape.Guide(a,handle.Value,Level);
                        shape.Guide(handle.Value,p,Level);
                        shape.Ring(handle.Value,Level,tolerance*.55f,0xffffff);
                    }
                }
                shape.Ring(a,Level,tolerance*.66f,0xc3f4ff);
            }
            int markerLevel=!Drawing && onRoad ? road.Level : Level;
            shape.Ring(p,markerLevel,tolerance*.72f,Error!=RoadError.None?0xff7769:snapped?0x98ffce:0xc3f4ff);
            if(snapped) shape.Ring(p,markerLevel,tolerance*.45f,0xffffff);
            UploadGhost();
        }

    }
}
