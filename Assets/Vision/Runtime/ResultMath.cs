using System;
namespace VisionStarchasers
{
    public static class ResultMath
    {
        // flash_screen(1, c_white, 80): TweenEasyFade uses 60 Hz frame units.
        public static double FlashAlpha(double age)=>age<0?0:Math.Pow(1-Math.Min(1,age/(80.0/60)),5);
        public static double Rating(int score,double constant,int clearType)
        {
            constant=Math.Round(constant*10,MidpointRounding.AwayFromZero)/10;
            double value=score>=1008000?constant+2.8:score>=1000000?(score-1000000)/10000.0+constant+2:
                score>=980000?(score-980000)/20000.0+constant+1:score>=950000?(score-950000)/60000.0+constant+.5:(score-950000)/50000.0+constant+.5;
            return (score<600000?0:Math.Max(0,value))+clearType*.1;
        }
        public static double ExRating(double ratio,double constant)
        {
            constant=Math.Round(constant*10,MidpointRounding.AwayFromZero)/10;
            double factor=ratio>=1?1:ratio>=.99?(ratio-.99)*2+.98:ratio>=.98?(ratio-.98)*3+.95:
                ratio>=.96?(ratio-.96)*5+.85:ratio>=.93?(ratio-.93)*5+.7:ratio>=.9?(ratio-.9)*6.666666666666667+.5:ratio>=.8?(ratio-.8)*2.5+.25:0;
            return Math.Max(0,Math.Round((constant/9)*100,MidpointRounding.AwayFromZero)/100*factor);
        }
    }
}
