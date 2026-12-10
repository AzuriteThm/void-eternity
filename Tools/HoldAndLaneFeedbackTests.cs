using System;
using System.Collections.Generic;
using VisionStarchasers;

static class HoldAndLaneFeedbackTests
{
    static int checks;
    static void Check(bool ok,string message){checks++;if(!ok)throw new Exception("FAILED: "+message);}
    static bool Near(double a,double b)=>Math.Abs(a-b)<1e-6;
    static RhythmSession Hold(int ticks=0) => new RhythmSession(new[]{
        new NoteData{kind=NoteKinds.Hold,lane=0,time=1,end=3,ticks=ticks,tickInterval=.5}});
    static void Main()
    {
        foreach(int fps in new[]{30,60,240})foreach(int ticks in new[]{0,3})
            foreach(double early in new[]{.5,.15,.05,.001})
            {
                var s=Hold(ticks);var hits=new List<JudgementFeedback>();s.Judged+=hits.Add;
                var n=s.Notes[0];s.Press(0,1);
                double release=3-early;s.Release(0,release);
                Check(n.TailResolved && n.State==NoteState.Holding,"judged tail keeps its remaining ribbon alive");
                Check(s.Finished && s.Resolved==ticks+2,"release keeps the original score timing after all sustain units");
                Check(s.LastJudgement==(early<=.15?Judgement.ACritical:Judgement.Good),"release tolerance and GOOD grade are unchanged");
                Check(GameplayLayout.HoldAlpha(n)==.5f,"released ribbon dims to half opacity");
                int resolved=s.Resolved;
                for(double t=release+1.0/fps;t<3-1e-7;t+=1.0/fps)
                {
                    s.Tick(t);
                    Check(n.State==NoteState.Holding && s.Resolved==resolved,"released ribbon remains visible on every frame before holdEnd");
                }
                s.Press(0,s.LastTime);
                Check(n.State==NoteState.Holding && GameplayLayout.HoldAlpha(n)==.5f,"re-press cannot hide or brighten an already judged tail");
                s.Tick(3);
                Check(n.State==NoteState.Complete,"ribbon disappears when its tail reaches the judgement line");
                s.Release(0,3.1);s.Tick(4);
                Check(s.Resolved==resolved && hits.Count==ticks+2,"ribbon retention never duplicates scoring or feedback");
            }
        var missing=Hold(3);missing.Tick(1.2);
        Check(missing.Notes[0].State==NoteState.Holding && GameplayLayout.HoldAlpha(missing.Notes[0])==.5f,"missed head leaves a dim ribbon");
        var recover=Hold(3);recover.Press(0,1);recover.Release(0,1.6);recover.Press(0,2.1);recover.Tick(2.5);
        Check(recover.Notes[0].State==NoteState.Holding && recover.Counts[4]==0,"remaining sustain units can recover after an early release");
        Check(recover.Resolved==recover.TotalUnits && GameplayLayout.HoldAlpha(recover.Notes[0])==.5f,"recovered sustain score does not destroy or brighten the remaining ribbon");
        recover.Tick(3);Check(recover.Notes[0].State==NoteState.Complete,"recovered ribbon retires at its actual end");
        var pending=Hold(3);pending.Press(0,1);pending.Release(0,1.1);pending.Tick(3);
        Check(pending.Finished && pending.Notes[0].State==NoteState.Complete,"expired sustain units retire with the ribbon");

        var beam=new OriginalLaneFeedback();
        for(int lane=0;lane<4;lane++)Check(beam.Width(lane,0)==0 && beam.Height(lane,0)==0,"fresh song has no stale key beam");
        foreach(int mask in new[]{1,2,4,8,5,10,15})
        {
            beam=new OriginalLaneFeedback();beam.SetHeldMask(mask,1);
            for(int lane=0;lane<4;lane++)
            {
                bool down=(mask&(1<<lane))!=0;
                Check(beam.Width(lane,1)==(down?1:0) && beam.Height(lane,1)==0,"only physical input lanes start a beam, at full width and zero height");
                Check(Near(beam.Height(lane,1.03125),down?.875:0),"press height follows original OutCubic rise");
                Check(beam.Height(lane,1.0625)==(down?1:0),"beam reaches native height after 62.5 ms");
            }
            beam.SetHeldMask(mask,2);
            for(int lane=0;lane<4;lane++)Check(beam.Width(lane,10)==((mask&(1<<lane))!=0?1:0),"held input stays lit without repeated judgements");
            beam.SetHeldMask(0,10);
            for(int lane=0;lane<4;lane++)
            {
                bool down=(mask&(1<<lane))!=0;
                Check(Near(beam.Width(lane,10.125),down?.125:0),"release contracts width instead of fading a rectangle");
                Check(beam.Height(lane,10.125)==(down?1:0),"release retains beam height");
                Check(beam.Width(lane,10.25)==0,"released beam ends after 250 ms");
            }
        }
        beam=new OriginalLaneFeedback();beam.SetHeldMask(1,1);beam.SetHeldMask(0,1.04);beam.SetHeldMask(1,1.08);
        Check(beam.Width(0,1.08)==1 && beam.Height(0,1.08)==0,"rapid re-press resets the original expansion");
        beam.SetHeldMask(1,1.1);
        Check(beam.Height(0,1.1425)==1,"unchanged held state does not restart the rise");
        beam.SetHeldMask(0,2);
        float frozen=beam.Width(0,2.1);
        for(int i=0;i<60;i++)beam.SetHeldMask(0,2.1);
        Check(beam.Width(0,2.1)==frozen,"paused chart time freezes the key beam tween");
        Check(OriginalLaneFeedback.Alpha==.125f,"original draw multiplier times the default 50 percent beam opacity");
        Console.WriteLine("PASS: "+checks+" hold lifetime and original key beam assertions.");
    }
}
