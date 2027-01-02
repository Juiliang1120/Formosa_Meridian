using System;
using System.Collections.Generic;
using UnityEngine;
using V = System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    internal sealed class RoadTool : RoadDrawing, IDisposable
    {
        readonly Transform host;
        readonly RoadGeometry renderer;
        readonly Dictionary<int,RoadMesh> batches=new Dictionary<int,RoadMesh>();
        readonly StreetInstances streets=new StreetInstances();
        readonly RoadMesh ghost;
        bool fullDraw;
        readonly Landscape land;
        readonly RoadMesh boundary;
        public RoadTool(Transform parent,RegionMap region,Landscape terrain,RoadNetwork network=null)
            : base(region,network)
        {
            land=terrain;
            host=parent; renderer=new RoadGeometry(map);
            ghost=new RoadMesh(parent,map,true);
            Ghost=ghost.Shape;
            if(network!=null) boundary=new RoadMesh(parent,map,false);
        }

        public void Point(Vector3 hit,float tolerance,bool click,Func<V,int,float> pixels=null)
            => PointAt(new V(hit.x,hit.z),tolerance,click,pixels);

        protected override void ClearGhost() => ghost.Clear();
        protected override void UploadGhost() => ghost.Upload();

        public void RestoreNetwork() => Changed(true);

        protected override void RefreshNetwork(bool full)
        {
            land.ClearRightsOfWay(Network,full);
            if(boundary!=null)
            {
                boundary.Shape.Clear();
                boundary.Shape.MapBoundary();
                boundary.Upload();
            }
            Redraw(full);
        }

        RoadGeometry Destination(int key)
        {
            if(!fullDraw && !Network.DirtyBatches.Contains(key)) return null;
            if(!batches.TryGetValue(key,out var batch))
                batches.Add(key,batch=new RoadMesh(host,map,false));
            batch.Shape.InstancedStreets=true;
            return batch.Shape;
        }

        protected override void Redraw(bool all)
        {
            fullDraw=all;
            foreach(var pair in batches)
                if(all || Network.DirtyBatches.Contains(pair.Key)) pair.Value.Shape.Clear();
            renderer.RenderBatches(Network,Overlay,Destination);
            foreach(var pair in batches)
                if(all || Network.DirtyBatches.Contains(pair.Key))
                {
                    pair.Value.Upload();
                    pair.Value.CastShadows(land.Shadows);
                }
            streets.Rebuild(batches);
        }

        public void Submit(Camera camera,float delta) => streets.Submit(camera,delta);

        public void Dispose()
        {
            foreach(var batch in batches.Values) batch.Dispose();
            streets.Dispose();
            batches.Clear(); ghost.Dispose(); boundary?.Dispose();
        }
    }
}
