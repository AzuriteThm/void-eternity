using System;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public sealed partial class NativeFilterStack
    {
        bool NativeTvEnabled()
        {
            if(!StoryRoom)return false;
            if(obj!="obj_stopmotion_gimmick"&&obj!="obj_self_gimmick")return false;
            bool enabled=true;
            foreach(var e in timeline.Events)
            {
                if(e.StartMs>time)break;
                if(e.Name=="temporaryshadercreate")enabled=true;
                if(e.Name=="temporaryshaderdestroy"||e.Name=="storycheck2")enabled=false;
            }
            return enabled;
        }
        RenderTexture ApplyOldTv(RenderTexture source,int width,int height)
        {
            if(!NativeTvEnabled())return source;
            bool self=obj=="obj_self_gimmick";int pass=0;
            void Pattern(Material m,string slot,string file,bool repeat=true)
            {var tex=skin.NativeTexture(file+"_0");if(tex==null)throw new System.IO.InvalidDataException("Original TV pattern missing: "+file);tex.wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;m.SetTexture(slot,tex);m.SetFloat(slot+"_Point",0);}
            void Run(string suffix,Action<Material> setup)
            {
                string name="sh_OLDTVFilter_"+suffix;var material=Material(name);material.SetFloat("_MainTex_Point",0);setup(material);
                var target=Surface("tv/"+pass++,width,height);Clear(target);Graphics.Blit(source,target,material);source=target;applied.Add(name);
            }
            // Setup's _oldtv_timer increases by zero in this version. The noise
            // offset and negative kernel therefore stay fixed in the original.
            Run("Noise",m=>
            {
                Pattern(m,"t_texNoise","sprNoise1");Pattern(m,"t_texStatic","sprStatic1");Pattern(m,"t_texDirt","sprNoise1");
                m.SetFloat("f_magnetudeNoise",0);m.SetFloat("f_offsetNoise",0);m.SetFloat("f_magnetudeStatic",.025f*.025f);m.SetFloat("f_magnetudeDirt",0);
            });
            void Composite(float scale)=>Run("Composite",m=>
            {
                m.SetFloat("f_screenWidth",scale/(225f*width/height));m.SetFloat("f_screenHeight",scale/225);
                m.SetFloat("f_distortion",.07f);m.SetFloat("f_artifact",.02f);m.SetFloat("f_fringing",.1f);m.SetFloatArray("a_kernel",new[]{1f,-2f,1f});
            });
            Composite(1);if(self)Composite(.5f);
            Run("Bleeding",m=>{m.SetFloat("f_screenWidth",1/(225f*width/height));m.SetFloat("f_screenHeight",1f/225);m.SetFloat("f_bleeding",.1f);});
            Run("Television",m=>
            {m.SetFloat("f_screenWidth",1/(225f*width/height));m.SetFloat("f_brightness",.1f);m.SetFloat("f_contrast",(1.016f*1.1f)/(1.016f*(1.016f-.1f)));m.SetFloat("f_saturation",0);m.SetFloat("f_sharpness",0);});
            Run("Chromatic",m=>{Pattern(m,"t_texChromatic","sprChromatic1");m.SetFloat("f_magnetudeChromatic",.01f);});
            if(!self)Run("Scanline",m=>{Pattern(m,"t_texScanline","sprScanline1");m.SetFloat("f_screenWidth",width*360f/height);m.SetFloat("f_screenHeight",360);m.SetFloat("f_magnetude",.25f);});
            Run("Tube",m=>{Pattern(m,"t_texMask","sprMaskWide1",false);m.SetFloat("f_magnetudeTube",.2f);});
            return source;
        }
    }
}
