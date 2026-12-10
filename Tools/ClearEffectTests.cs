using System;
using System.IO;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class ClearEffectTests
{
    static int count;
    static void Check(bool ok,string label){count++;if(!ok)throw new Exception(label);}
    static void Near(double actual,double expected,string label)=>Check(Math.Abs(actual-expected)<1e-7,label);
    static NoteData Chip(float at,int lane=0)=>new NoteData{kind=NoteKinds.Chip,lane=lane,time=at,end=at};
    static RhythmSession FinishChip(double error)
    {var s=new RhythmSession(new[]{Chip(1)});s.Press(0,1+error);return s;}
    static OriginalClearEffect Observe(RhythmSession s,double now)
    {var effect=new OriginalClearEffect(42);effect.Observe(s,now);return effect;}
    static void Main(string[] args)
    {
        foreach(double error in new[]{0.0,.05,.09,.13})
        {
            var session=FinishChip(error);var effect=Observe(session,1+error);
            Check(effect.Kind==(error<=.07?ClearEffectKind.AllCritical:ClearEffectKind.FullCombo),"AC/Critical produce AC; Great/Good produce FC");
            Check(!effect.Observe(session,20),"Repeated completed frames do not retrigger the banner");
            Near(effect.Born,1+error,"Completion time remains latched");
        }
        var missed=new RhythmSession(new[]{Chip(1)});missed.Tick(2,false);var failed=Observe(missed,2);
        Check(failed.Checked && failed.Kind==ClearEffectKind.None,"A Miss suppresses both celebrations");
        Check(!failed.Observe(missed,10),"Failed completion is still consumed exactly once");
        var pending=new RhythmSession(new[]{Chip(1),Chip(2,1)});pending.Press(0,1);
        var effectPending=Observe(pending,1);Check(!effectPending.Checked,"Mid-chart FC/AC does not celebrate");
        pending.Press(1,2);Check(effectPending.Observe(pending,2),"Last scoring unit triggers immediately without waiting for audio end");
        Check(!Observe(new RhythmSession(new NoteData[0]),0).Checked,"Empty content does not celebrate");

        var hold=new RhythmSession(new[]{new NoteData{kind=NoteKinds.Hold,lane=0,time=1,end=2}});
        hold.Press(0,1);hold.Release(0,1.9);var holdFx=Observe(hold,1.9);
        Check(hold.Finished && hold.Notes[0].State==NoteState.Holding && holdFx.Kind==ClearEffectKind.AllCritical,
            "Early valid tail scoring triggers once while the ribbon retains its correct lifetime");
        hold.Tick(2,false);Check(!holdFx.Observe(hold,2),"Ribbon disappearance does not trigger a second celebration");
        var sustain=new RhythmSession(new[]{new NoteData{kind=NoteKinds.Hold,lane=0,time=1,end=2,ticks=3,tickInterval=.25}});
        sustain.Press(0,1);sustain.Release(0,1.2);var sustainFx=Observe(sustain,1.2);
        Check(!sustainFx.Checked,"An unresolved sustain tick prevents premature celebration");
        sustain.Tick(2,false);sustainFx.Observe(sustain,2);
        Check(sustain.Finished && sustainFx.Kind==ClearEffectKind.None,"Late missed sustain units suppress celebration");
        var mine=new RhythmSession(new[]{new NoteData{kind=NoteKinds.Mine,lane=0,time=1,end=1}});
        var mineFx=Observe(mine,1);Check(!mineFx.Checked,"Mine avoidance still waits for its window to close");
        mine.Tick(1.04,true);Check(mineFx.Observe(mine,1.04) && mineFx.Kind==ClearEffectKind.AllCritical,"Autoplay can show the original celebration");

        var ac=Observe(FinishChip(0),1);
        Near(ac.BadgeAlpha(1),0,"Badge fades from transparent");Near(ac.BadgeAlpha(1.25),1,"Badge reaches full alpha at a quarter second");
        Near(ac.BadgeScaleX(1),2,"Badge starts twice as wide");Near(ac.BadgeScaleY(1),0,"Badge starts flat");
        Near(ac.BadgeScaleX(1.5),1,"Badge reaches native width");Near(ac.BadgeScaleY(1.5),1,"Badge reaches native height");
        Check(ac.StripeCount==16,"AC uses sixteen rectangle layers");
        var fc=Observe(FinishChip(.09),1);Check(fc.StripeCount==8,"FC uses eight rectangle layers");
        Near(ac.StripeHeight(0,2),60,"Outer band reaches source height");Near(fc.StripeHeight(7,3),35.5,"FC inner band reaches its source height");
        Near(ac.StripeHeight(15,4),-52.5,"Source negative heights remain outside the camera instead of becoming inner stripes");
        Near(fc.StripeHeight(7,1.8),0,"Later stripe waits for its stagger");
        Near(fc.StripeHue(0),128,"FC blue/purple range begins at source hue");Near(fc.StripeHue(7),201.5,"FC hue uses i/count, not i/(count-1)");
        Near(ac.StripeHue(15),225,"AC rainbow does not duplicate the red endpoint");
        Near(ac.FlashAlpha(1.49),0,"No flash before the half-second burst");Near(ac.FlashAlpha(1.5),.5,"Flash starts at source opacity");
        Near(ac.FlashAlpha(1.5+OriginalClearEffect.FlashDuration),0,"750-frame reference flash ends");
        Check(ac.FlashAlpha(2)<.5 && ac.FlashAlpha(2)>0,"Flash fades after the burst");
        ac.Advance(1.49,1);Check(!ac.BurstEmitted && ac.Particles.Count==0,"Particles stay hidden before burst time");
        ac.Advance(1.5,1);Check(ac.BurstEmitted && ac.Particles.Count==101,"Default source density emits 101 diamonds once");
        foreach(var p in ac.Particles)
        {
            Near(p.X(1.5),160,"Burst x origin");Near(p.Y(1.5),90,"Burst y origin");
            Check(p.Vx>=-1.5 && p.Vx<=1.5 && p.Vy>=-1.5 && p.Vy<=1.5,"Particle velocity follows source range");
            Check(p.Frame>=0 && p.Frame<4 && p.Hue>=0 && p.Hue<=255.6,"Original particle frames and AC hue range");
            Near(p.Alpha(2.5),.5,"Particle fades by half per second");
            Near(p.X(2.5)-160,p.Vx*60,"Velocity uses delta seconds times 60");
        }
        ac.Advance(2,1);Check(ac.Particles.Count==101,"No repeated burst during the outro");
        ac.Advance(3.5,1);Check(ac.Particles.Count==0,"All diamonds expire after two seconds");
        foreach(int density in new[]{0,1,2,3})
        {
            var f=Observe(FinishChip(.09),1);f.Advance(1.5,density);
            Check(f.Particles.Count==(density==0?0:100/density+1),"Background particle preference controls clear burst density");
            Check(f.Kind==ClearEffectKind.FullCombo && f.BadgeAlpha(2)==1 && f.FlashAlpha(2)>0,"Particle off does not hide badge, stripes or flash");
            foreach(var p in f.Particles)Check(p.Hue>=122.5 && p.Hue<=196.7,"FC particle hue is narrower than AC rainbow");
        }
        var hitch=Observe(FinishChip(0),1);hitch.Advance(10,1);
        Check(hitch.BurstEmitted && hitch.Particles.Count==0,"A hitch does not replay an expired particle burst");
        ac.Reset();Check(!ac.Checked && !ac.BurstEmitted && ac.Kind==ClearEffectKind.None && ac.Particles.Count==0,"Retry removes all old clear state");
        Check(ac.Observe(FinishChip(.09),5) && ac.Kind==ClearEffectKind.FullCombo,"Fresh run may celebrate again");

        int charts=0;var json=new JavaScriptSerializer();
        foreach(string path in Directory.GetFiles(args[0],"*.json",SearchOption.AllDirectories))
        {
            var data=json.Deserialize<ChartData>(File.ReadAllText(path));if(data.notes==null)continue;
            foreach(int fps in new[]{30,60,240})
            {
                var session=new RhythmSession(data.notes);var fx=new OriginalClearEffect(42);int triggers=0;
                for(int frame=0;frame<=Math.Ceiling((session.EndTime+3)*fps);frame++)
                {
                    double now=(double)frame/fps;session.Tick(now,true);
                    if(fx.Observe(session,now))triggers++;
                    fx.Advance(now,1);
                }
                Check(triggers==1 && fx.Kind==ClearEffectKind.AllCritical,"Every real autoplay chart celebrates exactly once at all three frame rates");
                Check(fx.BurstEmitted && fx.Particles.Count==0,"Real-chart burst does not remain or repeat after its lifetime");
                Check(fx.Born<=session.EndTime+1.0/fps+.036,"Clear trigger follows the last judgement, not the later results screen");
            }
            charts++;
        }
        Check(charts==724,"All current charts exercised");
        Console.WriteLine("PASS: "+count+" FC/AC completion, native animation, particle lifecycle and real-chart assertions across "+charts+" charts at 30/60/240 Hz.");
    }
}
