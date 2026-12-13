using System;
using InfinityCreating.Play;
using InfinityCreating.View;
using UnityEngine;
namespace VisionStarchasers
{
    // IC's background-only filter depths, rendered without a second camera.
    sealed partial class IcGimmickScene
    {
        BackgroundParticleView particles;
        Material haze,zoom,particleBlur,particleComposite;
        RenderTexture backgroundScene,backgroundFiltered;
        readonly RenderTexture[] particlePasses=new RenderTexture[5];
        public double ChartStartMs;
        public int Density=1;
        public bool BackgroundGlow=true;
        public bool BackgroundComposed=>Active && timeline.ObjectName=="obj_custom_gimmick";
        void InitializeBackground()
        {
            particles=new BackgroundParticleView(root.transform,skin,new[]{skin.Dust(0),skin.Dust(1),skin.Dust(2),skin.Dust(3)});
            haze=new Material(Resources.Load<Shader>("IC/BackgroundHeatHaze"));zoom=new Material(Resources.Load<Shader>("IC/RoomFilters"));
            particleBlur=new Material(Resources.Load<Shader>("IC/FxGlow"));particleComposite=new Material(Resources.Load<Shader>("IC/ParticleGlowComposite"));
        }
        static RenderTexture BackgroundSurface(string name,int width=1280,int height=720)
        {
            var value=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};value.Create();return value;
        }
        public Texture Background(Texture ordinary,double ms,ModValueStore mods,bool distortion,bool jacketGlow)
        {
            if(!BackgroundComposed)return ordinary;
            var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;
            try
            {
                backgroundScene??=BackgroundSurface("IC background composition");backgroundFiltered??=BackgroundSurface("IC background filtered");
                float intensity=(float)ModRead.At(mods,timeline,"fx_particleglow",ms,.5);
                bool glow=BackgroundGlow && Density>0 && intensity>0 && IcCompatibility.Finite(intensity);
                if(glow)
                {
                    var source=Layer(-800,-799,true);glow=source!=null;
                    if(glow)
                    {
                        particleBlur.SetFloat("_GlowGamma",0);Texture input=source;
                        for(int i=0;i<5;i++)
                        {
                            particlePasses[i]??=BackgroundSurface("IC particle glow "+i,320,180);particleBlur.SetFloat("_GlowRadius",NativeBackgroundMath.GlowRadii[i]);
                            Graphics.Blit(input,particlePasses[i],particleBlur,0);particleComposite.SetTexture("_Glow"+(i+1),particlePasses[i]);input=particlePasses[i];
                        }
                        particleComposite.SetFloat("_ParticleGlow",Mathf.Clamp01(intensity));
                    }
                }
                float alpha=Mathf.Clamp01((float)ModRead.At(mods,timeline,"ditortedBG_alp",ms,0)),scale=(float)ModRead.At(mods,timeline,"BG_ditortScale",ms,0),amount=(float)ModRead.At(mods,timeline,"BG_ditortAmount",ms,0);
                int rgb=(int)Math.Round(ModRead.At(mods,timeline,"ditortedBG_col_rgb",ms,0xffffff));
                bool distort=distortion && (alpha!=0 || scale!=0 && amount!=0 || rgb!=0xffffff);
                Graphics.SetRenderTarget(backgroundScene);GL.Clear(false,true,distort?new Color(alpha,alpha,alpha,1):Color.black);
                int depth=distort?(jacketGlow?-700:-490):-300;
                if(distort)particles.UseRawParticles(true);
                try{BackgroundBand(int.MinValue,depth,glow);}
                finally{particles.UseRawParticles(false);}
                if(distort)
                {
                    haze.SetTexture("_NoiseTex",skin.BackgroundHeatHazeNoise());haze.SetTexture("_JacketTex",particles.JacketTexture??Texture2D.whiteTexture);
                    haze.SetColor("_JacketTint",GimmickColorise.TintColor(rgb,1));haze.SetFloat("_HazeScale",scale);haze.SetFloat("_HazeAmount",amount);haze.SetFloat("_HazeTime",(float)(ms/1000));
                    Graphics.Blit(backgroundScene,backgroundFiltered,haze,0);Graphics.Blit(backgroundFiltered,backgroundScene);
                    BackgroundBand(depth,-300,glow);
                }
                float zoomAmount=Proxy.PostProcess.ZoomIntensity;
                if(zoomAmount!=0){zoom.SetFloat("_ZoomIntensity",zoomAmount);Graphics.Blit(backgroundScene,backgroundFiltered,zoom,4);Graphics.Blit(backgroundFiltered,backgroundScene);}
                BackgroundBand(-300,-200,false);return backgroundScene;
            }
            finally{RenderTexture.active=previous;GL.sRGBWrite=srgb;if(previous!=null)GL.Viewport(new Rect(0,0,previous.width,previous.height));}
        }
        void BackgroundBand(int from,int until,bool glow)
        {
            bool insert=glow && from<=-500 && until>-500;
            if(insert){BackgroundLayer(from,-500);Graphics.Blit(Texture2D.whiteTexture,backgroundScene,particleComposite,0);BackgroundLayer(-500,until);}
            else BackgroundLayer(from,until);
        }
        void BackgroundLayer(int from,int until)
        {
            var layer=Layer(from,until);if(layer==null)return;Graphics.SetRenderTarget(backgroundScene);
            IcImmediate.Draw(new Rect(0,0,backgroundScene.width,backgroundScene.height),layer,new Rect(0,0,1,1),Color.white);
        }
        void DisposeBackground()
        {
            foreach(var target in particlePasses)if(target!=null){target.Release();UnityEngine.Object.Destroy(target);}
            foreach(var target in new[]{backgroundScene,backgroundFiltered})if(target!=null){target.Release();UnityEngine.Object.Destroy(target);}
            foreach(var material in new[]{haze,zoom,particleBlur,particleComposite})UnityEngine.Object.Destroy(material);
        }
    }
}
