using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class CoreTests
{
    static int assertions;
    static void Check(bool ok,string message)
    {assertions++;if(!ok)throw new Exception("FAILED: "+message);}
    static NoteData N(int kind,int lane,float time,float end=0)
        => new NoteData{kind=kind,lane=lane,time=time,end=end};
    static NoteData H(float start,float end,int ticks,double interval)
        => new NoteData{kind=2,lane=0,time=start,end=end,ticks=ticks,tickInterval=interval};
    static void Main(string[] args)
    {
        Check(RhythmSession.Judge(.035)==Judgement.ACritical,"original AC boundary 35ms");
        Check(RhythmSession.Judge(.035001)==Judgement.Critical,"beyond AC boundary");
        Check(RhythmSession.Judge(-.070)==Judgement.Critical,"original early CRIT boundary 70ms");
        Check(RhythmSession.Judge(.110)==Judgement.Great,"original GREAT boundary 110ms");
        Check(RhythmSession.Judge(.150)==Judgement.Good,"GOOD boundary");
        Check(RhythmSession.Judge(.200)==Judgement.Good,"original late outer window");
        Check(RhythmSession.Judge(-.151)==Judgement.Failed,"original early outer interval is FAILED");
        Check(RhythmSession.Judge(.201)==Judgement.Failed,"outside outer window");
        var weights=new RhythmSession(new[]{N(0,0,1),N(0,1,2),N(0,2,3)});
        weights.Press(0,1);weights.Press(1,2.14);weights.Press(2,3.1);
        Check(weights.Score==753333,"original score weights 101/50/75");
        Check(weights.Combo==2 && weights.MaxCombo==2 && weights.FullCombo,"GOOD freezes combo and keeps FC");
        var critical=new RhythmSession(new[]{N(0,0,1)});critical.Press(0,1.06);
        Check(critical.Score==1000000 && critical.ExScore==2,"CRITICAL-only score and EX score");

        for(int lane=0;lane<3;lane++)
            for(int key=0;key<4;key++)
                foreach(int kind in new[]{1,8})
            {
                var s=new RhythmSession(new[]{N(kind,lane,1)});
                Check(s.Press(key,1)==(key==lane || key==lane+1),"bumper coverage");
            }
        foreach(double error in new[]{-.2,-.15,-.11,-.07,-.035,0,.035,.07,.11,.15,.2})
        {
            var ordinary=new RhythmSession(new[]{N(1,0,1)});
            var timing=new RhythmSession(new[]{N(8,0,1)});
            ordinary.Press(1,1+error);timing.Press(1,1+error);
            Check(ordinary.AllCritical,"ordinary bumper is AC throughout its 200 ms window");
            Check(timing.LastJudgement==RhythmSession.Judge(error),"timing bumper uses chip timing grades");
        }
        var timingMiss=new RhythmSession(new[]{N(8,2,1)});
        Check(!timingMiss.Press(3,.7999),"timing bumper cannot be consumed outside window");
        timingMiss.Tick(1.201);
        Check(timingMiss.Finished && timingMiss.Counts[4]==1,"timing bumper expiry");
        foreach(int kind in new[]{6,7})
            for(int lane=0;lane<(kind==7?3:4);lane++)
                for(int key=0;key<4;key++)
                {
                    var mine=new RhythmSession(new[]{N(kind,lane,1)});
                    Check(!mine.Press(key,1),"mine is not a positive input target");
                    mine.Tick(1.1);
                    bool covered=kind==7?key>=lane && key<=lane+1:key==lane;
                    Check(mine.Finished && mine.MinesHit==(covered?1:0) && mine.MinesAvoided==(covered?0:1),"mine coverage");
                    Check(mine.Score==(covered?0:1010000) && mine.ExScore==(covered?0:3),"mine contributes one scoring unit");
                    Check(mine.HitSoundEvents==0,"original mine hit and avoidance are silent");
                    mine.Tick(2);Check(mine.Resolved==1,"mine never resolves twice");
                }
        foreach(double offset in new[]{-.035,-.034,0,.034,.035})
        {
            var mine=new RhythmSession(new[]{N(6,0,1)});
            mine.Press(0,1+offset);mine.Tick(2);
            Check(mine.MinesHit==1 && mine.Counts[4]==1,"mine includes both 35 ms boundaries");
        }
        var earlyRelease=new RhythmSession(new[]{N(6,0,1)});
        earlyRelease.Press(0,.5);earlyRelease.Release(0,.9649);earlyRelease.Tick(2);
        Check(earlyRelease.MinesAvoided==1 && earlyRelease.AllCritical,"release before mine window is safe");
        var boundaryRelease=new RhythmSession(new[]{N(6,0,1)});
        boundaryRelease.Press(0,.5);boundaryRelease.Release(0,.965);boundaryRelease.Tick(2);
        Check(boundaryRelease.MinesAvoided==1,"release at opening boundary has no held interval in mine window");
        var latePress=new RhythmSession(new[]{N(6,0,1)});
        latePress.Press(0,1.0351);latePress.Tick(2);
        Check(latePress.MinesAvoided==1,"press after mine window is safe");
        var heldAcross=new RhythmSession(new[]{N(6,0,1)});
        heldAcross.Press(0,.5);heldAcross.Release(0,2);
        Check(heldAcross.MinesHit==1,"held interval hits mine even when a frame skips the entire window");
        var repressMine=new RhythmSession(new[]{N(6,0,1)});
        repressMine.Press(0,.5);repressMine.Release(0,.9);repressMine.Press(0,1.01);
        Check(repressMine.MinesHit==1,"repress inside window hits mine");
        var simultaneousMines=new RhythmSession(new[]{N(6,0,1),N(6,3,1)});
        simultaneousMines.InputFrame(9,0,1.035);
        Check(simultaneousMines.MinesHit==2,"all lane inputs are applied before end-boundary mine avoidance");
        var coexist=new RhythmSession(new[]{N(6,0,1),N(0,0,1)});
        Check(coexist.Press(0,1) && coexist.Finished && coexist.Counts[0]==1 && coexist.Counts[4]==1,"mine cannot consume a simultaneous chip press");
        var resumedMine=new RhythmSession(new[]{N(6,0,1)});
        resumedMine.SynchronizeHeld(1,1.035);
        Check(resumedMine.MinesHit==1,"held keys acquired during pause affect mines on resume");
        var avoided=new RhythmSession(new[]{N(6,0,1),N(7,2,2)});
        avoided.Tick(3,true);
        Check(avoided.AllCritical && avoided.MaxCombo==2 && avoided.HitSoundEvents==0,"autoplay avoids both mine types silently");
        var collision=new RhythmSession(new[]{N(1,1,1),N(0,1,1)});
        collision.Press(1,1);
        Check(collision.Notes[1].State==NoteState.Complete,"chip priority at same timestamp");
        Check(collision.Notes[0].State==NoteState.Pending,"one press cannot double-consume");
        collision.Press(2,1);
        Check(collision.Finished,"adjacent key can resolve middle bumper");
        var missed=new RhythmSession(new[]{N(2,0,1,2),N(0,1,1),N(1,2,1)});
        missed.Tick(3);
        Check(missed.Resolved==4 && missed.Counts[4]==4,"all expired notes including hold tails are finalized");
        missed.Tick(4);Check(missed.Resolved==4,"expired notes never count twice");
        var hold=new RhythmSession(new[]{N(2,0,1,2)});
        hold.Press(0,1);hold.Release(0,1.4);hold.Tick(4);
        Check(hold.Finished && hold.Counts[3]==1 && hold.FullCombo,"original early release is GOOD and keeps FC");
        hold=new RhythmSession(new[]{N(2,0,1,2)});
        hold.Press(0,1);hold.Release(0,1.95);hold.Tick(3);
        Check(hold.AllCritical && hold.Score==1010000,"hold release tolerance");
        hold=new RhythmSession(new[]{N(2,0,1,2)});hold.Press(0,1.12);hold.Release(0,1.85);hold.Tick(3);
        Check(hold.AllCritical,"hold head and tail use 150ms AC windows");
        var sustain=new RhythmSession(new[]{H(1,3,3,.5)});
        sustain.Press(0,1);sustain.Tick(1.5);sustain.Release(0,1.65);sustain.Tick(4);
        Check(sustain.TotalUnits==5 && sustain.Resolved==5,"hold head plus three ticks plus tail");
        Check(sustain.Counts[0]==2 && sustain.Counts[3]==1 && sustain.Counts[4]==2,"released sustain ticks expire independently");
        sustain=new RhythmSession(new[]{H(1,3,3,.5)});
        sustain.Press(0,1);sustain.Release(0,1.65);sustain.Press(0,2.1);sustain.Tick(4);
        Check(sustain.Counts[4]==0 && sustain.FullCombo && sustain.Score==908000,"repress recovers pending sustain within 200ms");
        var mirror=new RhythmSession(new[]{N(0,0,1),N(1,0,2),N(1,1,3),N(2,3,4,5)},true);
        Check(mirror.Notes.Select(n=>n.Data.lane).SequenceEqual(new[]{3,2,1,0}),"mirror chips bumpers middle and holds");
        var specialMirror=new RhythmSession(new[]{N(6,0,1),N(7,0,2),N(8,0,3),N(8,1,4)},true);
        Check(specialMirror.Notes.Select(n=>n.Data.lane).SequenceEqual(new[]{3,2,2,1}),"mirror mines and timing bumpers");
        specialMirror.Press(3,1);specialMirror.Press(3,2);specialMirror.Press(3,3);specialMirror.Press(1,4);
        Check(specialMirror.MinesHit==2 && specialMirror.Counts[0]==2 && specialMirror.Finished,"mirrored coverage remains playable");
        var reset=new RhythmSession(new[]{N(0,0,1)});
        Check(reset.Resolved==0 && reset.Score==0,"fresh retry has no score state");
        bool invalid=false;try{new RhythmSession(new[]{N(4,0,1)});}catch(ArgumentException){invalid=true;}
        Check(invalid,"unsupported chart objects cannot disappear silently");

        var serializer=new JavaScriptSerializer{MaxJsonLength=10000000};int charts=0;
        foreach(string path in Directory.GetFiles(args[0],"*.json"))
        {
            ChartData chart=serializer.Deserialize<ChartData>(File.ReadAllText(path));charts++;if(charts%100==0)Console.WriteLine("INFO: core regression "+charts+"/724 charts");
            foreach(int fps in (new[]{"acolyte","wavetapper","there","terabyte","fuli","spelldiver","esm","gengaozo","89momentum","goodrage","crosshatch","macro","crimson"}.Any(key=>Path.GetFileName(path).StartsWith(key+"_"))?new[]{30,60,240}:new[]{30}))
            {
                var s=new RhythmSession(chart.notes);
                Check(s.TotalUnits==chart.scoringNotes,"matches original loader scoring units: "+path);
                for(double time=-2;time<s.EndTime+.5;time+=1.0/fps)s.Tick(time,true);
                Check(s.Finished,"all original notes autoplay to completion: "+path);
                Check(s.AllCritical && s.Score==1010000 && s.Counts[4]==0,"autoplay independent of frame rate: "+path);
                Check(s.Resolved==s.TotalUnits && s.MaxCombo==s.TotalUnits,"no missing/double scoring: "+path);
                var manual=new RhythmSession(chart.notes);
                // Completely missing a real chart must still finish without lingering objects.
                manual.Tick(manual.EndTime+1);
                int mines=chart.notes.Count(n=>NoteKinds.IsMine(n.kind));
                Check(manual.Finished && manual.Counts[0]==mines && manual.Counts[4]==s.TotalUnits-mines
                    && manual.MinesAvoided==mines,"no-input run avoids mines and misses positive notes: "+path);
                var mirrored=new RhythmSession(chart.notes,true);mirrored.Tick(mirrored.EndTime+1,true);
                Check(mirrored.AllCritical && mirrored.TotalUnits==s.TotalUnits,"mirror preserves original object count: "+path);
            }
        }
        var scarlet=serializer.Deserialize<ChartData>(File.ReadAllText(Path.Combine(args[0],"crimson_ENCORE.json")));
        Check(scarlet.notes.Count(n=>n.kind==8)==661 && scarlet.notes.Count(n=>n.kind==6)==10,"Scarlet Death retains all special objects");
        Check(scarlet.scoringNotes==3091,"Scarlet Death matches original scoring denominator");
        var there=serializer.Deserialize<ChartData>(File.ReadAllText(Path.Combine(args[0],"there_ENCORE.json")));
        Check(there.notes.Length==1147 && there.scoringNotes==1492,"There ENCORE retains all original note objects and scoring units");
        Check(charts==724,"All 703 main-library and 21 source-defined special charts were tested");
        Console.WriteLine("PASS: "+assertions+" assertions, "+charts+" original charts at 30 Hz; the 46 previous regression charts also at 60/240 Hz.");
    }
}
