using System;
using UnityEngine;

namespace VisionStarchasers
{
    // Background effects retain their own 320x180 surfaces; the final hybrid
    // canvas composites these with pixel UI and full-resolution GUI artwork.
    public sealed class NativeBackgroundRenderer : IDisposable
    {
        static readonly int RadiusId=Shader.PropertyToID("_GlowRadius"),EnabledId=Shader.PropertyToID("_GlowEnabled");
        static readonly int[] StageIds={Shader.PropertyToID("_Stage1"),Shader.PropertyToID("_Stage2"),Shader.PropertyToID("_Stage3"),Shader.PropertyToID("_Stage4"),Shader.PropertyToID("_Stage5")};
        Material material;
        readonly Texture2D raw;
        Texture2D fallback;
        readonly RenderTexture[] stages=new RenderTexture[5];
        RenderTexture output;
        readonly byte[][] particleFrames=new byte[4][];
        readonly float[] jacket=new float[320*180*3];
        readonly byte[] pixels=new byte[320*180*4];
        readonly Color32[] upload=new Color32[320*180];
        IcAmbientState state;
        public InfinityCreating.VsmTimeline Timeline;
        double renderedTime=double.NaN;
        int renderedDensity=-1;
        bool renderedGlow;
        Texture2D preparedJacket;
        public bool GlowAvailable=>material!=null;
        public string Status=>GlowAvailable?"":"Background glow unavailable; basic background is active.";
        public NativeBackgroundRenderer(Texture2D[] diamondFrames,Func<Shader> shaderLoader=null)
        {
            raw=new Texture2D(320,180,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<4;i++)particleFrames[i]=TopLeftBytes(diamondFrames[i]);
            try
            {
                var shader=shaderLoader!=null?shaderLoader():Resources.Load<Shader>("Vision/NativeBackgroundGlow");
                if(shader==null || !shader.isSupported)throw new InvalidOperationException("Native background shader is missing or unsupported.");
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                for(int i=0;i<5;i++)stages[i]=Surface(RenderTextureReadWrite.Linear,"Native background glow "+i);
                output=Surface(RenderTextureReadWrite.sRGB,"Native background display");
                material.SetVector("_NativeTexel",new Vector4(1f/320,1f/180,0,0));
            }
            catch(Exception error){DisableGlow(error);}
        }
        static RenderTexture Surface(RenderTextureReadWrite colorSpace,string name)
        {
            var texture=new RenderTexture(320,180,0,RenderTextureFormat.ARGB32,colorSpace)
            {name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,antiAliasing=1,useMipMap=false};
            if(!texture.Create())
            {DestroyResource(texture);throw new InvalidOperationException("Could not allocate native background surface.");}
            return texture;
        }
        static byte[] TopLeftBytes(Texture2D texture)
        {
            var colors=texture.GetPixels32();var bytes=new byte[colors.Length*4];
            for(int y=0;y<texture.height;y++)for(int x=0;x<texture.width;x++)
            {
                var c=colors[(texture.height-1-y)*texture.width+x];int at=(y*texture.width+x)*4;
                bytes[at]=c.r;bytes[at+1]=c.g;bytes[at+2]=c.b;bytes[at+3]=c.a;
            }
            return bytes;
        }
        public void Reset(Texture2D artwork,double startTime,int seed)
        {
            state=new IcAmbientState(startTime,Timeline);renderedTime=double.NaN;
            PrepareJacket(artwork);
        }
        public void PrepareJacket(Texture2D artwork)
        {
            if(preparedJacket==artwork)return;
            preparedJacket=artwork;
            // draw_sprite_stretched(-50,-50,420,268), with bilinear filtering.
            // Read raw source bytes to perform the original gamma-space blend;
            // Unity's display conversion happens once, in the final shader pass.
            var source=artwork.GetPixels32();int width=artwork.width,height=artwork.height;
            for(int y=0;y<180;y++)for(int x=0;x<320;x++)
            {
                float sx=NativeBackgroundMath.JacketU(x)*width-.5f,sy=(1-NativeBackgroundMath.JacketV(y))*height-.5f;
                int x0=Mathf.Clamp((int)Math.Floor(sx),0,width-1),y0=Mathf.Clamp((int)Math.Floor(sy),0,height-1);
                int x1=Math.Min(x0+1,width-1),y1=Math.Min(y0+1,height-1);
                float fx=sx-(float)Math.Floor(sx),fy=sy-(float)Math.Floor(sy);
                Color a=source[y0*width+x0],b=source[y0*width+x1],c=source[y1*width+x0],d=source[y1*width+x1];
                Color tint=Color.Lerp(Color.Lerp(a,b,fx),Color.Lerp(c,d,fx),fy);int at=(y*320+x)*3;
                jacket[at]=tint.r;jacket[at+1]=tint.g;jacket[at+2]=tint.b;
            }
        }
        public Texture Render(double now,int density,bool glow)
        {
            if(state==null)throw new InvalidOperationException("Background was not initialized for a song.");
            if(now==renderedTime && density==renderedDensity && glow==renderedGlow)
            {if(GlowAvailable && output.IsCreated())return output;if(!GlowAvailable && fallback!=null)return fallback;}
            state.Advance(now,density);
            NativeBackgroundMath.Rasterize(state.Particles,now,particleFrames,jacket,pixels);
            for(int y=0;y<180;y++)for(int x=0;x<320;x++)
            {
                int src=(y*320+x)*4;upload[(179-y)*320+x]=new Color32(pixels[src],pixels[src+1],pixels[src+2],255);
            }
            renderedTime=now;renderedDensity=density;renderedGlow=glow;
            if(!GlowAvailable)return UploadFallback();
            raw.SetPixels32(upload);raw.Apply(false,false);
            var target=RenderTexture.active;bool srgb=GL.sRGBWrite;
            Exception failure=null;
            try
            {
                GL.sRGBWrite=false;
                if(glow)
                {
                    Texture input=raw;
                    for(int i=0;i<5;i++)
                    {
                        if(!stages[i].IsCreated() && !stages[i].Create())throw new InvalidOperationException("Background glow surface was lost.");
                        material.SetFloat(RadiusId,NativeBackgroundMath.GlowRadii[i]);
                        Graphics.Blit(input,stages[i],material,0);input=stages[i];
                        material.SetTexture(StageIds[i],stages[i]);
                    }
                }
                material.SetFloat(EnabledId,glow?1:0);
                if(!output.IsCreated() && !output.Create())throw new InvalidOperationException("Background display surface was lost.");
                GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
                Graphics.Blit(raw,output,material,1);
            }
            catch(Exception error){failure=error;}
            finally
            {
                RenderTexture.active=target;
                GL.Viewport(new Rect(0,0,target!=null?target.width:Screen.width,target!=null?target.height:Screen.height));
                GL.sRGBWrite=srgb;
            }
            if(failure!=null){DisableGlow(failure);return UploadFallback();}
            return output;
        }
        Texture UploadFallback()
        {
            // A regular sRGB texture displays the same CPU-composited base
            // without requiring any custom shader or offscreen render surfaces.
            if(fallback==null)fallback=new Texture2D(320,180,TextureFormat.RGBA32,false,false)
                {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            fallback.SetPixels32(upload);fallback.Apply(false,false);return fallback;
        }
        void DisableGlow(Exception error)
        {ReleaseGpu();Debug.LogWarning("Background glow disabled for this session: "+error.Message);}
        void ReleaseGpu()
        {
            for(int i=0;i<stages.Length;i++)if(stages[i]!=null)
            {stages[i].Release();DestroyResource(stages[i]);stages[i]=null;}
            if(output!=null){output.Release();DestroyResource(output);output=null;}
            if(material!=null){DestroyResource(material);material=null;}
        }
        static void DestroyResource(UnityEngine.Object value)
        {if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
        public void Dispose()
        {
            ReleaseGpu();
            if(raw!=null)DestroyResource(raw);
            if(fallback!=null)DestroyResource(fallback);
        }
    }
}
