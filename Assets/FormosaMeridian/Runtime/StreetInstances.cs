using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace FormosaMeridian.Foundation
{
    // Rebuild transforms on road edits only. One reusable upload buffer per mesh,
    // including lighter copies of the five tree species for the planning view.
    internal sealed class StreetInstances : IDisposable
    {
        const int Pole=(int)RoadGeometry.Prop.Pole, Garden=(int)RoadGeometry.Prop.Garden;
        const int Distant=Garden+1, Batch=511;
        readonly Mesh[] meshes=new Mesh[Distant+Pole];
        readonly int[] counts=new int[Distant+Pole];
        readonly Matrix4x4[][] buffers=new Matrix4x4[Distant+Pole][];
        readonly List<(int model,Vector3 point,Matrix4x4 matrix)> sites=new List<(int,Vector3,Matrix4x4)>();
        readonly bool instanced=SystemInfo.supportsInstancing;
        readonly Plane[] planes=new Plane[6];
        readonly Material material;
        readonly RenderParams draw;

        public StreetInstances()
        {
            var paint=Resources.Load<Material>("Atlas/FleetPaint");
            if(!paint || !paint.shader.isSupported) throw new InvalidOperationException("Street shader unavailable");
            material=new Material(paint) { enableInstancing=instanced };
            draw=new RenderParams(material) { shadowCastingMode=ShadowCastingMode.Off, lightProbeUsage=LightProbeUsage.Off };
            try
            {
                BlenderFleet.ReadStreets("StreetProps",meshes,0);
                for(int i=0;i<buffers.Length;i++) buffers[i]=new Matrix4x4[Batch];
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
        }

        public void Submit(Camera camera)
        {
            if(sites.Count==0) return;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            var eye=camera.transform.position;
            foreach(var site in sites)
            {
                int i=site.model;
                float distance=(site.point-eye).sqrMagnitude;
                if(i==Pole && distance>450*450) continue;
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(site.point+Vector3.up*5,Vector3.one*16))) continue;
                if(i<Pole && distance>185*185) i+=Distant;
                buffers[i][counts[i]++]=site.matrix;
                if(counts[i]==Batch) Flush(i);
            }
            for(int i=0;i<counts.Length;i++) if(counts[i]>0) Flush(i);
        }

        void Flush(int i)
        {
            if(instanced) Graphics.RenderMeshInstanced(draw,meshes[i],0,buffers[i],counts[i]);
            else for(int j=0;j<counts[i];j++) Graphics.RenderMesh(draw,meshes[i],0,buffers[i][j]);
            counts[i]=0;
        }

        public void Dispose()
        {
            foreach(var mesh in meshes) if(mesh) Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
