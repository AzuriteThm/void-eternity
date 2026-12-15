using System;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public sealed partial class NativeStageScene
    {
        public NativeChart Native;
        Texture2D picturedPixels;
        Color32[] picturedBuffer,picturedPalette;
        int picturedTick;
        double picturedStart=double.NaN;
        Texture2D lastHours;
        int lastHoursSeed=int.MinValue;
        Material Blend(ref Material material,UnityEngine.Rendering.BlendMode source,UnityEngine.Rendering.BlendMode destination)
        {
            if(material==null)
            {material=new Material(Resources.Load<Shader>("ICPlayer/NativeSceneBlend"));material.SetInt("_SrcBlend",(int)source);material.SetInt("_DstBlend",(int)destination);}
            return material;
        }
        Material InverseSprite=>Blend(ref inverseSprite,UnityEngine.Rendering.BlendMode.OneMinusDstColor,UnityEngine.Rendering.BlendMode.Zero);
        Material MultiplySprite=>Blend(ref multiplySprite,UnityEngine.Rendering.BlendMode.DstColor,UnityEngine.Rendering.BlendMode.Zero);
        Material XorSprite=>Blend(ref xorSprite,UnityEngine.Rendering.BlendMode.OneMinusDstColor,UnityEngine.Rendering.BlendMode.OneMinusSrcColor);
        double Historical(string name,double time,double fallback)
        {
            var value=Native?.Stage?.initialMods==null?null:Array.Find(Native.Stage.initialMods,m=>m.name==name);
            value??=Native?.Stages?.initialMods==null?null:Array.Find(Native.Stages.initialMods,m=>m.name==name);
            return timeline.ValueAt(name,time,value?.value??fallback);
        }
        void DrawNativeRoomOverlay()
        {
            // o_noteoverlay exists in Last Wish's room, not the base gameplay
            // room. Its legacy VSM channel has no draw target in the latter.
            if(definition?.room=="scene_gameplay_lastwish")Sprite("sp_noteoverlay",0,0,0,1,1,0,new Color(1,1,1,V("noteoverlayalp",1)),600);
        }
        void DrawSekaisenJacket()
        {
            var sprite=skin.NativeSprite("sp_sekaisen_jacket_"+skin.NativeFrame("sp_sekaisen_jacket",(int)V("sekaisen_jacket")));if(sprite==null)return;
            float sx=320/sprite.rect.width,sy=180/sprite.rect.height;
            var renderer=Next(sprite,sprite.pivot.x*sx,(sprite.rect.height-sprite.pivot.y)*sy,sx,sy,0,Color.white,852);
            if(renderer!=null)renderer.sharedMaterial=MultiplySprite;
        }
        void DrawPicturedPixels()
        {
            float value=V("1_glitch");if(value<=0||value>1){picturedStart=double.NaN;return;}
            var trigger=LastEvent("1_glitch");double start=trigger?.StartMs??0;
            if(picturedPixels==null)
            {
                picturedPixels=new Texture2D(320,180,TextureFormat.RGBA32,false){name="Native Pictured random pixels",filterMode=FilterMode.Point};
                picturedBuffer=new Color32[320*180];picturedPalette=new Color32[3];
                for(int i=0;i<3;i++)picturedPalette[i]=skin.NativeTexture("sp_pictured_pixel_"+i).GetPixel(0,0);
            }
            int tick=(int)Math.Floor((ms-start)*.12);
            bool changed=false;
            if(start!=picturedStart||tick<picturedTick)
            {Array.Clear(picturedBuffer,0,picturedBuffer.Length);picturedTick=0;picturedStart=start;changed=true;}
            while(picturedTick<=tick)
            {
                for(int i=0;i<90;i++)
                {
                    int seed=picturedTick*5017+i*31,x=(int)R(seed,0,320),y=(int)R(seed+1,0,180);
                    for(int j=0;j<4;j++)
                    {
                        int px=x+(j&1),py=y+(j>>1);
                        if(px<320&&py<180)picturedBuffer[(179-py)*320+px]=picturedPalette[Hash(seed+j+2)%3];
                    }
                }
                picturedTick++;changed=true;
            }
            if(changed){picturedPixels.SetPixels32(picturedBuffer);picturedPixels.Apply(false);}
            DisplaySceneTexture("@pictured-pixels",picturedPixels,-1400);
        }
        void DrawLastHoursChecker()
        {
            float alpha=V("lasthours_checker_alpha");if(alpha<=0)return;
            var set=LastEvent("lasthours_checker_set");int seed=set?.Order??0;
            if(lastHours==null||lastHoursSeed!=seed)
            {
                lastHoursSeed=seed;lastHours??=new Texture2D(40,22,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
                var pixels=new Color32[40*22];float threshold=(float)Historical("lasthours_checker_chance",set?.StartMs??0,0);
                for(int y=0;y<22;y++)for(int x=0;x<40;x++)pixels[(21-y)*40+x]=R(seed*7+x*31+y*41,0,100)>=threshold?new Color32(255,0,0,255):new Color32(0,0,0,0);
                lastHours.SetPixels32(pixels);lastHours.Apply();
            }
            Paint(lastHours,new Rect(0,0,320,176),new Color(1,1,1,alpha));
        }
        void PaintBlend(Texture texture,Rect rect,Color color,Material material)
        {if(texture!=null&&color.a>0)Graphics.DrawTexture(rect,texture,new Rect(0,0,1,1),0,0,0,0,color,material);}
        void InverseMaskSprite(string name,int frame,float x,float y,float scale,float angle,float alpha)
        {
            var sprite=skin.NativeSprite(name+"_"+skin.NativeFrame(name,frame));if(sprite==null||alpha<=0)return;
            GL.PushMatrix();
            try
            {
                GL.MultMatrix(Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,-angle),new Vector3(scale,scale,1)));
                PaintBlend(sprite.texture,new Rect(-sprite.pivot.x,-(sprite.rect.height-sprite.pivot.y),sprite.rect.width,sprite.rect.height),new Color(1,1,1,Mathf.Clamp01(alpha)),InverseSprite);
            }
            finally{GL.PopMatrix();}
        }
        void DrawChorusFireworks()
        {
            int serial=0;
            foreach(var e in timeline.Events)
            {
                if(e.Name!="chorus_firework")continue;int side=serial++%2;
                float age=(float)((ms-e.StartMs)/1000);if(age<0||age>2.34f)continue;
                int seed=e.Order*29;float x=Mathf.Floor(R(seed,10,105))+206*side,end=Mathf.Floor(R(seed+1,20,91));
                if(age<.34f)
                {float t=age/.34f,curve=t*(2-t);InverseMaskSprite("sp_sc_firework_star",0,x,Mathf.Lerp(190,end,curve),Mathf.Lerp(2,1,curve),360*curve,Mathf.Lerp(2.6f,.2f,t));}
                else for(int i=0;i<30;i++)
                {
                    int s=seed+i*79;float t=age-.34f,direction=R(s+2,0,360)*Mathf.Deg2Rad,speed=R(s+3,2.8f,4.8f)*60;
                    InverseMaskSprite("sp_sc_firework_particle",(int)(Hash(s+4)%4),x+Mathf.Cos(direction)*speed*t,end-Mathf.Sin(direction)*speed*t,1,0,t);
                }
            }
        }
        void DrawChorusDust()
        {
            int density=Play.BackgroundParticleField.ParticlesPerEmission(Density);if(density==0)return;
            foreach(var e in timeline.Events)
            {
                bool left=e.Name=="chorus_satalli_alli_particles",right=e.Name=="chorus_satalli_sat_particles";if(!left&&!right)continue;
                float age=(float)((ms-e.StartMs)/1000);if(age<0)continue;
                for(int i=0;i<(int)e.To*density;i++)
                {
                    int seed=e.Order*79+i*7;float speed=R(seed,0,4)*60,x=left?-10+speed*age:330-speed*age;
                    if(x>=120&&x<=200||left&&x>120||right&&x<200)continue;
                    var texture=skin.NativeTexture("sp_dust_"+(Hash(seed+1)%4));PaintBlend(texture,new Rect(x-4,Mathf.Floor(R(seed+2,5,76))-4,9,9),Color.white,XorSprite);
                }
            }
        }
        void DisposeNativeDetails()
        {
            if(picturedPixels!=null)UnityEngine.Object.Destroy(picturedPixels);
            if(lastHours!=null)UnityEngine.Object.Destroy(lastHours);
        }
    }
}
