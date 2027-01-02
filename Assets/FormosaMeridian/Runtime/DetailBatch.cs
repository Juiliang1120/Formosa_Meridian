using UnityEngine;
using UnityEngine.Rendering;

namespace FormosaMeridian.Foundation
{
    // Reuse the same storage for each draw. The signed cutoff selects opposite
    // halves of the screen-space mask on the two models sharing a transform.
    internal sealed class DetailBatch
    {
        static readonly int Fade=Shader.PropertyToID("_DetailFade");
        readonly Matrix4x4[] matrices;
        readonly float[] cutoffs;
        readonly Mesh mesh;
        readonly RenderParams draw;
        readonly bool instanced;
        int count;

        public DetailBatch(Material material,Mesh mesh,int capacity,MaterialPropertyBlock properties=null)
        {
            this.mesh=mesh;
            instanced=material.enableInstancing;
            matrices=new Matrix4x4[capacity];
            cutoffs=new float[capacity];
            draw=new RenderParams(material) { matProps=properties ?? new MaterialPropertyBlock(),
                shadowCastingMode=ShadowCastingMode.Off, lightProbeUsage=LightProbeUsage.Off };
        }

        public void Clear() => count=0;

        public void Add(in Matrix4x4 matrix,float cutoff)
        {
            if(count==matrices.Length) { Submit(); Clear(); }
            matrices[count]=matrix;
            cutoffs[count++]=cutoff;
        }

        public void Submit()
        {
            if(count==0) return;
            if(instanced)
            {
                draw.matProps.SetFloatArray(Fade,cutoffs);
                Graphics.RenderMeshInstanced(draw,mesh,0,matrices,count);
            }
            else for(int i=0;i<count;i++)
            {
                draw.matProps.SetFloat(Fade,cutoffs[i]);
                Graphics.RenderMesh(draw,mesh,0,matrices[i]);
            }
        }
    }
}
