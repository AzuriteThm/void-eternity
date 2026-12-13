using System;
using UnityEngine;

namespace InfinityCreating.View
{
    // Explicit mesh streams avoid IMGUI's backbuffer projection when a proxy
    // pass targets its own render texture (including the Unity D3D12 backend).
    static class IcImmediate
    {
        static Mesh mesh;static Material plain;
        public static void Draw(Rect rect,Texture texture,Rect uv,Color tint,Material effect=null,Matrix4x4? transform=null)
        {
            if(texture==null || rect.width<=0 || rect.height<=0)return;
            if(mesh==null)mesh=new Mesh{name="IC offscreen quad",hideFlags=HideFlags.HideAndDontSave};
            if(plain==null)plain=new Material(Resources.Load<Shader>("IC/Surface")){hideFlags=HideFlags.HideAndDontSave};
            var matrix=transform??Matrix4x4.identity;var vertices=new[]{new Vector3(rect.xMin,rect.yMin),new Vector3(rect.xMax,rect.yMin),new Vector3(rect.xMax,rect.yMax),new Vector3(rect.xMin,rect.yMax)};
            for(int i=0;i<4;i++)vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);
            var color=QualitySettings.activeColorSpace==ColorSpace.Linear?tint.linear:tint;
            mesh.Clear();mesh.vertices=vertices;mesh.uv=new[]{new Vector2(uv.xMin,uv.yMax),new Vector2(uv.xMax,uv.yMax),new Vector2(uv.xMax,uv.yMin),new Vector2(uv.xMin,uv.yMin)};
            mesh.colors=new[]{color,color,color,color};mesh.triangles=new[]{0,1,2,0,2,3};
            var mat=effect??plain;mat.SetTexture("_MainTex",texture);
            var target=RenderTexture.active;if(target==null)throw new InvalidOperationException("IC quad requires an offscreen target");
            mat.SetVector("_IcTargetSize",new Vector4(target.width,target.height,SystemInfo.graphicsUVStartsAtTop?-1:1,0));
            bool srgb=GL.sRGBWrite;GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0,target.width,target.height,0);GL.Viewport(new Rect(0,0,target.width,target.height));GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
                if(!mat.SetPass(0))throw new InvalidOperationException("IC effect shader pass unavailable: "+mat.shader.name);
                Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
            }
            finally{GL.PopMatrix();GL.sRGBWrite=srgb;}
        }
    }
}
