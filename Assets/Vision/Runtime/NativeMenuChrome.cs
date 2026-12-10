using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        double menuStatsPosition,menuTooltipTime;
        readonly double[] menuSmoothedStats=new double[6];
        readonly SongOriginShortcut originShortcut=new SongOriginShortcut();
        static readonly string[] menuTooltipKeys={"F3","S","D","E"};
        void CancelOriginLink()=>originShortcut.Cancel();
        void UpdateOriginLink()
        {
            var keyboard=Keyboard.current;if(keyboard==null || menuEntries.Count==0){CancelOriginLink();return;}
            if(Down(Key.LeftShift)||Down(Key.RightShift))originShortcut.Press(Song.key,Song.origin?.url);
            foreach(var key in keyboard.allKeys)
                if(key.keyCode!=Key.LeftShift && key.keyCode!=Key.RightShift && key.wasPressedThisFrame){CancelOriginLink();break;}
            if((keyboard.leftShiftKey.wasReleasedThisFrame || keyboard.rightShiftKey.wasReleasedThisFrame) && !keyboard.leftShiftKey.isPressed && !keyboard.rightShiftKey.isPressed)
            {string url=originShortcut.Release(Song.key);if(url!=null)Application.OpenURL(url);}
        }
        void SetMenuStatsPage(int page){menuStatsPage=SongMenuLogic.Wrap(page,4);CancelOriginLink();MenuSound("sfx_note_hit");}
        void ChangeMenuStatsPage(int direction)=>SetMenuStatsPage(menuStatsPage+direction);
        void UpdateMenuChrome()
        {
            menuStatsPosition=MenuChromeLogic.PagePosition(menuStatsPosition,menuStatsPage,Time.unscaledDeltaTime);
            menuTooltipTime+=Time.unscaledDeltaTime*.6;
            double blend=1-Math.Pow(.8,Time.unscaledDeltaTime*60);
            for(int i=0;i<6;i++)menuSmoothedStats[i]+=((Chart.menuStats!=null && i<Chart.menuStats.Length?Chart.menuStats[i]:0)-menuSmoothedStats[i])*blend;
        }
        void DrawMenuKey(string label,float x,float y,int align=0)
        {
            float width=MenuFont.Metrics.Measure(label),offset=align==2?width:align==1?(float)Math.Floor(width/2):0;
            Rect(x-2-offset,y-1,width+3,11,Color.white);
            MenuFont.Draw(label,x-offset,y,Color.black);
        }
        void DrawMenuProfileAndTooltip()
        {
            // scene_songselect_old places o_ratingBox at (1,14).
            const float x=1,y=14;
            NativeSprite("sp_ratingBoxClasses",0,x,y);
            NativeSprite("sp_classes",Math.Max(0,Math.Min(13,profile.highestClass)),x+1,y+1);
            RatingStyle(profile.rating,out int font,out int stars);
            NativeSprite("sp_rate1225_star",font*6+5,x+48,y+2,45f/7,15f/7);
            resultRatingFonts[font].Draw(profile.rating.ToString("F3",CultureInfo.InvariantCulture),x+93,y+6,Color.white,2);
            NativeSprite("sp_rate1225_star",font*6+stars,x+50,y+6);
            int tooltip=(int)menuTooltipTime%4;
            DrawMenuKey(menuTooltipKeys[tooltip],102,19);
            NativeSprite("sp_songselect_tooltips",tooltip,131,17);
        }
        void DrawMenuFooter()
        {
            string points=profile.points.ToString(CultureInfo.InvariantCulture),battery=profile.battery.ToString(CultureInfo.InvariantCulture);
            float pointsWidth=MenuFont.Metrics.Measure(points),batteryWidth=MenuFont.Metrics.Measure(battery);
            NativeSprite("sp_points",0,309,169);
            MenuFont.Draw(points,307,169,MenuColor(7158247),2);
            NativeSprite("sp_battery",0,294-pointsWidth,169);
            MenuFont.Draw(battery,292-pointsWidth,169,MenuColor(16644729),2);
            float sourceX=batteryWidth+pointsWidth+30,packRight=320-sourceX-3;
            // Unity's serializer can materialize JSON null as an empty nested
            // object; a usable origin requires both its label and web address.
            if(menuEntries.Count>0 && !string.IsNullOrEmpty(Song.origin?.name) && !string.IsNullOrEmpty(Song.origin.url))
            {
                float right=320-sourceX,width=MenuFont.Metrics.Measure(Song.origin.name);
                MenuFont.Draw(Song.origin.name,right,169,MenuColor(55551),2);
                DrawMenuKey("SHIFT",317-sourceX-width,169,2);
                packRight=317-sourceX-width-MenuFont.Metrics.Measure("SHIFT")-5;
            }
            DrawMenuKey("W",2,169);
            PixelCanvas.BeginGroup(new Rect(11,168,Math.Max(0,packRight-11),12));
            MenuFont.Draw(CurrentPackName,0,1,Color.white);
            PixelCanvas.EndGroup();
        }
        void DrawMenuStatistics()
        {
            PixelCanvas.BeginGroup(new Rect(209,120,111,46));
            try
            {
                for(int page=0;page<4;page++)
                {
                    float x=(float)(111*(page-menuStatsPosition));if(x<=-111 || x>=111)continue;
                    if(page==1){DrawMenuTechStats(x);continue;}
                    if(page==2)
                    {
                        int[] colors={6680357,13074689,4921598,16730805};
                        for(int slot=0;slot<4;slot++)
                        {
                            int index=ChartAtMenuSlot(slot);if(index<0)continue;var chart=Song.charts[index];
                            var record=MenuRecord(Song,chart);bool backstage=chart.difficulty=="BACKSTAGE";
                            MenuFont.Draw(chart.difficulty,x+4,3+slot*10,MenuColor(backstage?5329407:colors[slot]));
                            string value=record!=null && ScoreGrade.Index(record.score)<10 && chart.constant>=0?chart.constant.ToString("F1",CultureInfo.InvariantCulture):"??.?";
                            MenuFont.Draw(value,x+107,3+slot*10,Color.white,2);
                        }
                        continue;
                    }
                    var best=profile.Find(RecordKey);string[] labels,values;int[] inks;
                    if(page==0)
                    {
                        double length=menuMedia.TryGetValue(AudioKey,out var media)?media.songLength:0;int seconds=(int)Math.Round(length,MidpointRounding.AwayFromZero);
                        labels=new[]{"RECORD","BPM","LENGTH","NOTES"};inks=new[]{4500479,16757828,4521945,13059327};
                        values=new[]{(best?.score??0).ToString(),SongBpm,(seconds/60)+":"+(seconds%60).ToString("D2"),Chart.scoringNotes.ToString()};
                    }
                    else
                    {
                        labels=new[]{"EXGRADE","EX SCORE","COMBO","RATING"};inks=new[]{4500479,4521945,16757828,13059327};
                        int lamp=best?.allCritical==true?2:best?.fullCombo==true?1:0;
                        values=new[]{MenuChromeLogic.ExGrade(best?.exRatio??0),(best?.exScore??0).ToString(),(best?.maxCombo??0).ToString(),
                            (Chart.constant<0?0:ResultMath.Rating(best?.score??0,Chart.constant,lamp)).ToString("F3",CultureInfo.InvariantCulture)};
                    }
                    for(int i=0;i<4;i++){MenuFont.Draw(labels[i],x+4,3+i*10,MenuColor(inks[i]));MenuFont.Draw(values[i],x+107,3+i*10,Color.white,2);}
                }
            }
            finally{PixelCanvas.EndGroup();}
        }
        void DrawMenuTechStats(float x)
        {
            int rows=MenuChromeLogic.TechRows(Chart.menuStats);
            NativeSprite("sp_techstats2025",rows==6?0:1,x+4,3);
            for(int i=0;i<rows;i++)
            {
                double value=Math.Max(0,menuSmoothedStats[i]);float y=3+i*(rows==6?7:8);
                var color=Color.HSVToRGB((float)(value>200?(Time.unscaledTime*500%255)/255:(55+200*value/200)/255),200f/255,1);
                Rect(x+42,y,(float)(47*Math.Min(value,200)/200)+1,5,color);
                if(value>200)Rect(x+42,y,(float)(47*Math.Min(value-200,200)/200)+1,5,Color.white);
                menuTechFont.Draw(Math.Round(Chart.menuStats?[i]??0,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture),x+120,y,Color.white,2);
            }
        }
    }
}
