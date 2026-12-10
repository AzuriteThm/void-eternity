using System;

namespace VisionStarchasers
{
    public static class MenuChromeLogic
    {
        public static int TechRows(double[] stats)=>stats!=null && stats.Length>5 && stats[5]>0?6:5;
        // Native Step lerp(...,.2), expressed independently of render frame rate.
        public static double PagePosition(double value,int target,double dt)
        {double result=target+(value-target)*Math.Pow(.8,Math.Max(0,dt)*60);return Math.Abs(result-target)<.001?target:result;}
        public static string ExGrade(double ratio)=>ratio>=1?"MAX":ratio>=.99?"PLATINUM":ratio>=.98?"GOLD":ratio>=.96?"SILVER":ratio>=.93?"BRONZE":ratio>=.9?"GOOD":ratio>=.8?"OKAY":"NONE";
    }
    public sealed class SongOriginShortcut
    {
        string song,url;
        public void Press(string key,string target)
        {
            Cancel();
            if(Uri.TryCreate(target,UriKind.Absolute,out var uri) && (uri.Scheme=="https" || uri.Scheme=="http")){song=key;url=target;}
        }
        public void Cancel(){song=url=null;}
        public string Release(string key){string result=key==song?url:null;Cancel();return result;}
    }
}
