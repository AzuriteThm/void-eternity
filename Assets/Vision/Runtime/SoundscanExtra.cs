using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        static readonly int[][] ArcadeRanges={new[]{30,40,40,40,40,50,50,50,50,60,60,60,60,70,70,70,70,80,80,80},new[]{70,70,70,80,80,80,80,90,90,90,90,100,100,100,100,110,110,110,110,110},new[]{100,110,110,110,110,116,116,124,120,124,120,129,125,134,130,139,135,144,140,144},new[]{130,139,135,139,135,144,140,144,140,149,145,149,145,154,150,154,150,159,155,159}};
        static readonly double[] ViceMultipliers={1,1.1,1.2,1.35,1.5,1.75,2,2.5};
        void UpdateExtraScan(int move,int horizontal)
        {
            if(scanPage==ScanPage.Arcade)
            {
                if(move!=0){scanRow=SongMenuLogic.Wrap(scanRow+move,4);scanVice=0;}
                if(horizontal!=0)scanVice=SongMenuLogic.Wrap(scanVice+horizontal,Math.Min(7,profile.soundscan.viceUnlocks[scanRow])+1);
                if(Down(Key.Escape)){scanPage=ScanPage.Maps;return;}
                if(Down(Key.Enter))StartArcade(scanRow);
            }
            else if(scanPage==ScanPage.ArcadePaths)
            {
                if(horizontal!=0)scanPath=SongMenuLogic.Wrap(scanPath+horizontal,3);
                if(Down(Key.Escape)){scanPage=ScanPage.Arcade;return;}
                if(Down(Key.H))HealArcade();
                if(Down(Key.LeftShift) || Down(Key.RightShift))
                {
                    if(!ScanTransaction(()=>{var a=ScanArcade;int cost=250+50*a.rerolls;if(a.ap<cost)return false;a.ap-=cost;a.rerolls++;GenerateArcadePaths(a);return true;}))ScanMessage("Not enough AP.");
                }
                if(Down(Key.Enter))
                {scanSelected=ScanArcade.paths[scanPath];scanRunGate=null;scanRunMultiplier=1;OpenScanConfirm(ScanPage.ArcadePaths);}
            }
            else if(scanPage==ScanPage.ArcadeReward)
            {
                if(horizontal!=0)scanRow=SongMenuLogic.Wrap(scanRow+horizontal,5);
                if(Down(Key.Enter))ClaimArcadeReward();
            }
            else if(scanPage==ScanPage.VoidSongs)
            {
                if(move!=0){scanVoidCursor=SongMenuLogic.Wrap(scanVoidCursor+move,scanVoidSongs.Count);scanVoidChart=0;}
                var song=Array.Find(catalog.songs,s=>s.id==scanVoidSongs[scanVoidCursor]);
                if(horizontal!=0)
                {
                    do{scanVoidChart=SongMenuLogic.Wrap(scanVoidChart+horizontal,song.charts.Length);}while(!SoundscanLogic.SongUnlocked(profile,song,song.charts[scanVoidChart]));
                }
                if(Down(Key.Escape)){scanPage=ScanPage.Maps;return;}
                if(Down(Key.Enter)){scanPage=ScanPage.VoidChallenges;scanRow=scanVoidChallenge;}
            }
            else if(scanPage==ScanPage.VoidChallenges)
            {
                if(move!=0 || horizontal!=0)scanRow=SongMenuLogic.Wrap(scanRow+move+horizontal,31);
                if(Down(Key.Escape)){scanPage=ScanPage.VoidSongs;return;}
                if(Down(Key.Enter))
                {
                    scanVoidChallenge=scanRow;scanSelected=new SoundscanPath{song=scanVoidSongs[scanVoidCursor],chart=scanVoidChart,challenge=scanRow};scanRunGate=null;scanRunMultiplier=1;
                    OpenScanConfirm(ScanPage.VoidSongs);
                }
            }
        }
        void OpenVoidSongs()
        {
            scanVoidSongs.Clear();foreach(var path in SoundscanLogic.Pool(catalog,profile,true))if(!scanVoidSongs.Contains(path.song))scanVoidSongs.Add(path.song);
            scanVoidCursor=Mathf.Clamp(scanVoidCursor,0,Math.Max(0,scanVoidSongs.Count-1));scanVoidChart=0;scanPage=ScanPage.VoidSongs;
            if(scanVoidSongs.Count==0){scanPage=ScanPage.Maps;ScanMessage("No unlocked songs.");}
        }
        void StartArcade(int difficulty)
        {
            scanArcadeDifficulty=difficulty;
            if(!ScanTransaction(()=>
            {
                var a=ScanArcade;
                if(a==null)
                {if(profile.soundscan.arcadeTickets<=0)return false;profile.soundscan.arcadeTickets--;a=new SoundscanArcade{difficulty=difficulty,vice=scanVice};GenerateArcadePaths(a);profile.soundscan.arcade.Add(a);}
                return true;
            })){ScanMessage("An Arcade Ticket is required.");return;}
            scanPath=0;scanRow=0;scanPage=ScanArcade.rewardPending?ScanPage.ArcadeReward:ScanPage.ArcadePaths;
        }
        void GenerateArcadePaths(SoundscanArcade a)
        {
            var pool=SoundscanLogic.Pool(catalog,profile,true,true);a.paths=new SoundscanPath[3];
            int stage=Mathf.Clamp(a.stage-1,0,9),lo=ArcadeRanges[a.difficulty][stage*2],hi=ArcadeRanges[a.difficulty][stage*2+1];
            for(int i=0;i<3;i++)
            {
                var path=SoundscanLogic.Pick(catalog,pool,Math.Floor(lo+scanRandom.NextDouble()*(hi+.9-lo)),true,scanRandom);
                path.challenge=(a.vice>=7 || i>0 && scanRandom.NextDouble()*5>(a.vice>=4?3:4))?scanRandom.Next(1,30):0;a.paths[i]=path;
            }
            // The original shuffles challenge placement, so LIGHT is not always free.
            for(int i=2;i>0;i--){int at=scanRandom.Next(i+1),challenge=a.paths[i].challenge;a.paths[i].challenge=a.paths[at].challenge;a.paths[at].challenge=challenge;}
        }
        int ArcadeHealCost(SoundscanArcade a)
        {
            int[][] costs={new[]{40,60,70,80},new[]{55,80,95,110},new[]{70,100,120,140},new[]{85,120,145,170}};
            int value=a.heals<4?costs[a.heals][a.difficulty]:new[]{100,140,170,200}[a.difficulty]+new[]{10,15,20,25}[a.difficulty]*(a.heals-4);
            return (int)Math.Ceiling(value*(a.vice>=3?1.5:1));
        }
        void HealArcade()
        {
            if(!ScanTransaction(()=>
            {var a=ScanArcade;int cost=ArcadeHealCost(a);if(a.ap<cost || a.hp>=100 || a.vice>=6)return false;a.ap-=cost;a.hp=Math.Min(100,a.hp+new[]{18,15,15,12}[a.difficulty]);a.heals++;return true;}))ScanMessage("Healing unavailable or not enough AP.");
        }
        void CompleteArcadeSong()
        {
            var a=ScanArcade;if(a==null || a.rewardPending)return;
            if(lifeFailed)
            {
                SoundscanLogic.CreditPoints(profile,55*a.stage);SoundscanLogic.CreditBattery(profile,30*a.stage);profile.soundscan.arcade.Remove(a);return;
            }
            a.ap+=scanEarnings.total;a.totalAp+=scanEarnings.total;a.hp=gauge.Health;a.stage++;
            if(a.stage>=11){a.rewardPending=true;if(a.difficulty==3)profile.soundscan.arcadeChallenge=true;}
            else GenerateArcadePaths(a);
        }
        int ArcadeReward(SoundscanArcade a,int option)
        {double basis=((a.totalAp-a.ap)*.25+a.ap+100*a.difficulty)*ViceMultipliers[a.vice];return (int)Math.Round(basis*new[]{5,1/1.5,1/300.0,1/3.0,1/15.0}[option],MidpointRounding.AwayFromZero);}
        void ClaimArcadeReward()
        {
            if(ScanTransaction(()=>
            {
                var a=ScanArcade;if(a==null || !a.rewardPending)return false;int reward=ArcadeReward(a,scanRow);
                if(scanRow==0)SoundscanLogic.CreditPoints(profile,reward);else if(scanRow==1)SoundscanLogic.CreditBattery(profile,reward);
                else if(scanRow==2)profile.soundscan.medals+=reward;else if(scanRow==3)profile.pointsCapacity+=reward;else profile.batteryCapacity+=reward;
                for(int i=0;i<=a.difficulty;i++)profile.soundscan.viceUnlocks[i]=Math.Max(profile.soundscan.viceUnlocks[i],Math.Min(7,a.vice+1));
                profile.soundscan.arcade.Remove(a);return true;
            })){scanPage=ScanPage.Arcade;scanRow=0;scanVice=0;ScanMessage("Reward saved.",true);}
        }
        void DrawExtraScan()
        {
            if(scanPage==ScanPage.Arcade)
            {
                NativeSprite("sp_soundscan_arcademapselect",0,0,0);
                Rect(14,28,292,143,Color.black);DrawMenuCentered("ARCADE MODE",160,8,ScanColor);
                for(int i=0;i<4;i++)
                {
                    float y=37+27*i;bool selected=i==scanRow;ScanWindow(27,y,266,24,selected);var ink=selected?Color.black:Color.white;
                    MenuFont.Draw(SoundscanLogic.DifficultyNames[i],33,y+3,ink);
                    var a=profile.soundscan.arcade.Find(run=>run.difficulty==i);
                    MenuFont.Draw(a==null?"1 TICKET":"RESUME STAGE "+Math.Min(10,a.stage),286,y+12,ink,2);
                    if(GUI.Button(new Rect(27,y,266,24),GUIContent.none,GUIStyle.none)){if(selected)StartArcade(i);else{scanRow=i;scanVice=0;}}
                }
                DrawMenuCentered("Vice: "+scanVice+" / "+Math.Min(7,profile.soundscan.viceUnlocks[scanRow])+"  Reward: "+Math.Round(ViceMultipliers[scanVice]*100)+"%",160,150,ScanColor);
                DrawMenuCentered("LEFT/RIGHT Vice   ENTER Start   ESC Back",160,167,Color.white);
            }
            else if(scanPage==ScanPage.ArcadePaths)
            {
                var a=ScanArcade;DrawMenuCentered("ARCADE  STAGE "+a.stage+" / 10     AP "+a.ap+"     HP "+Math.Ceiling(a.hp),160,5,ScanColor);
                for(int i=0;i<3;i++)
                {
                    float x=23+92*i;var path=a.paths[i];var song=Array.Find(catalog.songs,s=>s.id==path.song);var chart=song.charts[path.chart];bool selected=i==scanPath;var ink=selected?Color.black:Color.white;
                    ScanWindow(x,29,90,120,selected);PixelCanvas.BeginGroup(new Rect(x+2,31,86,116));
                    DrawMenuWrapped(song.title,43,30,82,ink,3);DrawMenuCentered(chart.difficulty+" "+chart.level,43,59,ink);
                    ShopWrap(soundscanCatalog.challenges[path.challenge].description,2,74,82,ink,4);PixelCanvas.EndGroup();
                }
                DrawMenuCentered("SHIFT Reroll "+(250+50*a.rerolls)+"AP  H Heal "+ArcadeHealCost(a)+"AP",160,154,Color.white);
                DrawMenuCentered("LEFT/RIGHT Path   ENTER Select   ESC Save/Back",160,168,Color.white);
            }
            else if(scanPage==ScanPage.ArcadeReward)
            {
                var a=ScanArcade;DrawMenuCentered("RUN CLEARED! Choose one reward",160,18,ScanColor);
                string[] labels={"Points","Batteries","Medals","Max Points","Max Battery"};
                for(int i=0;i<5;i++)
                {float x=4+63*i;ScanWindow(x,72,60,45,scanRow==i);var ink=scanRow==i?Color.black:Color.white;DrawMenuCentered(labels[i],x+30,79,ink);DrawMenuCentered(ArcadeReward(a,i).ToString(),x+30,96,ink);}
                DrawMenuCentered("LEFT/RIGHT Choose   ENTER Claim",160,147,Color.white);
            }
            else if(scanPage==ScanPage.VoidSongs)
            {
                DrawMenuCentered("VOID   "+ScanProgress.points+" / "+ScanMap.maxEp+" EP",160,4,Color.white);
                for(int n=-3;n<=3;n++)
                {
                    int at=SongMenuLogic.Wrap(scanVoidCursor+n,scanVoidSongs.Count);var song=Array.Find(catalog.songs,s=>s.id==scanVoidSongs[at]);
                    ScanWindow(19,31+(n+3)*18,282,16,n==0);DrawMenuWrapped(song.title,160,39+(n+3)*18,275,n==0?Color.black:Color.white,1);
                }
                var chosen=Array.Find(catalog.songs,s=>s.id==scanVoidSongs[scanVoidCursor]);DrawMenuCentered(chosen.charts[scanVoidChart].difficulty+" "+chosen.charts[scanVoidChart].level,160,162,Color.white);
            }
            else if(scanPage==ScanPage.VoidChallenges)
            {
                DrawMenuCentered("SELECT CHALLENGE",160,12,Color.white);
                var c=soundscanCatalog.challenges[scanRow];ScanWindow(24,58,272,71);DrawMenuCentered(c.shortDescription,160,65,ScanColor);ShopWrap(c.description,34,85,252,Color.white,3);
                DrawMenuCentered("ARROWS Choose   ENTER Confirm   ESC Back",160,155,Color.white);
            }
        }
    }
}
