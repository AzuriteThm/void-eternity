using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        ShopCatalog shopCatalog;
        ShopProduct[] shopSongs,shopOutfits;
        ShopProduct shopDaily;
        int shopTab,shopSongCursor,shopOutfitCursor,shopDiscount;
        bool shopSongFlow;
        double shopEpoch,shopMotionEpoch,shopTabEpoch,shopNoticeUntil;
        float shopFromOffset,shopOffset,shopTabDirection;
        string shopNotice="",profileSavePathOverride=null;
        AudioSource shopMusic;
        DateTime shopDate;
        HudBitmapFont shopHeading;
        Color shopColor,shopFromColor;
        readonly List<string> shopHDCache=new List<string>();
        static readonly Color[] ShopColors={new Color32(0,123,255,255),new Color32(255,0,106,255),new Color32(0,255,153,255)};
        static readonly string[] ShopTabs={"Songs","Outfits","Daily","Songs"};
        static readonly int[,] ShopLevelColors={{16776960,2227968},{16749568,16721408},{27391,255},{16711858,16711752},{12459263,289023}};
        int ShopCursor=>shopTab==1?shopOutfitCursor:shopSongCursor;
        ShopProduct ShopItem=>shopTab==0?shopSongs[shopSongCursor]:shopTab==1?shopOutfits[shopOutfitCursor]:shopDaily;
        void LoadShop()
        {
            shopCatalog=JsonUtility.FromJson<ShopCatalog>(File.ReadAllText(Path.Combine(Root,"shop.json")));
            shopSongs=Array.FindAll(shopCatalog.products,p=>p.kind==0);shopOutfits=Array.FindAll(shopCatalog.products,p=>p.kind==1);
            ShopLogic.ApplyCatalog(catalog,shopCatalog);
            shopHeading=new HudBitmapFont(Path.Combine(Root,"Fonts"),"fnt_superstar");
            LoadShopBackdrop();
            shopMusic=gameObject.AddComponent<AudioSource>();shopMusic.playOnAwake=false;shopMusic.loop=true;
        }
        void OpenShop(bool resume)
        {
            shopSongFlow=false;state=ScreenState.Shop;StopPreview();menuAudio.Stop();shopMusic.Stop();
            if(!resume){shopTab=0;shopSongCursor=shopOutfitCursor=0;shopOffset=0;shopEpoch=Now;}
            shopFromOffset=shopOffset;shopMotionEpoch=Now;shopTabEpoch=Now-.7;shopColor=shopFromColor=ShopColors[shopTab];
            shopNotice="";ResetShopParticles();RefreshDaily();
        }
        void RefreshDaily()
        {shopDate=DateTime.Now.Date;shopDaily=ShopLogic.Daily(shopCatalog,profile,shopDate,out shopDiscount);}
        void SelectShop(int step,bool wrap=true)
        {
            if(shopTab==2)return;
            int count=shopTab==0?shopSongs.Length:shopOutfits.Length;
            int next=wrap?SongMenuLogic.Wrap(ShopCursor+step,count):Mathf.Clamp(ShopCursor+step,0,count-1);
            if(next==ShopCursor)return;
            shopFromOffset=shopOffset;shopMotionEpoch=Now;
            if(shopTab==0)shopSongCursor=next;else shopOutfitCursor=next;
            shopNotice="";MenuSound("sfx_songsel_cursor");StopPreview();
        }
        void ChangeShopTab(int step)
        {
            shopTab=SongMenuLogic.Wrap(shopTab+step,3);shopFromColor=shopColor;shopTabEpoch=Now;shopTabDirection=Math.Sign(step);
            shopOffset=shopFromOffset=-60*ShopCursor;shopMotionEpoch=Now;shopNotice="";StopPreview();MenuSound("sfx_songsel_sweep");
        }
        void UpdateShop()
        {
            UpdateShopParticles();
            if(shopTextCache.Count>150){foreach(var texture in shopTextCache.Values)Destroy(texture);shopTextCache.Clear();shopRasterPixels.Clear();}
            if(DateTime.Now.Date!=shopDate)RefreshDaily();
            shopOffset=Mathf.Lerp(shopFromOffset,-60*ShopCursor,EaseOutQuint((Now-shopMotionEpoch)/(40.0/60)));
            shopColor=Color.Lerp(shopFromColor,ShopColors[shopTab],Mathf.Clamp01((float)((Now-shopTabEpoch)/.7)));
            if(Down(Key.Escape)){StopPreview();shopSongFlow=false;StartMainTransition(ScreenState.MainMenu,-1);return;}
            if(Down(Key.LeftArrow))ChangeShopTab(-1);
            if(Down(Key.RightArrow) || Down(Key.Tab))ChangeShopTab(KeyboardHeld(Key.LeftShift)?-1:1);
            if(Down(Key.UpArrow))SelectShop(-1);
            if(Down(Key.DownArrow))SelectShop(1);
            if(Mouse.current!=null)
            {
                float wheel=Mouse.current.scroll.ReadValue().y;if(Math.Abs(wheel)>.01)SelectShop(wheel<0?1:-1,false);
                if(Mouse.current.leftButton.wasPressedThisFrame)
                {
                    var point=MainMousePosition();
                    if(new Rect(136,15,184,31).Contains(point)){ChangeShopTab(1);return;}
                    if(shopTab==2 && new Rect(179,50,112,128).Contains(point)){ActivateShop();return;}
                    if(shopTab<2 && point.x>=148 && point.x<298 && point.y>=48)
                    {
                        int index=Mathf.FloorToInt((point.y-62-shopOffset)/60);
                        int count=shopTab==0?shopSongs.Length:shopOutfits.Length;
                        if(index>=0 && index<count && point.y<62+index*60+shopOffset+53)
                        {if(index==ShopCursor)ActivateShop();else SelectShop(index-ShopCursor,false);return;}
                    }
                }
            }
            if(Down(Key.Enter))ActivateShop();
        }
        void ActivateShop()
        {
            var item=ShopItem;if(item==null)return;
            if(ShopLogic.Owned(profile,item))
            {if(item.kind==0 && shopTab==0)OpenShopSong(item);else ShopMessage("Already unlocked!",false);return;}
            var result=ShopLogic.Purchase(profile,shopCatalog,item.key,shopTab==2?shopDiscount:0,
                p=>ProfileStore.Save(p,profileSavePathOverride??ProfileStore.FilePath));
            switch(result)
            {
                case PurchaseResult.Purchased:ShopMessage("Unlocked!",true);RebuildMenuEntries();break;
                case PurchaseResult.Insufficient:ShopMessage("Not enough Points",false);break;
                case PurchaseResult.Locked:ShopMessage("Unlock condition not met",false);break;
                case PurchaseResult.SaveFailed:ShopMessage("Could not save. Purchase cancelled.",false);break;
                default:ShopMessage("Already unlocked!",false);break;
            }
        }
        void ShopMessage(string message,bool success)
        {shopNotice=message;shopNoticeUntil=Now+2.5;BootSound(success?"sfx_songsel_beginsong":"buzzer");}
        void OpenShopSong(ShopProduct item)
        {
            int index=Array.FindIndex(catalog.songs,s=>s.id==item.songId);if(index<0)return;
            StopPreview();menuAudio.Stop();shopMusic.Stop();profile.pack=Array.FindIndex(nativePacks,p=>p.key=="all");
            profile.minLevel=0;profile.maxLevel=26;songIndex=index;chartIndex=0;difficultySelection.Select(MenuSlot(Chart));
            RebuildMenuEntries();shopSongFlow=true;OpenSongConfirm();
        }
        void UpdateShopPreview()
        {
            if(shopTab!=0 || !ShopLogic.Available(profile,ShopItem,shopCatalog))
            {
                StopPreview();
                if(menuSounds.TryGetValue("bgm_store_350",out var bgm) && (shopMusic.clip!=bgm || !shopMusic.isPlaying))
                {shopMusic.clip=bgm;shopMusic.Play();}
                shopMusic.volume=profile.BgmVolume;return;
            }
            shopMusic.volume=0;var song=Array.Find(catalog.songs,s=>s.id==ShopItem.songId);if(song==null)return;
            string key=song.key;
            if(previewKey!=key){StopPreview();previewKey=key;previewDue=Now+.1;}
            if(!previewAttempted && Now>=previewDue)
            {
                previewAttempted=true;int ticket=++previewTicket;
                StartCoroutine(new GuardedEnumerator(LoadPreview(key,ticket),()=>ticket==previewTicket,e=>Debug.LogWarning("Shop preview unavailable: "+e.Message)));
            }
            previewAudio.volume=profile.BgmVolume*Mathf.Clamp01((float)((Now-previewStarted)/.25));
        }
        Texture2D ShopHD(string name)
        {
            if(art.TryGetValue(name,out var existing)){existing.filterMode=FilterMode.Bilinear;return existing;}
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            if(!image.LoadImage(File.ReadAllBytes(Path.Combine(Root,"Art",name+".png")))){Destroy(image);throw new IOException(name);}
            art[name]=image;shopHDCache.Add(name);
            if(shopHDCache.Count>3){string evicted=shopHDCache[0];shopHDCache.RemoveAt(0);Destroy(art[evicted]);art.Remove(evicted);}
            return image;
        }
        void DrawShop()=>NativeBootDraw(()=>
        {
            DrawShopBackdrop();
            float tabShift=10*shopTabDirection*(1-EaseOutQuint((Now-shopTabEpoch)/.75));
            if(shopTab<2)DrawShopList(tabShift);else DrawShopDaily(tabShift);
            NativeSprite("sp_newstore_topwindow",0,136,15);
            shopHeading.Draw(ShopTabs[shopTab],162,28,Color.white);
            MenuFont.Draw(ShopTabs[shopTab+1],308,31,Color.gray,2);
            ShopText(profile.points+"P",320,17,ShopPriceTop,ShopPriceBottom,2);
            if(shopNotice!="" && Now<shopNoticeUntil)
            {Rect(3,164,314,14,new Color(0,0,0,.94f));DrawMenuCentered(shopNotice,160,167,Color.white);}
        });
        static Color ShopPriceTop=>MenuColor(5365759);
        static Color ShopPriceBottom=>MenuColor(41471);
        readonly Dictionary<string,Texture2D> shopTextCache=new Dictionary<string,Texture2D>();
        void ShopText(string value,float x,float y,Color top,Color bottom,int align=0)
        {
            string key=value+"/"+top+"/"+bottom;
            if(!shopTextCache.TryGetValue(key,out var texture))
            {
                texture=MenuFont.GradientText(value,top,top,bottom,bottom,paddedGlyphGradient:true);shopTextCache[key]=texture;
            }
            float left=x-(align==2?texture.width:align==1?Mathf.Floor(texture.width/2f):0);
            PixelCanvas.DrawTexture(new Rect(left,y,texture.width,texture.height),texture);
        }
        void ShopWrap(string value,float x,float y,float width,Color color,int maxLines=3)
        {
            string line="";int row=0;
            foreach(string word in value.Split(' '))
            {
                string candidate=line==""?word:line+" "+word;
                if(MenuFont.Metrics.Measure(candidate)>width && line!="")
                {MenuFont.Draw(line,x,y+row*10,color);if(++row>=maxLines)return;line=word;}
                else line=candidate;
            }
            if(row<maxLines)MenuFont.Draw(line,x,y+row*10,color);
        }
        void DrawShopList(float tabShift)
        {
            var item=ShopItem;
            bool unlocked=ShopLogic.Available(profile,item,shopCatalog);
            float jacketOffset=10*(1-EaseOutQuint((Now-shopMotionEpoch)/(40.0/60)));
            if(shopTab==1)
            {
                var portrait=ShopHD("sp_cs_"+item.portrait+"_0");GUI.color=unlocked || ShopLogic.Owned(profile,item)?Color.white:Color.black;
                PixelCanvas.DrawHighResolutionTexture(new Rect(-170,jacketOffset,320,180),portrait);GUI.color=Color.white;
            }
            else
            {
                var song=Array.Find(catalog.songs,s=>s.id==item.songId);
                bool showJacket=unlocked&&!ShopLogic.Owned(profile,item);
                var image=ShopHD("song_"+song.key+"_0");
                // These two rotating translucent squares are drawn by the
                // original Draw GUI event at output resolution, like the jacket.
                ShopHD("sp_newstore_jacketbg_0");
                var matrix=GUI.matrix;
                for(int i=0;i<2;i++)
                {
                    float angle=jacketOffset+Mathf.Sin((float)(Now*4+i*2))*10;
                    GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(74,70),Quaternion.Euler(0,0,-angle),Vector3.one);
                    NativeSprite("sp_newstore_jacketbg",0,0,0,1,1,.3f,highResolution:true);
                }
                GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(74,70),Quaternion.Euler(0,0,-jacketOffset),Vector3.one);
                GUI.color=showJacket?Color.white:Color.black;
                PixelCanvas.DrawHighResolutionTexture(new Rect(-50,-50,100,100),image);GUI.color=Color.white;GUI.matrix=matrix;
                for(int slot=0;slot<4;slot++)
                {
                    var chart=Array.Find(song.charts,c=>MenuSlot(c)==slot);if(chart==null)continue;
                    float y=126+10*slot;
                    int col=slot==3 && chart.difficulty=="BACKSTAGE"?4:slot;
                    var top=MenuColor(ShopLevelColors[col,0]);var bottom=MenuColor(ShopLevelColors[col,1]);
                    ShopText("Level",44,y,top,bottom);ShopText(showJacket?chart.level:"?",103,y,top,bottom,2);
                }
            }
        }
        void DrawShopDaily(float tabShift)
        {
            var tori=ShopHD("sp_tori_0");var geo=gameplaySprites["sp_tori"];
            float scale=.0462f;PixelCanvas.DrawHighResolutionTexture(new Rect(85-geo.originX*scale,145+(float)Math.Sin(Now*4)-geo.originY*scale,tori.width*scale,tori.height*scale),tori);
            if(shopDaily==null)return;
            var song=Array.Find(catalog.songs,s=>s.id==shopDaily.songId);
            NativeSprite("sp_newstore_sotd",0,187+tabShift,50);
            PixelCanvas.DrawTexture(new Rect(189+tabShift,52,100,100),Artwork("song_"+song.key+"_0"));
            DrawMenuCentered(shopDaily.cost+" P -> "+ShopLogic.Price(shopDaily,shopDiscount)+" P",240+tabShift,156,Color.white);
            DrawMenuCentered("("+shopDiscount+"% Off!)",240+tabShift,166,Color.white);
        }
        void DisposeShop()
        {if(shopBackground!=null)Destroy(shopBackground);shopMusic?.Stop();shopHeading?.Dispose();foreach(var texture in shopTextCache.Values)Destroy(texture);shopTextCache.Clear();shopRasterPixels.Clear();}
    }
}
