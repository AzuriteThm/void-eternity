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
            if(scanPage==ScanPage.Maps)DrawScanMaps();
            else if(scanPage==ScanPage.Paths)DrawScanPaths();
            else if(scanPage==ScanPage.Tickets)DrawScanTickets();
            else if(scanPage==ScanPage.Medals)DrawScanMedals();
            else if(scanPage==ScanPage.Confirm)DrawScanConfirm();
            else DrawExtraScan();
            if(!string.IsNullOrEmpty(scanNotice) && Now<scanNoticeUntil)
            {Rect(2,164,316,14,Color.black);DrawMenuCentered(scanNotice,160,166,Color.white);}
            if(scanRewards.Count>0)
            {
                Rect(0,0,320,180,new Color(0,0,0,.65f));NativeSprite("sp_soundscan_unlock",0,160,90,1,1,1,ScanColor);
                var r=scanRewards.Peek();DrawMenuCentered(SoundscanLogic.RewardNames[r.type]+" unlocked!",160,77,ScanColor);
                string detail=r.type==3?Array.Find(soundscanCatalog.titles,t=>t.key==r.detail)?.name??r.detail:(r.type==4 || r.type==10)?Array.Find(catalog.songs,s=>s.id==r.amount)?.title:r.amount.ToString();
                ShopWrap(detail,70,91,180,Color.white,2);DrawMenuCentered("ENTER  continue",160,115,Color.white);
            }
        });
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
                Rect(135,8,185,13,Color.black);Rect(136,9,34,11,Color.white);MenuFont.Draw("SHIFT",138,10,Color.black);MenuFont.Draw(action,176,10,Color.white);
            }
            int count=gate==null?3:1;float width=count==3?90:274;
            var paths=Enumerable.Range(0,count).Select(i=>gate==null?progress.paths[scanDifficulty*3+i]:CurrentScanPath()).ToArray();
            int titleLines=paths.Max(p=>{var s=Array.Find(catalog.songs,t=>t.id==p.song);return ScanLines(ScanTitle(s,s.charts[p.chart]),(int)width-6).Length;});
            for(int i=0;i<count;i++)
            {
                var path=paths[i];var song=Array.Find(catalog.songs,s=>s.id==path.song);var chart=song.charts[path.chart];
                float x=count==3?23+92*i:23;bool selected=gate!=null || scanPath==i;
                int pathIndex=i;
                if(Event.current.type==EventType.Repaint)
                {
                    string key=path.song+"/"+path.chart+"/"+path.challenge+"/"+selected+"/"+titleLines+"/"+scanDifficulty+"/"+(gate?.decrypt??-1)+"/"+(gate?.grade??-1);
                    var texture=scanCardRenderer.Render(1000+i,key,(int)width,120,()=>BakeScanPath(path,song,chart,pathIndex,selected,(int)width,titleLines,gate),scanBackdropTexture,new Rect(x,29,width,120),Color.white,1);
                    PixelCanvas.DrawTexture(new Rect(x,29,width,120),texture);
                }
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
            if(profile.developerOptions)MenuFont.Draw("DEV: TAB +500 EP",5,2,ScanColor);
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
        void ScanRasterLines(Color32[] pixels,int width,int height,string text,int center,int y,int maxWidth,Color32 color,bool middle=false,bool bottom=false)
        {
            var lines=ScanLines(text,maxWidth);int h=MenuFont.Metrics.Data.lineHeight+10*(lines.Length-1);if(middle)y-=h/2;if(bottom)y-=h;
            for(int i=0;i<lines.Length;i++)MenuFont.RasterText(pixels,width,height,lines[i],center,y+10*i,1,color);
        }
        Color32[] BakeScanPath(SoundscanPath path,SongData song,ChartInfo chart,int index,bool selected,int width,int titleLines,SoundscanGate gate)
        {
            int height=120;var pixels=new Color32[width*height];Color32 ink=selected?Color.black:Color.white,basis=selected?Color.white:Color.black;
            for(int p=0;p<pixels.Length;p++)pixels[p]=basis;
            int margin=selected?1:2;
            for(int y=margin;y<height-margin;y++)for(int x=margin;x<width-margin;x++)if(y==margin || y==height-margin-1 || x==margin || x==width-margin-1)pixels[y*width+x]=ink;
            string jacket=string.IsNullOrEmpty(chart.jacketKey)?song.key:chart.jacketKey;var image=Artwork("song_"+jacket+"_0");var source=image.GetPixels32();
            // Centre-crop a square jacket with one scale for both axes. CardArt
            // is a pre-squashed list strip and must never be used for these panels.
            float scale=Math.Max((width-4)/(float)image.width,116f/image.height);
            for(int y=2;y<118;y++)for(int x=2;x<width-2;x++)
            {
                int sx=Mathf.Clamp((int)((x-2+.5f-(width-4)/2f)/scale+image.width/2f),0,image.width-1),sy=Mathf.Clamp((int)((y-2+.5f-58)/scale+image.height/2f),0,image.height-1);
                var c=source[(image.height-1-sy)*image.width+sx];var b=pixels[y*width+x];pixels[y*width+x]=new Color32((byte)Mathf.RoundToInt(b.r*.8f+c.r*.2f),(byte)Mathf.RoundToInt(b.g*.8f+c.g*.2f),(byte)Mathf.RoundToInt(b.b*.8f+c.b*.2f),255);
            }
            ScanRasterSprite(pixels,width,height,gate==null?"sp_soundscan_paths_"+index:"sp_soundscan_gatepath_0",1,1);
            int titleY=gate==null?21:64;
            ScanRasterLines(pixels,width,height,ScanTitle(song,chart),width/2,titleY+5*titleLines,width-6,ink,true);
            int slot=chart.difficulty=="BACKSTAGE"?4:NativeLibrary.Slot(chart);var diffColor=MenuColor(new[]{3319808,16749568,255,8388736,12714239}[slot]);
            MenuFont.RasterText(pixels,width,height,chart.difficulty+" "+chart.level,width/2,titleY+10*titleLines+4,1,diffColor);
            if(gate==null)
            {
                if(index==2)ScanRasterLines(pixels,width,height,soundscanCatalog.challenges[path.challenge].description,width/2,92,width-6,ink,bottom:true);
                string percent=Math.Floor(SoundscanLogic.Multiplier(soundscanCatalog,scanDifficulty,index,path.challenge)*100)+"%";
                MenuFont.RasterText(pixels,width,height,percent,width/2+1,105,1,Color.black);MenuFont.RasterText(pixels,width,height,percent,width/2,104,1,Color.cyan);
            }
            else
            {
                MenuFont.RasterText(pixels,width,height,"Clear the challenge to proceed!",width/2,31,1,ink);
                string req="Use "+ScanGaugeName(gate.decrypt)+" decryption style"+(gate.grade>=0?"\nReach grade "+ScoreGrade.NameForIndex(gate.grade)+" or higher":"");
                ScanRasterLines(pixels,width,height,req,width/2,118,width-6,ink,bottom:true);
            }
            return pixels;
        }
        void ScanRasterSprite(Color32[] pixels,int width,int height,string key,int left,int top)
        {
            var image=art[key];var source=ScanSpritePixels(key);
            for(int y=0;y<image.height && y+top<height;y++)for(int x=0;x<image.width && x+left<width;x++)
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
            Rect(0,0,320,180,new Color(1,1,1,.6f));
            Rect(2,18,209,70,Color.black);MenuOutline(4,20,205,67);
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
            MenuFont.Draw("Song",7,22,MenuColor(4235519));MenuFont.Draw(SongTitle,7,32,Color.white);
            MenuFont.Draw("Artist",7,42,Color.cyan);MenuFont.Draw(SongArtist,7,52,Color.white);
            MenuFont.Draw("Chart Designer",7,62,Color.magenta);MenuFont.Draw(Chart.designer,7,72,Color.white);
            if(scanConfirmReturn!=ScanPage.ArcadePaths)
            {MenuFont.Draw("Progress",208,22,Color.white,2);MenuFont.Draw("x"+SoundscanLogic.BoostMultipliers[scanBoost].ToString("0.#",System.Globalization.CultureInfo.InvariantCulture),208,32,Color.white,2);MenuFont.Draw("Boost Tickets",208,62,Color.white,2);MenuFont.Draw(profile.soundscan.boostTickets.ToString(),208,72,Color.white,2);}
            NativeSprite("sp_songselect_newconfirm_difficulties",Chart.difficulty=="BACKSTAGE"?4:NativeLibrary.Slot(Chart),2,88);
            int[] diffColors={6680357,13074689,4921598,16730805};
            for(int slot=0;slot<4;slot++)
            {
                var chart=Array.Find(Song.charts,c=>NativeLibrary.Slot(c)==slot);if(chart==null)continue;
                int y=99+18*slot;DrawResultOutlined(MenuFont,chart.difficulty,8,y,MenuColor(chart.difficulty=="BACKSTAGE"?5329407:diffColors[slot]),Color.black,1);
                DrawResultOutlined(MenuFont,"Level "+chart.level,70,y,Color.white,Color.black,1);
                var record=MenuRecord(Song,chart);int best=record?.score??0;string score=best.ToString();DrawResultOutlined(MenuFont,score,205,y,Color.white,Color.black,1,2);
                DrawResultOutlined(MenuFont,best==0?"E":ScoreGrade.Name(best),199-MenuFont.Metrics.Measure(score),y,Color.white,Color.black,1,2);
            }
            int count=ScanConfirmOptionCount,height=count==6?145:123,top=90-height/2;
            Rect(210,top,107,height,Color.black);Rect(211,top+1,106,height-2,Color.white);
            string[] names={"Difficulty","Note Sounds","Top Display","Scroll Speed","Mirror Mode","Boost"};
            string[] values={Chart.difficulty,profile.noteSounds==0?"OFF":"TYPE "+profile.noteSounds,TopNumberDisplay.Labels[profile.topNumberMode],profile.speed.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture),mirror?"ON":"OFF",scanBoost==0?"OFF":scanBoost+" TICKET"+(scanBoost==1?"":"S")};
            for(int i=0;i<count;i++)
            {
                int y=top+1+22*i;Rect(212,y+11,104,11,Color.black);DrawMenuCentered(names[i],264,y,Color.black);DrawMenuCentered(values[i],264,y+12,Color.white);
                if(scanRow==i)NativeSprite("sp_songconfirm_arrows",0,213,y+12);
                if(GUI.Button(new Rect(211,y,106,22),GUIContent.none,GUIStyle.none)){scanRow=i;AdjustScanConfirm(1);}
            }
            DrawMenuCentered("BEGIN SONG",263,top+2+22*count,Color.black);
            if(scanRow==count)NativeSprite("sp_songconfirm_arrows",0,213,top+2+22*count);
            if(GUI.Button(new Rect(211,top+1+22*count,106,12),GUIContent.none,GUIStyle.none))BeginScanPlay();
            if(autoplay)MenuFont.Draw("REVIEW AUTOPLAY",5,166,Color.yellow);
        }
    }
}
