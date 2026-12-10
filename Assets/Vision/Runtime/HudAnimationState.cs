using System;

namespace VisionStarchasers
{
    public sealed class HudAnimationState
    {
        readonly int scoringUnits;
        double previousTime;
        public double Score {get;private set;}
        public double Ex {get;private set;}
        public double ComboHitTime {get;private set;}=double.NegativeInfinity;
        public double JudgementTime {get;private set;}=double.NegativeInfinity;
        public Judgement Judgement {get;private set;}
        public bool HasJudgement => !double.IsNegativeInfinity(JudgementTime);
        public double EarlyLateTime {get;private set;}=double.NegativeInfinity;
        public double EarlyLateError {get;private set;}
        public HudAnimationState(int units,double startTime)
        {scoringUnits=Math.Max(1,units);previousTime=startTime;}
        public void Advance(double now,int targetScore,int targetEx)
        {
            double dt=Math.Max(0,now-previousTime);previousTime=now;
            // cc_Step_2 0x01fc..0x02b0: linear catch-up, never overshoot.
            Score=Math.Min(targetScore,Score+dt*60*359800/scoringUnits);
            Ex=Math.Min(targetEx,Ex+dt*60);
        }
        public void Hit(JudgementFeedback hit,int earlyLateMode)
        {
            JudgementTime=hit.Time;Judgement=hit.Judgement;
            if(hit.Judgement!=VisionStarchasers.Judgement.Failed)ComboHitTime=hit.Time;
            double threshold=earlyLateMode==1?RhythmSession.ACriticalWindow:RhythmSession.CriticalWindow;
            if(earlyLateMode>0 && (hit.Kind==NoteKinds.Chip || hit.Kind==NoteKinds.TimingBumper)
                && (hit.Style&FeedbackStyle.Sound)!=0 && Math.Abs(hit.Error)>threshold+1e-9)
            {EarlyLateTime=hit.Time;EarlyLateError=hit.Error;}
        }
        static double Clamp(double value) => Math.Max(0,Math.Min(1,value));
        static double OutQuint(double t) => 1-Math.Pow(1-Clamp(t),5);
        public double ComboOffset(double now) => 3*(1-OutQuint(now-ComboHitTime));
        public double JudgementScale(double now) => 1+.125*(1-OutQuint((now-JudgementTime)/.5));
        public double JudgementY(double now) => 24+3*(1-OutQuint((now-JudgementTime)/.5));
        public double EarlyLateAlpha(double now) => Clamp(3-(now-EarlyLateTime));
        static double OutExpo(double t) => t<=0?0:t>=1?1:1-Math.Pow(2,-10*t);
        public static double PauseBar(double elapsed,bool closing) => closing?1-OutExpo(elapsed/.25):OutExpo(elapsed/.25);
        public static double PauseMenu(double elapsed,bool closing) => closing?1-OutExpo(elapsed/.25):OutExpo((elapsed-.2)/.25);
    }
}
