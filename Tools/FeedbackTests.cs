using System;
using System.Collections.Generic;
using System.Linq;
using VisionStarchasers;

static class FeedbackTests
{
    static int assertions;
    static void Check(bool ok,string message)
    {assertions++;if(!ok)throw new Exception("FAILED: "+message);}
    static NoteData N(int kind,int lane,float time=1) => new NoteData{kind=kind,lane=lane,time=time};
    static OriginalHitEffects Attach(RhythmSession session)
    {var fx=new OriginalHitEffects(123);session.Judged+=fx.Emit;return fx;}
    static void Main()
    {
        Check(DefaultBindings.CreateKeys().SequenceEqual(new[]{"E","F","J","I"}),"new profile uses EFJI");
        Check(DefaultBindings.UpgradeKeys(new[]{"D","F","J","K"},1).SequenceEqual(DefaultBindings.CreateKeys()),"legacy default layout migrates");
        Check(DefaultBindings.UpgradeKeys(new[]{"D","F","J","K"},2).SequenceEqual(new[]{"D","F","J","K"}),"explicit DFJK choice in current profile is preserved");
        var custom=new[]{"A","S","L","Semicolon"};var upgraded=DefaultBindings.UpgradeKeys(custom,1);
        Check(custom.SequenceEqual(upgraded) && !ReferenceEquals(custom,upgraded),"custom keys survive migration without aliasing");
        Check(DefaultBindings.UpgradeKeys(null,1).SequenceEqual(DefaultBindings.CreateKeys()),"missing keys recover to EFJI");
        Check(DefaultBindings.UpgradeKeys(new[]{"D"},2).SequenceEqual(DefaultBindings.CreateKeys()),"invalid key array recovers to EFJI");

        var chord=new RhythmSession(Enumerable.Range(0,4).Select(lane=>N(0,lane)));
        var events=new List<JudgementFeedback>();chord.Judged+=events.Add;
        var effects=Attach(chord);chord.InputFrame(15,0,1);
        Check(events.Count==4 && events.Select(e=>e.Lane).Distinct().Count()==4,"each chord judgement emits its own feedback");
        Check(effects.Indicators.Count==4 && effects.Particles.Count==48,"chord indicators and particles are not overwritten");
        Check(events.All(e=>e.Style==FeedbackStyle.Hit),"manual heads emit complete original hit feedback");
        foreach(var p in effects.Particles)
        {
            Check(p.Frame>=0 && p.Frame<(p.Diamond?4:5),"original particle frame range");
            Check(p.Diamond?p.Vy<=0:Math.Abs(p.Vx)<=.75 && Math.Abs(p.Vy)<=.4,"chip velocity ranges and upward diamond dust");
        }
        var ordinary=new RhythmSession(new[]{N(1,0)});var ordinaryFx=Attach(ordinary);ordinary.Press(1,1.1);
        var timing=new RhythmSession(new[]{N(8,0)});var timingFx=Attach(timing);timing.Press(1,1.1);
        Check(ordinaryFx.Indicators.Single().Judgement==Judgement.ACritical,"ordinary bumper indicator stays AC");
        Check(timingFx.Indicators.Single().Judgement==Judgement.Great,"timing bumper visual follows its actual GREAT judgement");
        Check(ordinaryFx.Particles.Count==16 && timingFx.Particles.Count==16,"both bumper types use wide emitters");
        Check(OriginalHitEffects.ColorRgb(Judgement.ACritical)==0xffff00 && OriginalHitEffects.ColorRgb(Judgement.Critical)==0xffff00
            && OriginalHitEffects.ColorRgb(Judgement.Great)==0x00ff00 && OriginalHitEffects.ColorRgb(Judgement.Good)==0x00ffff
            && OriginalHitEffects.ColorRgb(Judgement.Failed)==0xff0000,"original yellow/green/cyan/red mapping");
        for(int lane=0;lane<3;lane++)
        {
            var s=new RhythmSession(new[]{N(8,lane)});var fx=Attach(s);s.Press(lane,1);
            var dust=fx.Particles.Where(p=>p.Diamond).ToArray();
            Check(dust.Length==4,"wide diamond emission count");
            Check(lane==0?dust.All(p=>p.Vx<=0):lane==2?dust.All(p=>p.Vx>=0):dust.Any(p=>p.Vx<0)&&dust.Any(p=>p.Vx>0),"left/middle/right bumper spray direction");
        }
        var mirror=new RhythmSession(new[]{N(8,0)},true);var mirrorFx=Attach(mirror);mirror.Press(3,1);
        Check(mirrorFx.Particles.Where(p=>p.Diamond).All(p=>p.Vx>=0) && mirrorFx.Indicators.Single().CenterLane==3,"mirrored bumper moves its feedback and spray direction");

        var missed=new RhythmSession(new[]{N(0,0)});var missFx=Attach(missed);missed.Tick(1.21);
        Check(missFx.Particles.Count==0 && missFx.Indicators.Single().Judgement==Judgement.Failed,"expired note shows red indicator without hit particles");
        var mine=new RhythmSession(new[]{N(6,0)});var mineFx=Attach(mine);mine.Tick(1.1);
        Check(mineFx.Particles.Count==0 && mineFx.Indicators.Count==0,"successful mine avoidance does not create a fake hit burst");
        mine=new RhythmSession(new[]{N(6,0)});mineFx=Attach(mine);mine.Press(0,1);
        Check(mineFx.Particles.Count==0 && mineFx.Indicators.Single().Judgement==Judgement.Failed && mine.HitSoundEvents==0,"mine contact shows silent red indicator");
        var hold=new RhythmSession(new[]{new NoteData{kind=2,lane=1,time=1,end=3,ticks=3,tickInterval=.5}});
        var holdEvents=new List<JudgementFeedback>();hold.Judged+=holdEvents.Add;var holdFx=Attach(hold);
        hold.Press(1,1);hold.Tick(1.5);
        Check(holdEvents.Count==2 && holdEvents[1].Style==(FeedbackStyle.Diamonds|FeedbackStyle.Sustain),"sustain tick carries the half-gauge marker and emits diamond dust without a new head outline");
        hold.Release(1,1.6);
        Check(holdEvents.Last().Judgement==Judgement.Good && holdEvents.Last().Style==(FeedbackStyle.Indicator|FeedbackStyle.Sound),"early release shows cyan indicator without a full hit burst");
        hold.Press(1,2.1);
        Check(holdEvents.Last().Time==2.1,"recovered sustain feedback is born at dispatch time");
        hold.Tick(3.1);
        Check(holdEvents.Count==hold.TotalUnits && holdEvents.Count(e=>e.Judgement==Judgement.Good)==1,"early-resolved tail and remaining sustain units emit once");
        var heldTail=new RhythmSession(new[]{new NoteData{kind=2,lane=1,time=1,end=3,ticks=3,tickInterval=.5}});
        var tailEvents=new List<JudgementFeedback>();heldTail.Judged+=tailEvents.Add;
        heldTail.Press(1,1);heldTail.Tick(3.1);
        Check(tailEvents.Count==heldTail.TotalUnits && tailEvents.Last().Style==FeedbackStyle.Hit,"held tail emits complete hit feedback once");

        var auto=new RhythmSession(new[]{N(0,0)});var autoFx=Attach(auto);auto.Tick(1.12,true);
        Check(autoFx.Particles.All(p=>p.Born==1.12) && autoFx.Indicators.Single().Born==1.12,"autoplay feedback appears in the current frame, including delayed frames");
        foreach(int fps in new[]{30,60,240})
        {
            var fx=new OriginalHitEffects(88);fx.Emit(new JudgementFeedback(8,1,Judgement.Good,1,0,FeedbackStyle.Hit));
            var p=fx.Particles.First(v=>!v.Diamond);
            Check(Math.Abs(p.Alpha(1.1)-.52)<1e-9 && Math.Abs(p.Scale(1.1)-1.04)<1e-9,"square alpha and shrink rates");
            var d=fx.Particles.First(v=>v.Diamond);
            Check(Math.Abs(d.Alpha(1.1)-.48)<1e-9 && d.Scale(1.1)==1,"diamond fade and scale");
            Check(Math.Abs(d.PositionX(1.1)-(d.X+d.Vx*24))<1e-9,"delta_s * 240 motion");
            var indicator=fx.Indicators.Single();
            Check(indicator.HalfWidth(1)==0 && indicator.HalfWidth(1.34)==27 && indicator.HalfHeight(1.34)==7,"wide indicator expansion");
            Check(indicator.Alpha(1.1)==1 && indicator.Alpha(1.4)>0 && indicator.Alpha(1.4)<.1,"delayed exponential indicator fade");
            fx.Prune(1.1);double frozen=d.PositionX(1.1);
            for(int i=0;i<60;i++) fx.Prune(1.1);
            Check(d.PositionX(1.1)==frozen && fx.Indicators.Count==1,"paused chart time freezes particle and indicator lifetime");
            for(double t=1.1;t<1.6;t+=1.0/fps)fx.Prune(t);
            Check(fx.Particles.Count==0 && fx.Indicators.Count==0,"feedback expires at each tested frame rate");
        }
        var disabled=new OriginalHitEffects{ParticlesEnabled=false};
        disabled.Emit(new JudgementFeedback(8,1,Judgement.Great,1,0,FeedbackStyle.Hit));
        Check(disabled.Particles.Count==0 && disabled.Indicators.Count==1,"particle option retains judgement outline");
        var bounded=new OriginalHitEffects();
        for(int i=0;i<400;i++)bounded.Emit(new JudgementFeedback(8,1,Judgement.Good,1,0,FeedbackStyle.Hit));
        Check(bounded.Particles.Count==OriginalHitEffects.MaxParticles && bounded.Indicators.Count==OriginalHitEffects.MaxIndicators,"feedback buffers have bounded capacity");
        bounded.Clear();Check(bounded.Particles.Count==0 && bounded.Indicators.Count==0,"retry clears all previous feedback");
        Console.WriteLine("PASS: "+assertions+" feedback and default-binding assertions.");
    }
}
