using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace FormosaMeridian.Foundation
{
    // Rebuild transforms on road edits only. One reusable upload buffer per mesh,
    // including lighter copies of the five tree species for the planning view.
    internal sealed class StreetInstances : IDisposable
    {
        const int Species=(int)RoadGeometry.Prop.Garden, Distant=Species+1;
        readonly Mesh[] meshes=new Mesh[Distant+Species];
        readonly DetailBatch[] draws=new DetailBatch[Distant+Species];
        readonly List<(int model,Vector3 point,Matrix4x4 matrix)> sites=new List<(int,Vector3,Matrix4x4)>();
        DetailTransition[] detail=Array.Empty<DetailTransition>();
        readonly Plane[] planes=new Plane[6];
        readonly Material material;

        public StreetInstances()
        {
            var paint=Resources.Load<Material>("Atlas/FleetPaint");
            if(!paint || !paint.shader.isSupported) throw new InvalidOperationException("Street shader unavailable");
            material=new Material(paint) { enableInstancing=SystemInfo.supportsInstancing };
            try
            {
                BlenderFleet.ReadStreets("StreetProps",meshes,0);
                for(int i=0;i<draws.Length;i++) draws[i]=new DetailBatch(material,meshes[i],511);
            }
            catch { Dispose(); throw; }
        }

        public void Rebuild(Dictionary<int,RoadMesh> batches)
        {
            sites.Clear();
            foreach(var pair in batches)
                foreach(var prop in pair.Value.Shape.Props)
                {
                    var p=new Vector3(prop.Point.X,prop.Y,prop.Point.Y);
                    var rotation=Quaternion.Euler(0,prop.Yaw*Mathf.Rad2Deg,0);
                    sites.Add(((int)prop.Kind,p,Matrix4x4.TRS(p,rotation,Vector3.one*prop.Scale)));
                }
            if(detail.Length<sites.Count) detail=new DetailTransition[sites.Capacity];
            else Array.Clear(detail,0,sites.Count);
        }

        public void Submit(Camera camera,float delta)
        {
            if(sites.Count==0) return;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            foreach(var group in draws) group.Clear();
            var eye=camera.transform.position;
            for(int i=0;i<sites.Count;i++)
            {
                var site=sites[i];
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(site.point+Vector3.up*5,Vector3.one*16)))
                {
                    detail[i]=default;
                    continue;
                }
                if(site.model==(int)RoadGeometry.Prop.Garden)
                {
                    draws[site.model].Add(site.matrix,0);
                    continue;
                }
                float blend=detail[i].Tree((site.point-eye).sqrMagnitude,delta);
                if(blend<1) draws[site.model].Add(site.matrix,blend);
                if(blend>0) draws[site.model+Distant].Add(site.matrix,-blend);
            }
            foreach(var group in draws) group.Submit();
        }

        public void Dispose()
        {
            foreach(var mesh in meshes) if(mesh) Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
