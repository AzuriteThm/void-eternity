using System;

namespace VisionStarchasers
{
    // o_pressindicator Other_10/11: full width on press, 62.5 ms OutCubic
    // height rise; release contracts width 1 -> 0 in 250 ms, retaining height.
    // Driven by physical lane state, independently of judgement/particles.
    public sealed class OriginalLaneFeedback
    {
        readonly bool[] pressed=new bool[4],seen=new bool[4];
        readonly double[] pressedAt=new double[4],releasedAt=new double[4];
        // define_options reads lanebeamopacity with a default of 0.5.
        public const float Alpha=.25f*.5f;
        public static float DrawAlpha(float opacity) => .25f*Math.Max(0,Math.Min(1,opacity));
        public void SetHeldMask(int mask,double now)
        {
            if((mask&~15)!=0)throw new ArgumentOutOfRangeException(nameof(mask));
            for(int lane=0;lane<4;lane++)
            {
                bool down=(mask&(1<<lane))!=0;
                if(down==pressed[lane])continue;
                pressed[lane]=down;
                if(down){seen[lane]=true;pressedAt[lane]=now;}
                else releasedAt[lane]=now;
            }
        }
        static double Clamp(double t) => Math.Max(0,Math.Min(1,t));
        public float Width(int lane,double now) => !seen[lane]?0:pressed[lane]?1
            :(float)Math.Pow(1-Clamp((now-releasedAt[lane])/.25),3);
        public float Height(int lane,double now) => !seen[lane]?0
            :(float)(1-Math.Pow(1-Clamp((now-pressedAt[lane])/.0625),3));
    }
}
