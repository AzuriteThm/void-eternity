using System;
using UnityEngine;

namespace VisionStarchasers
{
    public sealed class SoundscanBackdropRenderer:IDisposable
    {
        readonly SoundscanBackdrop fallback;
        Material material;RenderTexture boxes,output;Texture2D cpu;
        readonly byte[] pixels=new byte[320*180*4];readonly Color32[] upload=new Color32[320*180];
        long frame=-1;int mode=-1;
        public bool GpuAvailable=>material!=null;
        public SoundscanBackdropRenderer(byte[] palette)
        {
            fallback=new SoundscanBackdrop(palette);
            var shader=Resources.Load<Shader>("Vision/SoundscanBackdrop");
            if(shader==null || !shader.isSupported){Debug.LogWarning("Soundscan background uses its CPU fallback.");return;}
            material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            for(int i=0;i<3;i++)material.SetVector("_Palette"+i,new Vector4(palette[i*4]/255f,palette[i*4+1]/255f,palette[i*4+2]/255f,1));
            boxes=Surface(RenderTextureReadWrite.Linear);output=Surface(RenderTextureReadWrite.sRGB);
        }
        static RenderTexture Surface(RenderTextureReadWrite space)
        {var rt=new RenderTexture(320,180,0,RenderTextureFormat.ARGB32,space){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};if(!rt.Create())throw new InvalidOperationException("Soundscan background surface failed");return rt;}
        public Texture Render(double seconds,int paletteMode=0)
        {
            long now=(long)Math.Floor(Math.Max(0,seconds)*60);if(now==frame && mode==paletteMode)return material!=null?(Texture)output:cpu;
            frame=now;mode=paletteMode;double time=now/60.0;
            if(material!=null)
            {
                var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;
                try
                {
                    if(!boxes.IsCreated())boxes.Create();if(!output.IsCreated())output.Create();
                    material.SetFloat("_Seconds",(float)time);material.SetFloat("_Phase",(float)(time*2%(2*Math.PI)));material.SetFloat("_PaletteMode",paletteMode);
                    GL.sRGBWrite=false;Graphics.Blit(Texture2D.whiteTexture,boxes,material,0);
                    GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;Graphics.Blit(boxes,output,material,1);return output;
                }
                finally{RenderTexture.active=previous;GL.Viewport(new Rect(0,0,previous!=null?previous.width:Screen.width,previous!=null?previous.height:Screen.height));GL.sRGBWrite=srgb;}
            }
            if(cpu==null)cpu=new Texture2D(320,180,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            fallback.Render(time,pixels,paletteMode);
            for(int y=0;y<180;y++)for(int x=0;x<320;x++){int i=(y*320+x)*4;upload[(179-y)*320+x]=new Color32(pixels[i],pixels[i+1],pixels[i+2],255);}
            cpu.SetPixels32(upload);cpu.Apply();return cpu;
        }
        public void Dispose()
        {if(boxes!=null){boxes.Release();UnityEngine.Object.Destroy(boxes);}if(output!=null){output.Release();UnityEngine.Object.Destroy(output);}if(cpu!=null)UnityEngine.Object.Destroy(cpu);if(material!=null)UnityEngine.Object.Destroy(material);}
    }
}
