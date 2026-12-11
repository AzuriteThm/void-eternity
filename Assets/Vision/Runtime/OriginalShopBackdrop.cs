using System;
using System.Collections.Generic;
using UnityEngine;
using InfinityCreating.Play;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        // scene_newstore's depth-50 particles sit behind all GUI elements.
        struct ShopParticle {public float x,y,vx,vy;public int frame;public double born;}
        readonly List<ShopParticle> shopParticles=new List<ShopParticle>(96);
        readonly System.Random shopParticleRandom=new System.Random();
        readonly Color32[] shopBackgroundPixels=new Color32[320*180];
        Color32[] shopGradientPixels,shopCheckerPixels;
        readonly Color32[][] shopParticlePixels=new Color32[6][];
        Texture2D shopBackground;
        readonly Dictionary<string,Color32[]> shopRasterPixels=new Dictionary<string,Color32[]>();
        double shopParticleDue;
        int shopBackdropFrame=-1;
        void LoadShopBackdrop()
        {
            shopGradientPixels=art["sp_newstore_gradient2_0"].GetPixels32();
            shopCheckerPixels=art["sp_newstore_checker_0"].GetPixels32();
            for(int i=0;i<6;i++)shopParticlePixels[i]=art["pt_dollar_"+i].GetPixels32();
            shopBackground=new Texture2D(320,180,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        }
        void ResetShopParticles(){shopParticles.Clear();shopParticleDue=Now+.05;shopBackdropFrame=-1;}
        void UpdateShopParticles()
        {
            double now=Now;
            shopParticles.RemoveAll(p=>now-p.born>=2);
            // Skip expired emissions after an editor stall or a suspended window.
            if(shopParticleDue<now-2)shopParticleDue=now-2;
            int count=BackgroundParticleField.ParticlesPerEmission(profile.backgroundParticles);
            while(now>=shopParticleDue)
            {
                for(int i=0;i<count;i++)shopParticles.Add(new ShopParticle{
                    x=shopParticleRandom.Next(321),y=shopParticleRandom.Next(181),
                    vx=(float)(shopParticleRandom.NextDouble()*60-30),vy=(float)(shopParticleRandom.NextDouble()*60-30),
                    frame=shopParticleRandom.Next(7)%6,born=shopParticleDue});
                shopParticleDue+=.05;
            }
        }
        void DrawShopBackdrop()
        {
            if(shopBackdropFrame!=Time.frameCount)
            {
                shopBackdropFrame=Time.frameCount;
                int scroll=(int)Math.Floor((Now-shopEpoch)*60)%64;
                Color32 tint=shopColor;
                for(int y=0;y<180;y++)for(int x=0;x<320;x++)
                {
                    var g=shopGradientPixels[(179-y)*320+x];
                    var c=shopCheckerPixels[(63-(y+scroll)%64)*64+x%64];
                    float shade=(255-c.a)/(255f*255f);
                    shopBackgroundPixels[(179-y)*320+x]=new Color32((byte)Mathf.RoundToInt(g.r*tint.r*shade),
                        (byte)Mathf.RoundToInt(g.g*tint.g*shade),(byte)Mathf.RoundToInt(g.b*tint.b*shade),255);
                }
                foreach(var p in shopParticles)
                {
                    float age=(float)(Now-p.born);if(age<0 || age>=2)continue;
                    int left=(int)Math.Floor(p.x+p.vx*age)-4,top=(int)Math.Floor(p.y+p.vy*age)-4;
                    if(left < -54 || left>366 || top < -54 || top>226)continue;
                    for(int y=0;y<9;y++)for(int x=0;x<9;x++)
                    {
                        int dx=left+x,dy=top+y;if(dx<0 || dx>=320 || dy<0 || dy>=180)continue;
                        var ink=shopParticlePixels[p.frame][(8-y)*9+x];float a=ink.a/255f*(1-age*.5f);
                        int at=(179-dy)*320+dx;var bg=shopBackgroundPixels[at];
                        shopBackgroundPixels[at]=new Color32((byte)Mathf.RoundToInt(bg.r+(ink.r-bg.r)*a),
                            (byte)Mathf.RoundToInt(bg.g+(ink.g-bg.g)*a),(byte)Mathf.RoundToInt(bg.b+(ink.b-bg.b)*a),255);
                    }
                }
                CompositeShopCards();
                if(shopTab==0)
                {
                    var song=Array.Find(catalog.songs,s=>s.id==ShopItem.songId);var label=art["sp_newstore_difflabel_0"];
                    if(!shopRasterPixels.TryGetValue("level",out var labelPixels))shopRasterPixels["level"]=labelPixels=label.GetPixels32();
                    for(int slot=0;slot<4;slot++)if(Array.Exists(song.charts,c=>MenuSlot(c)==slot))
                        CompositeShopImage(label,labelPixels,36,126+10*slot);
                }
                // Source blends in gamma space; uploading the composed opaque
                // background avoids Unity Linear blending brightening its checker/particles.
                shopBackground.SetPixels32(shopBackgroundPixels);shopBackground.Apply(false);
            }
            PixelCanvas.DrawTexture(new Rect(0,0,320,180),shopBackground);
        }
        void CompositeShopImage(Texture2D image,Color32[] pixels,int left,int top,float opacity=1,int clipTop=0)
        {
            for(int y=Math.Max(0,clipTop-top);y<image.height && top+y<180;y++)
                for(int x=Math.Max(0,-left);x<image.width && left+x<320;x++)
                {
                    var ink=pixels[(image.height-1-y)*image.width+x];float a=ink.a/255f*opacity;if(a<=0)continue;
                    int at=(179-top-y)*320+left+x;var bg=shopBackgroundPixels[at];
                    shopBackgroundPixels[at]=new Color32((byte)Mathf.RoundToInt(bg.r+(ink.r-bg.r)*a),
                        (byte)Mathf.RoundToInt(bg.g+(ink.g-bg.g)*a),(byte)Mathf.RoundToInt(bg.b+(ink.b-bg.b)*a),255);
                }
        }
        void ShopCardText(string value,int x,int y,Color color,int align=0,Color? bottom=null)
        {
            Color last=bottom??color;float alpha=color.a;color.a=last.a=1;
            string key=value+"/"+color+"/"+last;
            if(!shopTextCache.TryGetValue(key,out var image))
            {image=MenuFont.GradientText(value,color,color,last,last,paddedGlyphGradient:true);shopTextCache[key]=image;}
            if(!shopRasterPixels.TryGetValue(key,out var pixels))shopRasterPixels[key]=pixels=image.GetPixels32();
            CompositeShopImage(image,pixels,x-(align==2?image.width:align==1?image.width/2:0),y,alpha,47);
        }
        void ShopCardWrap(string value,int x,int y,int width,Color color,bool centered=false)
        {
            var lines=new List<string>();string line="";
            foreach(string word in value.Split(' '))
            {
                string next=line==""?word:line+" "+word;
                if(MenuFont.Metrics.Measure(next)>width && line!=""){lines.Add(line);line=word;}else line=next;
            }
            if(line!="")lines.Add(line);
            if(centered)y-=(MenuFont.Metrics.Data.lineHeight+10*(lines.Count-1))/2;
            for(int row=0;row<lines.Count;row++)ShopCardText(lines[row],x,y+row*10,color,centered?1:0);
        }
        void CompositeShopCards()
        {
            if(shopTab==2)return;
            var items=shopTab==0?shopSongs:shopOutfits;var frame=art["sp_newstore_object_0"];
            if(!shopRasterPixels.TryGetValue("card",out var framePixels))shopRasterPixels["card"]=framePixels=frame.GetPixels32();
            int x=Mathf.FloorToInt(148-10*shopTabDirection*(1-EaseOutQuint((Now-shopTabEpoch)/.75)));
            for(int i=0;i<items.Length;i++)
            {
                int y=Mathf.FloorToInt(62+60*i+shopOffset);if(y+53<47 || y>=180)continue;
                float alpha=i==ShopCursor?1:.5f;CompositeShopImage(frame,framePixels,x,y,alpha,47);
                bool owned=ShopLogic.Owned(profile,items[i]),available=ShopLogic.Available(profile,items[i],shopCatalog);
                var white=new Color(1,1,1,alpha);
                if(shopTab==0)
                {
                    if(owned)ShopCardText("Already unlocked!",x+5,y+4,white);
                    else if(available)
                    {
                        var song=Array.Find(catalog.songs,s=>s.id==items[i].songId);
                        ShopCardWrap(song.title+" / "+song.artist,x+5,y+6,140,white);
                        ShopCardText(song.bpm+" BPM",x+5,y+40,white);
                    }
                    else ShopCardWrap(items[i].hint,x+75,y+26,140,new Color(1,0,0,alpha),true);
                }
                else
                {
                    ShopCardText(available || owned?items[i].title:"???????",x+5,y+4,white);
                    if(owned)ShopCardText("Unlocked!",x+5,y+14,new Color(1,1,0,alpha));
                    else if(available)ShopCardText("Unlockable!",x+5,y+14,new Color(0,1,0,alpha));
                    else ShopCardWrap(items[i].hint,x+5,y+16,130,new Color(1,0,0,alpha));
                }
                if(!owned && (shopTab==1 || available))
                {var top=ShopPriceTop;top.a=alpha;ShopCardText(items[i].cost+" P",x+146,y+40,top,2,ShopPriceBottom);}
            }
        }
    }
}
