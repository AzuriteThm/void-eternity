using System;

namespace VisionStarchasers
{
    // get_score_grade / get_grade_string / draw_text_grade_colour.
    public static class ScoreGrade
    {
        static readonly int[] thresholds={600000,800000,850000,900000,950000,980000,990000,1000000,1004000,1008000,1009000,1010000};
        static readonly string[] names={"VS","V+","V","SS+","SS","S+","S","AA","A","B","C","D","E",""};
        static readonly int[] colors={12255487,7209215,11960319,16727807,12871423,16733664,16741283,16769371,8060761,5826815,5800701,6776317,8421504};
        public const int VsStart=12255487,VsEnd=16769024;
        public static int Index(int score)
        {
            if(score==0)return 13;
            for(int i=0;i<thresholds.Length;i++)if(score<thresholds[i])return 12-i;
            return 0;
        }
        public static string Name(int score)=>names[Index(score)];
        public static string NameForIndex(int index)=>names[Math.Max(0,Math.Min(13,index))];
        public static int Color(int index)=>colors[Math.Max(0,Math.Min(12,index))];
    }
}
