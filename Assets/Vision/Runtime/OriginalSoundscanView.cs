using System;
using System.Linq;
using UnityEngine;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        void DrawSoundscan()=>NativeBootDraw(()=>
        {
            DrawScanBackdrop();
            if(scanMapSlide!=0 && (scanPage==ScanPage.Maps || scanPage==ScanPage.Paths))DrawSlidingScanMap();
            else if(scanPage==ScanPage.Maps)DrawScanMaps();
            else if(scanPage==ScanPage.Paths)DrawScanPaths();
            else if(scanPage==ScanPage.Tickets)DrawScanTickets();
            else if(scanPage==ScanPage.Medals)DrawScanMedals();
            else if(scanPage==ScanPage.Confirm)DrawScanConfirm();
            else DrawExtraScan();
            if(!string.IsNullOrEmpty(scanNotice) && Now<scanNoticeUntil)
            {Rect(2,164,316,14,Color.black);DrawMenuCentered(scanNotice,160,166,Color.white);}
            if(scanRewards.Count>0)DrawScanRewardPopup();
        });
        void DrawSlidingScanMap()
        {
            DrawScanMaps();
            if(Event.current.type==EventType.Repaint)
            {
                var maps=scanCardRenderer.Capture(PixelCanvas.RecordedQuads);
                var layer=scanCardRenderer.Composite(7100,maps,scanBackdropTexture,new Rect(0,0,320,180),Color.white,(float)SoundscanLogic.MapLayerAlpha(Now-scanMapSlideOpened,scanMapSlide>0));
                PixelCanvas.DrawTexture(new Rect(0,0,320,180),layer);
            }
            float y=(float)SoundscanLogic.MapSlideY(Now-scanMapSlideOpened,scanMapSlide>0);
            PixelCanvas.BeginGroup(new Rect(0,y,320,180));DrawScanPaths();PixelCanvas.EndGroup();
        }
        void DrawScanRewardPopup()
        {
            SyncScanRewardPopup();if(Event.current.type!=EventType.Repaint)return;
            double age=Now-scanRewardOpened,closing=scanRewardClosing?Now-scanRewardCloseOpened:-1;
            float fade=(float)(closing<0?.5*SongTransition.Clamp(age/.5):.5*(1-SongTransition.Clamp(closing/.5)));
            float alpha=(float)(closing<0?SongTransition.Clamp((age-.5)/.5):1-SongTransition.Clamp((closing-.5)/.5));
            float scale=(float)(closing<0?SongTransition.OutExpo((age-.5)/.5):1-SongTransition.OutExpo((closing-.5)/.5));
            var page=scanCardRenderer.Capture(PixelCanvas.RecordedQuads);
            var shaded=scanCardRenderer.Render(7101,"reward-mask",320,180,()=>Enumerable.Repeat(new Color32(0,0,0,255),320*180).ToArray(),page,new Rect(0,0,320,180),Color.white,fade);
            PixelCanvas.DrawTexture(new Rect(0,0,320,180),shaded);
            if(alpha<=0 || scale<=0)return;
            var reward=scanRewards.Peek();string title,detail;
            switch(reward.type)
            {
                case 0:title="Gained batteries!";detail="+"+reward.amount+"B";break;
                case 1:title="Gained Boost Tickets!";detail="+"+reward.amount+" tickets";break;
                case 2:title="Gained medals!";detail="+"+reward.amount+" medals";break;
                case 3:title="Unlocked a new title!";detail=Array.Find(soundscanCatalog.titles,t=>t.key==reward.detail)?.name??reward.detail;break;
                case 4:case 10:title=reward.type==4?"Unlocked a new song!":"Unlocked a new encore!";detail=Array.Find(catalog.songs,s=>s.id==reward.amount)?.title??reward.amount.ToString();break;
                case 5:title="Points MAX expanded!";detail="+"+reward.amount;break;
                case 6:title="Battery MAX expanded!";detail="+"+reward.amount;break;
                case 7:title="Unlocked Apocalypse Challenge!";detail="You may find it in Betweenspace.";break;
                default:title="Unlocked!";detail=reward.detail??reward.amount.ToString();break;
            }
            var bounds=new Rect(65,90-14*scale,190,29*scale);Color32 primary=ScanColor;
            Color32 secondary=scanMap==9 && scanPage!=ScanPage.Maps?MenuColor(11184810):MenuColor(9868348);
            int scroll=(int)TitleMarquee.Offset(MenuFont.Metrics.Measure(detail),184,Math.Max(0,age-.5));
            string key=title+"/"+detail+"/"+scroll+"/"+primary.ToString();
            var box=scanCardRenderer.Render(7102,key,190,29,()=>
            {
                var pixels=ScanSpritePixels("sp_soundscan_unlock_0");
                for(int i=0;i<pixels.Length;i++){var c=pixels[i];pixels[i]=new Color32((byte)(c.r*primary.r/255),(byte)(c.g*primary.g/255),(byte)(c.b*primary.b/255),c.a);}
                var clip=new RectInt(3,2,184,24);
                MenuFont.RasterText(pixels,190,29,title,95,4,1,secondary,clip);
                bool longDetail=MenuFont.Metrics.Measure(detail)>184;
                MenuFont.RasterText(pixels,190,29,detail,longDetail?3-scroll:95,14,longDetail?0:1,primary,clip);return pixels;
            },shaded,bounds,Color.white,alpha);
            PixelCanvas.DrawTexture(bounds,box);
        }
        void DrawScanBackdrop()
        {
            double age=Now-scanBackgroundEpoch;
            int mode=scanPage==ScanPage.Arcade || scanPage==ScanPage.ArcadePaths || scanPage==ScanPage.ArcadeReward || scanPage==ScanPage.Confirm && scanConfirmReturn==ScanPage.ArcadePaths?2:scanMap==9 && scanPage!=ScanPage.Maps?1:0;
            GUI.color=Color.white;scanBackdropTexture=scanBackdropRenderer.Render(age,mode);PixelCanvas.DrawTexture(new Rect(0,0,320,180),scanBackdropTexture);
        }
        void ScanWindow(float x,float y,float width,float height,bool selected=false)
        {
            Rect(x,y,width,height,selected?Color.white:Color.black);BootOutline(x,y,width,height,selected?Color.black:Color.white);
        }
        void DrawScanMaps()
        {
            for(int i=0;i<scanMaps.Count;i++)
            {
                int id=scanMaps[i];float y=75+30*i-(float)scanOffset;if(y<-29 || y>180)continue;
                Color tint=ScanColor;tint.a=i==scanCursor?1:.5f;
                if(id<99)
                {
                    var map=soundscanCatalog.maps[id];int ep=SoundscanLogic.Progress(profile,id);
                    int scroll=i==scanCursor?(int)TitleMarquee.Offset(MenuFont.Metrics.Measure(map.name),154,Now-scanEpoch):0;
                    string key=map.name+"/"+ep+"/"+scroll;
                    if(Event.current.type==EventType.Repaint)
                    {
                        var card=scanCardRenderer.Render(id,key,162,29,()=>
                        {
                            var pixels=ScanSpritePixels("sp_soundscan_map_0");
                            MenuFont.RasterText(pixels,162,29,map.name,4-scroll,3,0,new Color32(0,0,0,255),new RectInt(4,2,154,12));
                            MenuFont.RasterText(pixels,162,29,ep+" / "+map.maxEp+" EP",4,16,0,ScanColor);return pixels;
                        },scanBackdropTexture,new Rect(5,Mathf.Floor(y),162,29),ScanColor,tint.a);
                        PixelCanvas.DrawTexture(new Rect(5,Mathf.Floor(y),162,29),card);
                    }
                }
                else
                {
                    string status=id==99?"Points: "+profile.points:id==100?"Unallocated Medals: "+SoundscanLogic.FreeMedals(profile.soundscan):id==102?"Arcade Tickets: "+profile.soundscan.arcadeTickets:"Clears: "+profile.soundscan.voidClears+"   EP: "+SoundscanLogic.Progress(profile,9);
                    if(Event.current.type==EventType.Repaint)
                    {
                        var card=scanCardRenderer.Render(id,status,162,29,()=>
                        {
                            var pixels=ScanSpritePixels("sp_soundscan_fakemap_"+(id-99));
                            MenuFont.RasterText(pixels,162,29,status,81,15,1,id==102?MenuColor(5979027):Color.white);return pixels;
                        },scanBackdropTexture,new Rect(5,Mathf.Floor(y),162,29),id==101 || id==102?Color.white:ScanColor,tint.a);
                        PixelCanvas.DrawTexture(new Rect(5,Mathf.Floor(y),162,29),card);
                    }
                }
            }
            int selected=scanMaps[scanCursor];bool special=selected>=99;
            if(Event.current.type==EventType.Repaint)
            {
                string frame="sp_soundscan_infopanel_"+(special?1:0);
                var panel=scanCardRenderer.Render(7000,frame,143,170,()=>ScanSpritePixels(frame),scanBackdropTexture,new Rect(172,5,143,170),ScanColor,1);
                PixelCanvas.DrawTexture(new Rect(172,5,143,170),panel);
            }
            string name=special?selected==99?"Ticket Exchange":selected==100?"Medal Boosts":selected==102?"Arcade Mode":"Void":soundscanCatalog.maps[selected].name;
            DrawScanMarquee(name,new Rect(176,13,135,14),Color.black);
            if(special)
            {
                string desc=selected==99?"Exchange Points for tickets.\nBoost Tickets: "+profile.soundscan.boostTickets+"\nReroll Tickets: "+profile.soundscan.rerollTickets+"\nArcade Tickets: "+profile.soundscan.arcadeTickets:
                    selected==100?"Use earned medals to boost progress!\nUnspent medals: "+SoundscanLogic.FreeMedals(profile.soundscan):selected==102?"Challenge a repeatable gauntlet of ten songs for great rewards!":"Pick any song and challenge in a repeating map.";
                ScanTextLines(desc,178,36,ScanColor);
            }
            else
            {
                var map=soundscanCatalog.maps[selected];int progress=SoundscanLogic.Progress(profile,selected),line=0;
                foreach(int type in new[]{0,1,2,3,4,10,5,6,7,12})
                {
                    var found=Array.FindAll(map.rewards,r=>r.type==type);if(found.Length==0)continue;
                    NativeSprite("sp_soundscan_type_icons",type,179,48+line*10,1,1,1,ScanColor);
                    MenuFont.Draw(SoundscanLogic.RewardNames[type],190,47+line*10,ScanColor);
                    MenuFont.Draw(found.Count(r=>r.ep<=progress)+"/"+found.Length,307,47+line*10,ScanColor,2);line++;
                }
                Rect(175,157,137*Mathf.Clamp01((float)progress/map.maxEp),1,ScanColor);
                foreach(var reward in map.rewards)NativeSprite("sp_soundscan_type_icons",reward.type,175+129f*reward.ep/map.maxEp,147,1,1,1,ScanColor*(progress>=reward.ep?.5f:1));
                foreach(var gate in map.gates)NativeSprite("sp_soundscan_gate",0,175+129f*gate.ep/map.maxEp,157,1,1,1,ScanColor*(progress>=gate.ep?.5f:1));
            }
            if(profile.developerOptions)MenuFont.Draw("DEV: TAB +500 EP",5,2,ScanColor);
        }
        Color32[] ScanSpritePixels(string key)
        {
            var sprite=art[key];var source=sprite.GetPixels32();var result=new Color32[source.Length];
            for(int y=0;y<sprite.height;y++)Array.Copy(source,(sprite.height-1-y)*sprite.width,result,y*sprite.width,sprite.width);return result;
        }
        void DrawScanMarquee(string title,Rect viewport,Color color)
        {
            float width=MenuFont.Metrics.Measure(title);PixelCanvas.BeginGroup(viewport);
            MenuFont.Draw(title,width>viewport.width?-(float)TitleMarquee.Offset(width,viewport.width,Now-scanEpoch):Mathf.Floor((viewport.width-width)/2),0,color);
            PixelCanvas.EndGroup();
        }
        void DrawScanPaths()
        {
            var map=ScanMap;var progress=ScanProgress;var gate=SoundscanLogic.Gate(map,progress);
            int diff=gate?.difficulty>=0?gate.difficulty:scanDifficulty;
            if(gate==null || gate.difficulty<0)NativeSprite("sp_pyro_difficultysel",Math.Min(3,diff),66,3);
            if(gate==null || gate.cost>=0)
            {
                string action=gate==null?"Reroll ("+profile.soundscan.rerollTickets+" tickets)":"Bypass ("+gate.cost+"P / "+profile.points+"P)";
                Rect(135,8,41+MenuFont.Metrics.Measure(action),13,Color.black);Rect(136,9,34,11,Color.white);MenuFont.Draw("SHIFT",138,10,Color.black);MenuFont.Draw(action,176,10,Color.white);
            }
            int count=gate==null?3:1;float width=count==3?90:274;
            var paths=Enumerable.Range(0,count).Select(i=>gate==null?progress.paths[scanDifficulty*3+i]:CurrentScanPath()).ToArray();
            for(int i=0;i<count;i++)
            {
                var path=paths[i];var song=Array.Find(catalog.songs,s=>s.id==path.song);var chart=song.charts[path.chart];
                float x=count==3?23+92*i:23;bool selected=gate!=null || scanPath==i;
                int pathIndex=i;
                if(Event.current.type==EventType.Repaint)
                {
                    string key=path.song+"/"+path.chart+"/"+path.challenge+"/"+selected+"/"+scanDifficulty+"/"+(gate?.decrypt??-1)+"/"+(gate?.grade??-1);
                    var texture=scanCardRenderer.Render(1000+i,key,(int)width,120,()=>BakeScanPath(path,song,chart,pathIndex,selected,(int)width,gate),scanBackdropTexture,new Rect(x,29,width,120),Color.white,1);
                    PixelCanvas.DrawTexture(new Rect(x,29,width,120),texture);
                }
                DrawScanMarquee(ScanTitle(song,chart).Replace('\n',' '),new Rect(x+4,49,width-23,10),Color.white);
                if(scanPage==ScanPage.Paths && GUI.Button(new Rect(x,29,width,120),GUIContent.none,GUIStyle.none)){if(selected)ConfirmScanPath();else scanPath=i;}
            }
            var remaining=map.rewards.Select(r=>(ep:r.ep,type:r.type)).Concat(map.gates.Select(g=>(ep:g.ep,type:11))).Where(r=>r.ep>progress.points).OrderBy(r=>r.ep).ToArray();
            NativeSprite("sp_soundscan_mapdetails",remaining.Length>0 && remaining[0].type==11?1:0,0,153,1,1,1,ScanColor);
            if(remaining.Length>0)
            {
                var secondary=MenuColor(9868348);shopHeading.Draw(progress.points.ToString(),72,160,secondary,2);shopHeading.Draw(remaining[0].ep.ToString(),209,160,secondary,2);
                NativeSprite("sp_soundscan_type_icons",remaining[0].type,81,169,1,1,1,ScanColor);
                for(int i=0;i<remaining.Length;i++)NativeSprite("sp_soundscan_type_icons",remaining[i].type,218+9*i,169,1,1,1,ScanColor);
            }
        }
        static string ScanTitle(SongData song,ChartInfo chart)=>string.IsNullOrEmpty(chart.title)?song.title:chart.title;
        string[] ScanLines(string text,int width)
        {
            var result=new System.Collections.Generic.List<string>();
            foreach(string paragraph in text.Split('\n'))
            {
                string line="";foreach(string word in paragraph.Split(' '))
                {string next=line.Length==0?word:line+" "+word;if(line.Length>0 && MenuFont.Metrics.Measure(next)>width){result.Add(line);line=word;}else line=next;}
                result.Add(line);
            }
            return result.ToArray();
        }
        void ScanRasterLines(Color32[] pixels,int width,int height,string text,int center,int y,int maxWidth,Color32 color,bool middle=false,bool bottom=false,RectInt? clip=null)
        {
            var lines=ScanLines(text,maxWidth);int h=MenuFont.Metrics.Data.lineHeight+10*(lines.Length-1);if(middle)y-=h/2;if(bottom)y-=h;
            for(int i=0;i<lines.Length;i++)MenuFont.RasterText(pixels,width,height,lines[i],center,y+10*i,1,color,clip);
        }
        Color32[] BakeScanPath(SoundscanPath path,SongData song,ChartInfo chart,int index,bool selected,int width,SoundscanGate gate)
        {
            int height=120;var pixels=new Color32[width*height];Color32 ink=selected?Color.black:Color.white,basis=selected?Color.white:Color.black;
            // Keep the same black outer / white inner rim when selected. Only
            // the jacket backing changes to white; inverting the rim loses it
            // against the path header and the bright Soundscan background.
            for(int p=0;p<pixels.Length;p++)pixels[p]=new Color32(0,0,0,255);
            for(int y=1;y<height-1;y++)for(int x=1;x<width-1;x++)pixels[y*width+x]=Color.white;
            string jacket=string.IsNullOrEmpty(chart.jacketKey)?song.key:chart.jacketKey;var image=Artwork("song_"+jacket+"_0");var source=image.GetPixels32();
            // Centre-crop a square jacket with one scale for both axes. CardArt
            // is a pre-squashed list strip and must never be used for these panels.
            const int bodyTop=32,bodyHeight=86;
            float scale=Math.Max((width-4)/(float)image.width,bodyHeight/(float)image.height);
            for(int y=bodyTop;y<118;y++)for(int x=2;x<width-2;x++)
            {
                int sx=Mathf.Clamp((int)((x-2+.5f-(width-4)/2f)/scale+image.width/2f),0,image.width-1),sy=Mathf.Clamp((int)((y-bodyTop+.5f-bodyHeight/2f)/scale+image.height/2f),0,image.height-1);
                var c=source[(image.height-1-sy)*image.width+sx];pixels[y*width+x]=new Color32((byte)Mathf.RoundToInt(basis.r*.8f+c.r*.2f),(byte)Mathf.RoundToInt(basis.g*.8f+c.g*.2f),(byte)Mathf.RoundToInt(basis.b*.8f+c.b*.2f),255);
            }
            ScanRasterSprite(pixels,width,height,gate==null?"sp_soundscan_paths_"+index:"sp_soundscan_gatepath_0",1,1);
            for(int y=16;y<32;y++)for(int x=2;x<width-2;x++)pixels[y*width+x]=Color.black;
            ScanRasterDifficulty(pixels,width,height,chart,width-17,17);
            if(gate==null)
            {
                if(index==2)ScanRasterLines(pixels,width,height,soundscanCatalog.challenges[path.challenge].description,width/2,98,width-6,ink,bottom:true,clip:new RectInt(2,32,width-4,70));
                string percent=Math.Floor(SoundscanLogic.Multiplier(soundscanCatalog,scanDifficulty,index,path.challenge)*100)+"%";
                MenuFont.RasterText(pixels,width,height,percent,width/2+1,105,1,Color.black);MenuFont.RasterText(pixels,width,height,percent,width/2,104,1,Color.cyan);
            }
            else
            {
                MenuFont.RasterText(pixels,width,height,"Clear the challenge to proceed!",width/2,43,1,ink);
                string req="Use "+ScanGaugeName(gate.decrypt)+" decryption style"+(gate.grade>=0?"\nReach grade "+ScoreGrade.NameForIndex(gate.grade)+" or higher":"");
                ScanRasterLines(pixels,width,height,req,width/2,118,width-6,ink,bottom:true);
            }
            // The two opaque frame layers are final. Neither artwork nor text
            // may leak onto them, regardless of selection or challenge length.
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                if(x==0 || y==0 || x==width-1 || y==height-1)pixels[y*width+x]=Color.black;
                else if(x==1 || y==1 || x==width-2 || y==height-2)pixels[y*width+x]=Color.white;
            return pixels;
        }
        void ScanRasterDifficulty(Color32[] pixels,int width,int height,ChartInfo chart,int left,int top)
        {
            int slot=chart.difficulty=="BACKSTAGE"?5:NativeLibrary.Slot(chart);
            var gradient=art["sp_newdifficultyindicator_"+slot];var colors=ScanSpritePixels("sp_newdifficultyindicator_"+slot);
            for(int y=0;y<14;y++)for(int x=0;x<14;x++)pixels[(top+y)*width+left+x]=colors[Math.Min(9,y*10/14)*gradient.width+20];
            int level;if(!int.TryParse(chart.level.TrimEnd('+'),out level))level=0;
            if(chart.level.EndsWith("+") && level>=9 && level<=17)level=19+level-9;
            string key="sp_newdifficultynumbers_"+Mathf.Clamp(level,0,27);var number=art[key];var glyph=ScanSpritePixels(key);int first=number.width,last=-1;
            for(int y=0;y<number.height;y++)for(int x=0;x<number.width;x++)if(glyph[y*number.width+x].a>0){first=Math.Min(first,x);last=Math.Max(last,x);}
            ScanRasterSprite(pixels,width,height,key,left+(14-(last-first+1))/2-first,top+4);
        }
        void ScanRasterSprite(Color32[] pixels,int width,int height,string key,int left,int top)
        {
            var image=art[key];var source=ScanSpritePixels(key);
            for(int y=Math.Max(0,-top);y<image.height && y+top<height;y++)for(int x=Math.Max(0,-left);x<image.width && x+left<width;x++)
            {
                int at=(y+top)*width+x+left;var c=source[y*image.width+x];var b=pixels[at];float a=c.a/255f;
                pixels[at]=new Color32((byte)Mathf.RoundToInt(b.r+(c.r-b.r)*a),(byte)Mathf.RoundToInt(b.g+(c.g-b.g)*a),(byte)Mathf.RoundToInt(b.b+(c.b-b.b)*a),255);
            }
        }
        void ScanTextLines(string value,float x,float y,Color color)
        {foreach(string line in value.Split('\n')){ShopWrap(line,x,y,130,color,3);y+=22;}}
        void DrawScanTickets()
        {
            NativeSprite("sp_soundscan_shop",0,0,0);int[] ys={45,55,65,75,97,107,117,139};
            NativeSprite("sp_soundscan_shop_cursor",0,117,ys[scanRow]);
            MenuFont.Draw("Points: "+profile.points,5,5,Color.magenta);
            MenuFont.Draw("Boost: "+profile.soundscan.boostTickets+"  Reroll: "+profile.soundscan.rerollTickets+"  Arcade: "+profile.soundscan.arcadeTickets,5,167,ScanColor);
            DrawMenuCentered("ENTER Buy   ESC Back",160,154,Color.white);
            for(int i=0;i<8;i++)if(GUI.Button(new Rect(120,ys[i],159,10),GUIContent.none,GUIStyle.none))
            {scanRow=i;if(ScanTransaction(()=>SoundscanLogic.BuyTickets(profile,scanRow)))ScanMessage("Tickets purchased.",true);else ScanMessage("Not enough Points.");}
        }
        void DrawScanMedals()
        {
            ScanWindow(41,47,238,85);var p=profile.soundscan;int[] levels={p.progressBoost,p.currencyBoost,p.ticketBoost},maxs={20,20,3};
            string[] names={"Progress: "+(1+p.progressBoost*.05).ToString("0.00")+"x","Points/Battery: "+(1+p.currencyBoost*.05).ToString("0.00")+"x","Extra Tickets: +"+p.ticketBoost};
            for(int i=0;i<3;i++)
            {
                float y=49+21*i;MenuFont.Draw(names[i],44,y,Color.white);Rect(52,y+11,220,8,MenuColor(4808722));Rect(52,y+11,220f*levels[i]/maxs[i],8,ScanColor);
                for(int j=1;j<maxs[i];j++)Rect(52+220f*j/maxs[i],y+10,1,10,Color.black);
            }
            MenuFont.Draw("Medals: "+SoundscanLogic.FreeMedals(p)+"/"+p.medals,51,111,Color.white);
            MenuFont.Draw("Respec: "+SoundscanLogic.RespecCost(p)+"P / "+profile.points+"P",51,119,Color.magenta);
            NativeSprite("sp_soundscan_shop_cursor",1,44,new[]{59,80,101,119}[scanRow]);
            DrawMenuCentered("ENTER Allocate / Respec   ESC Back",160,143,Color.white);
        }
        void DrawScanConfirm()
        {
            if(scanConfirmReturn==ScanPage.Paths)DrawScanPaths();
            if(Event.current.type==EventType.Repaint)
            {
                // Blend the native 60% white veil over the complete route page
                // in gamma space; linear alpha turns its black frames too pale.
                var behind=scanCardRenderer.Capture(PixelCanvas.RecordedQuads);
                var veil=scanCardRenderer.Render(7001,"confirm-veil",320,180,()=>Enumerable.Repeat(new Color32(255,255,255,255),320*180).ToArray(),behind,new Rect(0,0,320,180),Color.white,.6f);
                PixelCanvas.DrawTexture(new Rect(0,0,320,180),veil);
            }
            Rect(2,18,209,71,Color.black);
            var jacket=MenuJacket();
            if(Event.current.type==EventType.Repaint && jacket!=null)
            {
                var strip=scanCardRenderer.Render(2000,jacket.GetEntityId().ToString(),205,65,()=>
                {
                    var source=jacket.GetPixels32();var pixels=new Color32[205*65];
                    for(int y=0;y<65;y++)for(int x=0;x<205;x++)
                    {
                        int sx=Mathf.Clamp((int)((x+.5f)/205*jacket.width),0,jacket.width-1),sy=Mathf.Clamp((int)((.34f+(y+.5f)/65*.32f)*jacket.height),0,jacket.height-1);
                        var c=source[(jacket.height-1-sy)*jacket.width+sx];float a=.8f*x/205;
                        pixels[y*205+x]=new Color32((byte)Mathf.RoundToInt(c.r*a),(byte)Mathf.RoundToInt(c.g*a),(byte)Mathf.RoundToInt(c.b*a),255);
                    }
                    return pixels;
                },scanBackdropTexture,new Rect(5,21,205,65),Color.white,1);
                PixelCanvas.DrawTexture(new Rect(5,21,205,65),strip);
            }
            // Draw the complete nested rim after the jacket: the strip extends
            // behind its right edge, just as on the original song surface.
            BootOutline(2,18,209,71,Color.black);MenuOutline(3,19,207,69);BootOutline(4,20,205,67,Color.black);
            MenuFont.Draw("Song",7,22,MenuColor(4235519));MenuFont.Draw(SongTitle,7,32,Color.white);
            MenuFont.Draw("Artist",7,42,Color.cyan);MenuFont.Draw(SongArtist,7,52,Color.white);
            MenuFont.Draw("Chart Designer",7,62,Color.magenta);MenuFont.Draw(Chart.designer,7,72,Color.white);
            if(scanConfirmReturn!=ScanPage.ArcadePaths)
            {MenuFont.Draw("Progress",208,22,Color.white,2);MenuFont.Draw("x"+SoundscanLogic.BoostMultipliers[scanBoost].ToString("0.#",System.Globalization.CultureInfo.InvariantCulture),208,32,Color.white,2);MenuFont.Draw("Boost Tickets",208,62,Color.white,2);MenuFont.Draw(profile.soundscan.boostTickets.ToString(),208,72,Color.white,2);}
            Rect(2,88,209,75,Color.black);NativeSprite("sp_songselect_newconfirm_difficulties",Chart.difficulty=="BACKSTAGE"?4:NativeLibrary.Slot(Chart),2,88);
            int[] diffColors={6680357,13074689,4921598,16730805};
            for(int slot=0;slot<4;slot++)
            {
                var chart=Array.Find(Song.charts,c=>NativeLibrary.Slot(c)==slot);if(chart==null)continue;
                int y=99+18*slot;DrawResultOutlined(MenuFont,chart.difficulty,8,y,MenuColor(chart.difficulty=="BACKSTAGE"?5329407:diffColors[slot]),Color.black,1);
                DrawResultOutlined(MenuFont,"Level "+chart.level,70,y,Color.white,Color.black,1);
                var record=MenuRecord(Song,chart);int best=record?.score??0;string score=best.ToString();DrawResultOutlined(MenuFont,score,205,y,Color.white,Color.black,1,2);
                DrawResultOutlined(MenuFont,best==0?"E":ScoreGrade.Name(best),199-MenuFont.Metrics.Measure(score),y,Color.white,Color.black,1,2);
            }
            int count=ScanConfirmOptionCount,height=scanConfirmReturn==ScanPage.ArcadePaths?123:145,top=90-height/2;
            Rect(210,top,108,height,Color.black);Rect(211,top+1,106,height-2,Color.white);
            string[] names={"Note Sounds","Top Display","Scroll Speed","Mirror Mode","Boost"};
            string[] values={profile.noteSounds==0?"OFF":"TYPE "+profile.noteSounds,TopNumberDisplay.Labels[profile.topNumberMode],profile.speed.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture),mirror?"ON":"OFF",scanBoost==0?"OFF":scanBoost+" TICKET"+(scanBoost==1?"":"S")};
            for(int i=0;i<count;i++)
            {
                // Keep the controls together at the top; reserve the bottom.
                int y=top+1+22*i;Rect(212,y+11,104,11,Color.black);DrawMenuCentered(names[i],264,y,Color.black);DrawMenuCentered(values[i],264,y+12,Color.white);
                if(scanRow==i)NativeSprite("sp_songconfirm_arrows",0,213,y+12);
                if(GUI.Button(new Rect(211,y,106,22),GUIContent.none,GUIStyle.none)){scanRow=i;AdjustScanConfirm(1);}
            }
            if(autoplay)MenuFont.Draw("REVIEW AUTOPLAY",5,166,Color.yellow);
        }
    }
}
