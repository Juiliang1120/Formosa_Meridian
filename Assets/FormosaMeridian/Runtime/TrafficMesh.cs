using System;
using UnityEngine;
using V=System.Numerics.Vector2;

namespace FormosaMeridian.Foundation
{
    // Batched distant models and contact shadows, instanced Blender close-ups.
    internal sealed class TrafficMesh : IDisposable
    {
        readonly RegionMap map;
        readonly BlenderFleet fleet=new BlenderFleet();
        readonly DetailTransition[] detail=new DetailTransition[TrafficSimulation.Capacity];
        readonly RoadMesh batch,lights;
        int signalRevision=-1;
        readonly RoadGeometry shape;

        public TrafficMesh(Transform host,RegionMap region)
        {
            map=region;
            batch=new RoadMesh(host,map,false,true);
            shape=batch.Shape;
            lights=new RoadMesh(host,map,false);
        }

        public void Draw(TrafficSimulation simulation,float alpha,Vector3 eye,float delta=-1)
        {
            if(signalRevision!=simulation.SignalRevision)
            {
                lights.Shape.RenderSignals(simulation);
                lights.Upload();
                signalRevision=simulation.SignalRevision;
            }
            fleet.Clear();
            if(simulation.Count==0 && shape.Vertices.Count==0) return;
            shape.Clear();
            V camera=new V(eye.x,eye.z);
            for(int i=0;i<TrafficSimulation.Capacity;i++)
            {
                if(!simulation.TryPose(i,alpha,out var pose)) { detail[i]=default; continue; }
                V p=pose.Position,front=p+pose.Forward*2,rear=p-pose.Forward*2;
                float ground=pose.Deck.Surface(map.Surface(p.X,p.Y));
                float slope=(pose.Front.Surface(map.Surface(front.X,front.Y))-
                    pose.Rear.Surface(map.Surface(rear.X,rear.Y)))*.25f;
                float dy=eye.y-ground-pose.Level;
                float level=detail[i].Vehicle(V.DistanceSquared(p,camera)+dy*dy,delta);
                if(level<1) fleet.Add(i,pose,ground,slope,level);
                VehicleModels.AppendBlended(shape,i,level,pose,ground,slope);
            }
            batch.Upload();
        }

        public void Submit() => fleet.Submit();

        public void Dispose() { fleet.Dispose(); batch.Dispose(); lights.Dispose(); }
    }
}
