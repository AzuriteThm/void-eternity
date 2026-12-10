using System;
using VisionStarchasers;

static class HudAnimationTests
{
    static int count;
    static void Check(bool value,string message){count++;if(!value)throw new Exception("FAILED: "+message);}
    static bool Near(double a,double b)=>Math.Abs(a-b)<1e-6;
    static JudgementFeedback Hit(int kind,double time,double error,Judgement judgement=Judgement.ACritical,FeedbackStyle style=FeedbackStyle.Hit)
        => new JudgementFeedback(kind,0,judgement,time,error,style);
    static void Main()
    {
        var hud=new HudAnimationState(100,0);hud.Advance(.01,20000,10);
        Check(Near(hud.Score,2158.8) && Near(hud.Ex,.6),"original score/EX catch-up rates");
        hud.Advance(.1,20000,10);Check(hud.Score==20000 && Near(hud.Ex,6),"score never overshoots its target");
        hud.Advance(.2,20000,10);Check(hud.Score==20000 && hud.Ex==10,"EX catches up independently");
        hud.Advance(.2,21000,11);Check(hud.Score==20000 && hud.Ex==10,"frozen chart time freezes display smoothing");
        foreach(int fps in new[]{30,60,240})
        {
            var frame=new HudAnimationState(50,0);
            for(int i=1;i<=fps*2;i++)frame.Advance((double)i/fps,1010000,1000);
            Check(Near(frame.Score,863520) && Near(frame.Ex,120),"HUD catch-up is frame-rate independent");
        }
        Check(!hud.HasJudgement && hud.ComboOffset(0)==0 && hud.EarlyLateAlpha(0)==0,"fresh HUD has no stale transient state");
        hud.Hit(Hit(0,1,.01),1);
        Check(hud.HasJudgement && hud.ComboOffset(1)==3,"successful judgement begins original combo bounce");
        Check(Near(hud.ComboOffset(1.5),.09375) && hud.ComboOffset(2)==0,"combo uses one-second EaseOutQuint");
        Check(hud.JudgementScale(1)==1.125 && hud.JudgementScale(1.5)==1,"large judgement pulses from 1.125 to 1");
        Check(hud.JudgementY(1)==27 && hud.JudgementY(1.5)==24,"compact judgement moves from y27 to y24");
        Check(hud.HasJudgement && hud.JudgementY(10)==24,"last judgement remains visible after its animation settles");
        hud.Hit(Hit(0,1.1,0,Judgement.Failed,FeedbackStyle.Indicator),0);
        Check(hud.ComboHitTime==1 && hud.Judgement==Judgement.Failed,"FAILED updates judgement without triggering combo bounce");

        var early=new HudAnimationState(10,0);
        early.Hit(Hit(0,1,-.035),1);Check(early.EarlyLateAlpha(1)==0,"early-plus AC boundary excluded");
        early.Hit(Hit(0,2,-.035001),1);Check(early.EarlyLateError==-.035001 && early.EarlyLateTime==2,"early-plus accepts errors outside AC");
        Check(early.EarlyLateAlpha(4)==1 && Near(early.EarlyLateAlpha(4.5),.5) && early.EarlyLateAlpha(5)==0,"original alpha starts at 3 and decays by one per second");
        early.Hit(Hit(1,6,.2),1);Check(early.EarlyLateTime==2,"ordinary bumpers do not generate early-plus text");
        early.Hit(Hit(2,6,.12),1);Check(early.EarlyLateTime==2,"hold heads do not generate early-plus text");
        early.Hit(Hit(8,6,.06),0);Check(early.EarlyLateTime==2,"early-plus disabled mode");
        early.Hit(Hit(8,6,.07),2);Check(early.EarlyLateTime==2,"early-plus CRITICAL boundary excluded");
        early.Hit(Hit(8,7,.070001),2);Check(early.EarlyLateTime==7,"timing bumper errors use selected threshold");
        early.Hit(Hit(0,8,.2,Judgement.Failed,FeedbackStyle.Indicator),1);Check(early.EarlyLateTime==7,"timeout cleanup cannot fabricate an input timing value");

        Check(HudAnimationState.PauseBar(0,false)==0 && HudAnimationState.PauseMenu(0,false)==0,"pause starts collapsed");
        Check(Near(HudAnimationState.PauseBar(.1,false),.9375) && HudAnimationState.PauseMenu(.1,false)==0,"pause bar expands before delayed menu");
        Check(HudAnimationState.PauseBar(.25,false)==1 && Near(HudAnimationState.PauseMenu(.25,false),.75),"pause menu has original 0.2-second delay");
        Check(Near(HudAnimationState.PauseMenu(.45,false),1),"pause entry settles at 0.45 seconds");
        Check(HudAnimationState.PauseBar(0,true)==1 && HudAnimationState.PauseMenu(0,true)==1,"resume starts fully open");
        Check(Near(HudAnimationState.PauseBar(.125,true),.03125),"resume contracts with EaseOutExpo");
        Check(HudAnimationState.PauseBar(.25,true)==0 && HudAnimationState.PauseMenu(.25,true)==0,"resume completes after original 0.25-second delay");
        Console.WriteLine("PASS: "+count+" HUD animation/display assertions.");
    }
}
