using System;
using UnityEngine;

namespace VisionStarchasers
{
    public sealed class OptionsBackdropRenderer:IDisposable
    {
        readonly Material material;
        readonly RenderTexture source,output;
        readonly Texture2D pattern,noise;
        long frame=-1;
        public OptionsBackdropRenderer(Texture2D pattern,Texture2D noise)
        {
            this.pattern=pattern;this.noise=noise;
            var shader=Resources.Load<Shader>("VoidEternity/OptionsBackdrop");
            if(shader==null||!shader.isSupported)throw new InvalidOperationException("Original options background shader unavailable");
            material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            noise.wrapMode=TextureWrapMode.Repeat;noise.filterMode=FilterMode.Bilinear;
            material.SetTexture("_Noise",noise);
            source=Surface();output=Surface();
        }
        static RenderTexture Surface()
        {
            var rt=new RenderTexture(320,180,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            if(!rt.Create())throw new InvalidOperationException("Options background surface unavailable");return rt;
        }
        public Texture Render(double seconds)
        {
            long tick=(long)Math.Floor(Math.Max(0,seconds)*60);if(tick==frame)return output;frame=tick;
            var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;
            try
            {
                GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
                material.SetFloat("_Seconds",(float)(tick/60.0));
                Graphics.Blit(pattern,source,material,0);Graphics.Blit(source,output,material,1);return output;
            }
            finally{RenderTexture.active=previous;GL.sRGBWrite=srgb;GL.Viewport(new Rect(0,0,previous==null?Screen.width:previous.width,previous==null?Screen.height:previous.height));}
        }
        public void Dispose(){source.Release();output.Release();UnityEngine.Object.Destroy(source);UnityEngine.Object.Destroy(output);UnityEngine.Object.Destroy(material);}
    }
}
