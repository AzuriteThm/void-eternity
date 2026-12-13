using System.Collections.Generic;
using InfinityCreating.View;
using UnityEngine;
namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        sealed class IcSkinBake{public Texture2D texture;public int mark=-1;}
        readonly Dictionary<string,IcSkinBake> icSkinBakes=new Dictionary<string,IcSkinBake>();
        void DrawIcNote(string normal,NoteSkinView.Part part,int frame,float x,float y,float sx=1,float sy=1,float alpha=1,int? skinId=null)
        {
            int selectedSkin=skinId??icNoteSkins.Skin;
            float mix=frame==0?icNoteSkins.AllisonMix:0;
            if(icScene==null || selectedSkin==0 && mix<=0){NativeSprite(normal,frame,x,y,sx,sy,alpha);return;}
            var source=icNoteSkins.Select(icScene.Skin,selectedSkin,part,frame,null);
            var target=mix>0?icNoteSkins.Select(icScene.Skin,4,part,frame,null):null;
            if(target!=null && (mix>=1 || part==NoteSkinView.Part.Mine || part==NoteSkinView.Part.BumperMine))source=target;
            else if(target!=null)
            {
                // The original bakes Allison into the normal frame's bounds,
                // updating only when its eight-bit blend mark changes.
                string key=normal+"_"+frame;if(!icSkinBakes.TryGetValue(key,out var bake))icSkinBakes[key]=bake=new IcSkinBake();
                int mark=Mathf.RoundToInt(mix*255);var baseImage=gameplayFrames[normal][frame];
                if(bake.mark!=mark)
                {
                    if(bake.texture==null)bake.texture=new Texture2D(baseImage.width,baseImage.height,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
                    var overlay=art[target.texture.name];var pixels=baseImage.GetPixels();
                    for(int row=0;row<baseImage.height;row++)for(int col=0;col<baseImage.width;col++)
                    {
                        int tx=col+(overlay.width-baseImage.width)/2,ty=row+(overlay.height-baseImage.height)/2;
                        if(tx<0 || ty<0 || tx>=overlay.width || ty>=overlay.height)continue;
                        int at=row*baseImage.width+col;var a=pixels[at];var b=overlay.GetPixel(tx,ty);float ba=b.a*mix,oa=ba+a.a*(1-ba);
                        pixels[at]=oa<=0?Color.clear:new Color((b.r*ba+a.r*a.a*(1-ba))/oa,(b.g*ba+a.g*a.a*(1-ba))/oa,(b.b*ba+a.b*a.a*(1-ba))/oa,oa);
                    }
                    bake.texture.SetPixels(pixels);bake.texture.Apply();bake.mark=mark;
                }
                var info=gameplaySprites[normal];GUI.color=new Color(1,1,1,alpha*noteOpacity);
                PixelCanvas.DrawTexture(new Rect(x-info.originX*sx,y-info.originY*sy,bake.texture.width*sx,bake.texture.height*sy),bake.texture);GUI.color=Color.white;return;
            }
            if(source==null){NativeSprite(normal,frame,x,y,sx,sy,alpha);return;}
            string image=source.texture.name;int suffix=image.LastIndexOf('_');
            if(suffix>0 && int.TryParse(image.Substring(suffix+1),out int sourceFrame) && gameplaySprites.ContainsKey(image.Substring(0,suffix)))
            {NativeSprite(image.Substring(0,suffix),sourceFrame,x,y,sx,sy,alpha);return;}
            GUI.color=new Color(1,1,1,alpha*noteOpacity);
            PixelCanvas.DrawTexture(new Rect(x-source.pivot.x*sx,y-(source.rect.height-source.pivot.y)*sy,source.rect.width*sx,source.rect.height*sy),source.texture);
            GUI.color=Color.white;
        }
        void DisposeIcSkins(){foreach(var bake in icSkinBakes.Values)if(bake.texture!=null)UnityEngine.Object.Destroy(bake.texture);icSkinBakes.Clear();}
        void DrawNativeStageLines(double timeMs)
        {
            if(icTimeline?.ObjectName!="obj_stargazers_gimmick")return;
            for(int i=0;i<5;i++)
            {
                string track="sg_lanelines"+System.Math.Abs(i-2);
                NativeSprite("sp_stargazers_lanelines",0,114+23*i,144,sy:(float)InfinityCreating.Play.ModRead.At(icMods,icTimeline,track,timeMs,0));
            }
            NativeSprite("sp_stargazers_judgeline",0,160,144,sx:(float)InfinityCreating.Play.ModRead.At(icMods,icTimeline,"sg_judgeline",timeMs,0));
        }
    }
}
