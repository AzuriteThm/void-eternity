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
            GUI.color=Color.white;PixelCanvas.DrawTexture(new Rect(0,0,320,180),scanBackdropRenderer.Render(age,mode));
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
                    var map=soundscanCatalog.maps[id];NativeSprite("sp_soundscan_map",0,5,y,1,1,tint.a,ScanColor);
                    MenuFont.Draw(map.name,9,y+4,new Color(0,0,0,tint.a));
                    var epInk=new Color(ScanColor.r*ScanColor.r,ScanColor.g*ScanColor.g,ScanColor.b*ScanColor.b,tint.a);
                    MenuFont.Draw(SoundscanLogic.Progress(profile,id)+" / "+map.maxEp+" EP",9,y+17,epInk);
                }
                else
                {
                    NativeSprite("sp_soundscan_fakemap",id-99,5,y,1,1,tint.a,ScanColor);
                    string status=id==99?"Points: "+profile.points:id==100?"Unallocated Medals: "+SoundscanLogic.FreeMedals(profile.soundscan):id==102?"Arcade Tickets: "+profile.soundscan.arcadeTickets:"Clears: "+profile.soundscan.voidClears;
                    MenuFont.Draw(status,86,y+16,tint,1);
                }
            }
            int selected=scanMaps[scanCursor];bool special=selected>=99;
            NativeSprite("sp_soundscan_infopanel",special?1:0,172,5,1,1,1,ScanColor);
            string name=special?selected==99?"Ticket Exchange":selected==100?"Medal Boosts":selected==102?"Arcade Mode":"Void":soundscanCatalog.maps[selected].name;
            DrawMenuWrapped(name,243,20,136,Color.black,2);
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
                    MenuFont.Draw(SoundscanLogic.RewardNames[type],190,48+line*10,ScanColor);
                    MenuFont.Draw(found.Count(r=>r.ep<=progress)+"/"+found.Length,307,48+line*10,ScanColor,2);line++;
                }
                Rect(175,157,137*Mathf.Clamp01((float)progress/map.maxEp),1,ScanColor);
                foreach(var reward in map.rewards)NativeSprite("sp_soundscan_type_icons",reward.type,175+129f*reward.ep/map.maxEp,147,1,1,1,ScanColor*(progress>=reward.ep?.5f:1));
                foreach(var gate in map.gates)NativeSprite("sp_soundscan_gate",0,175+129f*gate.ep/map.maxEp,157,1,1,1,ScanColor*(progress>=gate.ep?.5f:1));
            }
        }
        void DrawScanPaths()
        {
            var map=ScanMap;var progress=ScanProgress;var gate=SoundscanLogic.Gate(map,progress);
            MenuFont.Draw(map.name,5,2,ScanColor);
            int diff=gate?.difficulty>=0?gate.difficulty:scanDifficulty;
            MenuFont.Draw(SoundscanLogic.DifficultyNames[Math.Min(3,diff)],100,10,Color.white,1);
            string action=gate==null?"SHIFT Reroll ("+profile.soundscan.rerollTickets+")":gate.cost<0?"Clear the gate":"SHIFT Bypass "+gate.cost+"P / "+profile.points+"P";
            MenuFont.Draw(action,316,10,Color.white,2);
            int count=gate==null?3:1;float width=count==3?90:274;
            for(int i=0;i<count;i++)
            {
                var path=gate==null?progress.paths[scanDifficulty*3+i]:CurrentScanPath();var song=Array.Find(catalog.songs,s=>s.id==path.song);var chart=song.charts[path.chart];
                float x=count==3?23+92*i:23;bool selected=gate!=null || scanPath==i;
                ScanWindow(x,29,width,120,selected);PixelCanvas.BeginGroup(new Rect(x+2,31,width-4,116));
                string jacket=string.IsNullOrEmpty(chart.jacketKey)?song.key:chart.jacketKey;
                GUI.color=new Color(1,1,1,.2f);PixelCanvas.DrawTexture(new Rect(0,0,width-4,116),cardArt["song_"+jacket+"_0"]);GUI.color=Color.white;
                if(gate==null)NativeSprite("sp_soundscan_paths",i,-1,-1);else NativeSprite("sp_soundscan_gatepath",0,-1,-1);
                var ink=selected?Color.black:Color.white;
                DrawMenuWrapped(string.IsNullOrEmpty(chart.title)?song.title:chart.title,(width-4)/2,gate==null?35:57,width-8,ink,3);
                DrawMenuCentered(chart.difficulty+" "+chart.level,(width-4)/2,gate==null?60:80,selected?MenuColor(8388736):Color.cyan);
                if(gate==null)
                {
                    if(i==2)ShopWrap(soundscanCatalog.challenges[path.challenge].description,2,77,width-8,ink,3);
                    DrawMenuCentered(Math.Floor(SoundscanLogic.Multiplier(soundscanCatalog,scanDifficulty,i,path.challenge)*100)+"%",(width-4)/2,104,selected?Color.black:Color.yellow);
                }
                else
                {
                    DrawMenuCentered("Clear the challenge to proceed!",(width-4)/2,29,ink);
                    string req=ScanGaugeName(gate.decrypt)+(gate.grade<0?"":" / Reach grade "+ScoreGrade.NameForIndex(gate.grade)+" or higher");
                    DrawMenuCentered(req,(width-4)/2,100,ink);
                }
                PixelCanvas.EndGroup();
                if(GUI.Button(new Rect(x,29,width,120),GUIContent.none,GUIStyle.none)){if(selected)ConfirmScanPath();else scanPath=i;}
            }
            NativeSprite("sp_soundscan_mapdetails",gate==null?0:1,0,153,1,1,1,ScanColor);
            MenuFont.Draw(progress.points+" / "+map.maxEp+" EP",12,163,ScanColor);
            var next=Array.Find(map.rewards,r=>r.ep>progress.points);if(next!=null)MenuFont.Draw("Next: "+next.ep+" EP",310,163,ScanColor,2);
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
            ScanWindow(14,12,292,151);DrawMenuWrapped(SongTitle,160,30,280,Color.white,2);
            DrawMenuCentered(Chart.difficulty+" "+Chart.level,160,48,ScanColor);
            string jacket="song_"+JacketKey+"_0";Texture2D image=MenuJacket();if(image==null && art.TryGetValue(jacket,out var fallback))image=fallback;
            if(image!=null){GUI.color=Color.white;PixelCanvas.DrawHighResolutionTexture(new Rect(24,58,89,89),image);}
            string[] values={profile.noteSounds==0?"OFF":"TYPE "+profile.noteSounds,TopNumberDisplay.Labels[profile.topNumberMode],profile.speed.ToString("0.0"),mirror?"ON":"OFF",scanConfirmReturn==ScanPage.ArcadePaths?"DISABLED":scanBoost==0?"OFF":scanBoost+" TICKET"+(scanBoost==1?"":"S")};
            string[] names={"Note Sounds","Top Display","Scroll Speed","Mirror Mode","Boost"};
            for(int i=0;i<5;i++)
            {if(scanRow==i)Rect(120,57+18*i,177,17,Color.white);var ink=scanRow==i?Color.black:Color.white;MenuFont.Draw(names[i],123,58+18*i,ink);MenuFont.Draw(values[i],293,66+18*i,ink,2);}
            MenuFont.Draw(autoplay?"REVIEW AUTOPLAY (no progress)":"ENTER Start   ESC Back",160,166,autoplay?Color.yellow:Color.white,1);
        }
    }
}
