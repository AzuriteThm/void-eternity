using System;

namespace VisionStarchasers
{
    // Ordinary o_transitionsong / cc.Create / cc.EndStep from the supplied archive.
    // Special level-18 reveals and story/course variants use separate timelines.
    public static class SongTransition
    {
        public const double AlarmDelay=1.0/60, CardDuration=4, FadeDuration=2;
        public const double SwitchAt=AlarmDelay+CardDuration;
        public const double FinishedAt=SwitchAt+FadeDuration;
        public const double FailureHold=2.5;
        public static double FailureBadgeScale(double age)=>.8+.2*OutExpo(age/.5);
        public static bool CanPauseOpening(double age)=>age>=SwitchAt;
        public static double Clamp(double x)=>Math.Max(0,Math.Min(1,x));
        public static double OutExpo(double t)=>t>=1-1e-9?1:1-Math.Pow(2,-10*Clamp(t));
        public static double InExpo(double t)=>t<=0?0:Math.Pow(2,10*(Clamp(t)-1));
        public static double LeadIn(double firstNote)=>1.5-Math.Min(0,firstNote-1.5);
        public static double EndAt(double audioLength,double lastNote,double offsetMs)
            =>Math.Max(audioLength,lastNote+1.15)+Math.Abs(offsetMs)/1000;
        public static double BackgroundScale(double age)=>OutExpo(age/.75);
        public static double BackgroundAlpha(double age)=>1-OutExpo((age-SwitchAt)/2);
        public static double JacketX(double age)
        {
            double t=Clamp((age-AlarmDelay-1)/.5);
            return 108-70*(1-Math.Cos(t*Math.PI))/2;
        }
        public static double JacketY(double age)=>360-345*OutExpo((age-AlarmDelay)/1);
        public static double JacketAlpha(double age)=>OutExpo(age-AlarmDelay)*(1-Clamp(age-SwitchAt));
        public static void Drape(double age,int index,out double x,out double y)
        {
            double t=age-AlarmDelay;
            double enter=OutExpo((t-index/12.0)/(2.0/3));
            double leave=InExpo(age-SwitchAt-index/12.0);
            x=7+18*index-180+180*enter+180*leave;
            y=360-180*enter-180*leave;
        }
        public static void Letter(double age,double start,int index,out double dy,out double alpha)
        {
            double enter=OutExpo((age-AlarmDelay-start-index*.02)/(1.0/6));
            double leave=Math.Pow(Clamp((age-SwitchAt-index*.02)/.25),5);
            dy=-20*(1-enter)+50*leave;alpha=enter*(1-leave);
        }
        public static double FinishAlpha(double age)=>age<=1?1:1-Clamp((age-1)*3);
        public static double FinishScaleX(double age)=>1+319*(1-Math.Pow(1-Clamp(age),2));
        public static double FinishScaleY(double age)=>1+179*(1-Math.Pow(1-Clamp(age),2));
        // GameMaker's positive angle turns anticlockwise in screen coordinates.
        public static double FinishAngle(double age)=>360*OutExpo(age);
        // o_2023results confirm: a fixed 45-degree square, scale 1 -> 320
        // over 60 frames (EaseOutQuad), then alpha -= .05 per 60 Hz step.
        public const double ResultExitSwitch=1,ResultExitEnd=1+1.0/3;
        public static double ResultExitScale(double age)=>1+319*(1-Math.Pow(1-Clamp(age),2));
        public static double ResultExitAlpha(double age)=>1-Clamp((age-ResultExitSwitch)*3);
        // Original draw uses `alpha`; its separate image_alpha tween is unused.
    }
}
