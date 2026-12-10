using System;
using System.Globalization;

namespace VisionStarchasers
{
    // o_combodisplay Other_12 / op_minusscore values in the original archive.
    public static class TopNumberDisplay
    {
        public static readonly string[] Labels={"OFF","COMBO","EX SCORE","ACC. SCORE","MAX SCORE","ACCURACY","X-ACCURACY"};
        public static string Text(int mode,RhythmSession session)
        {
            switch(mode)
            {
                case 1:return session.Combo.ToString(CultureInfo.InvariantCulture);
                case 2:return session.ExScore.ToString(CultureInfo.InvariantCulture);
                case 3:return session.Score.ToString(CultureInfo.InvariantCulture);
                case 4:return session.MaximumScore.ToString(CultureInfo.InvariantCulture);
                case 5:return session.Accuracy.ToString("F2",CultureInfo.InvariantCulture)+"%";
                case 6:return session.XAccuracy.ToString("F2",CultureInfo.InvariantCulture)+"%";
                default:return "";
            }
        }
    }
}
