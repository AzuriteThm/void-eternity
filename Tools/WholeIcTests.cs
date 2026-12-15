using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using InfinityCreatingPlayer;
using InfinityCreatingPlayer.Play;
using InfinityCreatingPlayer.Play.Cmpf;
using InfinityCreatingPlayer.App;
using VisionStarchasers;

public static class WholeIcTests
{
    static int checks;
    static void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
    public static void Main(string[] args)
    {
        string root=args[0];var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        var catalog=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(root,"catalog.json")));
        long allUnits=0;int charts=0;
        foreach(var song in catalog.songs)foreach(var info in song.charts)
        {
            string path=Path.Combine(root,info.icPlayerChart),nativePath=Path.Combine(Path.GetDirectoryName(path),"native.json");
            var native=json.Deserialize<NativeChart>(File.ReadAllText(nativePath));
            var chart=VscParser.ParseFile(path);var session=new PlaySession{Autoplay=true};session.Build(chart,info.initialBpm);session.ApplyNativeChart(native);
            Check(session.NoteCount==info.scoringNotes,song.key+" count");
            double end=chart.Events.Max(e=>Math.Max(e.Ms,e.End))+1000;
            // Exercise IC's real judge to completion, including reverse holds,
            // mines and more than one note in a lane at the same timestamp.
            int loops=0;while(!session.IsComplete()&&loops++<=session.NoteCount+1)session.Update(end,new bool[4],new bool[4]);
            Check(session.IsComplete(),song.key+" completion");
            Check(session.Acrit==session.NoteCount&&session.Crit+session.Great+session.Good+session.Miss==0,song.key+" perfect judgements");
            Check((int)Math.Round(session.Score)==1010000&&session.MaxCombo==session.NoteCount,song.key+" theoretical score");
            var raw=json.Deserialize<ChartData>(File.ReadAllText(Path.Combine(root,info.file)));
            var snapshot=new RhythmSession(raw.notes);
            snapshot.ImportPlaybackSnapshot(session.Acrit,0,0,0,0,session.Combo,session.MaxCombo,end/1000);
            Check(snapshot.Score==(int)Math.Round(session.Score)&&snapshot.ExScore==(int)session.GameScore,song.key+" result bridge");
            native.Mirror=true;var mirrored=new PlaySession();mirrored.Build(chart,info.initialBpm);mirrored.ApplyNativeChart(native);
            Check(mirrored.NoteCount==session.NoteCount&&mirrored.Lanes[0].Count==session.Lanes[3].Count&&mirrored.Lanes[4].Count==session.Lanes[6].Count,song.key+" mirror");
            charts++;allUnits+=session.NoteCount;
        }
        var stages=json.Deserialize<NativeStages>(File.ReadAllText(Path.Combine(root,"ic-stage-profiles.json")));
        int callbackCharts=0;
        foreach(var song in catalog.songs)foreach(var info in song.charts)
        {
            string path=Path.Combine(root,info.icPlayerChart),vsm=Path.ChangeExtension(path,".vsm");
            if(!File.Exists(vsm))continue;
            var timeline=VsmTimeline.Load(vsm,VscParser.ParseFile(Path.Combine(Path.GetDirectoryName(path),"stage-tempo.vsc")),info.initialBpm,5);
            foreach(var entry in timeline.PerFrameEvents)
            {
                bool handled=GimmickMpfSampler.HasBuiltIn(timeline.ObjectName,entry.Name)||NativeMpf.Handles(timeline.ObjectName,entry.Name);
                if(!handled)
                {
                    var native=json.Deserialize<NativeChart>(File.ReadAllText(Path.Combine(Path.GetDirectoryName(path),"native.json")));
                    string source=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path),native.source));
                    handled=CmpfScriptLibrary.Load(source,info.sourceDifficulty).TryGet(entry.Name,out var script)&&script.Script!=null;
                }
                Check(handled,song.key+" callback resolves to an actual native handler or script: "+entry.Name);
            }
            if(!timeline.PerFrameEvents.Any(e=>NativeMpf.Handles(timeline.ObjectName,e.Name)))continue;
            callbackCharts++;
            var mods=new ModValueStore();
            foreach(var value in stages.initialMods)mods.Seed(value.name,value.value);
            var stage=Array.Find(stages.objects,s=>s.name==timeline.ObjectName);
            foreach(var value in stage.initialMods)mods.Seed(value.name,value.value);
            var host=new CmpfScriptHost(mods);
            var runner=new CmpfRunner(CmpfScriptLibrary.Empty(),host){ExternalBuiltIn=NativeMpf.Handles};
            foreach(double beat in new[]{1d,81d,94d,300d})
            {
                double ms=timeline.TimeAtBeat(beat);mods.Refresh(timeline,-double.MaxValue,ms);host.Update(ms);runner.Update(timeline,ms);NativeMpf.Sample(timeline,ms,mods);
                Check(host.Messages.Count==0&&runner.Errors.Count==0,song.key+" native mpf is recognized without a missing-script dialog at "+beat);
                if(song.key=="marenol"&&beat==81)Check(mods.TryRead("twx1",out double twist)&&Math.Abs(twist-(.5+.2*Math.Sin(beat*.25)))<1e-8,"MARENOL spinDizzy actually drives the twist mod");
            }
        }
        Check(callbackCharts>0,"Actual exported native callback charts are covered");
        foreach(string obj in new[]{"obj_marenol_gimmick","obj_custom_gimmick"})
        {
            string callback=obj=="obj_custom_gimmick"?"spinDizzy":"missing_callback_probe";
            var timeline=VsmTimeline.Parse("!obj:"+obj+"\nmpf\n0,10,"+callback,VscParser.Parse(""),120);
            var host=new CmpfScriptHost(new ModValueStore());var runner=new CmpfRunner(CmpfScriptLibrary.Empty(),host){ExternalBuiltIn=NativeMpf.Handles};
            runner.Update(timeline,500);
            Check(host.Messages.Count==1&&host.Messages[0].Text.Contains("NameError"),"A genuinely unavailable callback still reports NameError: "+obj+"/"+callback);
        }
        var manual=VscParser.Parse("1000,0,0\n2000,2,1,3000\n4000,8,2\n");
        var played=new PlaySession();played.Build(manual,120);
        played.Update(1020,new[]{true,false,false,false},new[]{true,false,false,false});
        Check(played.Acrit==1&&played.JudgementsThisUpdate.Count==1,"manual physical key");
        Check(Math.Abs(played.JudgementsThisUpdate[0].ErrorMs-20)<1e-8,"timing error crosses result boundary");
        played.Update(2000,new[]{false,true,false,false},new[]{false,true,false,false});
        played.Update(2600,new[]{false,true,false,false},new bool[4]);
        played.Update(3000,new[]{false,true,false,false},new bool[4]);
        Check(played.Acrit==4,"hold head, piece, tail use one judge");
        // AP hits remain ideal even when frame processing runs 50-90ms late.
        // Exercise chips, timing bumpers, wide bumpers, every hold component and mines.
        var autoTiming=new PlaySession{Autoplay=true};
        autoTiming.Build(VscParser.Parse("1000,0,0\n1200,8,0\n1400,1,2\n1600,2,1,2800\n3200,6,2\n3400,7,1\n"),120);
        var autoKinds=new HashSet<HitKind>();int autoEvents=0;
        foreach(double now in new[]{1050d,1280,1475,1670,2175,2690,2880,3270,3480})
        {
            autoTiming.Update(now,new bool[4],new bool[4]);
            foreach(var hit in autoTiming.JudgementsThisUpdate)
            {
                Check(hit.Judge==Judge.Acrit&&hit.ErrorMs==0&&!hit.Early,"AP reports an ideal hit rather than frame delay: "+hit.Kind);
                autoKinds.Add(hit.Kind);autoEvents++;
            }
        }
        Check(autoEvents==autoTiming.NoteCount&&autoTiming.IsComplete(),"AP timing fixture completes without changing scoring units");
        Check(autoKinds.Count==6,"AP timing covers all six hit components");
        foreach(double error in new[]{-50d,50})
        {
            var manualTiming=new PlaySession();manualTiming.Build(VscParser.Parse("1000,0,0\n"),120);
            manualTiming.Update(1000+error,new[]{true,false,false,false},new[]{true,false,false,false});
            var hit=manualTiming.JudgementsThisUpdate.Single();
            Check(hit.Judge==Judge.Crit&&hit.ErrorMs==error&&hit.Early==(error<0),"Manual CRIT keeps signed timing error "+error);
        }
        var wideTiming=new PlaySession();wideTiming.Build(VscParser.Parse("1000,1,0\n"),120);
        wideTiming.Update(1150,new[]{true,true,false,false},new[]{true,true,false,false});
        Check(wideTiming.JudgementsThisUpdate.Single().Judge==Judge.Acrit&&wideTiming.JudgementsThisUpdate.Single().ErrorMs==150,"Manual wide bumper keeps original always-A-CRIT rule and actual error");
        var clock=new AudioClock(()=>10);clock.AudioDriven=false;clock.Start(-3000);clock.SetSpeed(1.25);clock.Advance(1000);
        Check(clock.NowMs==-1750,"pre-roll speed");clock.Pause();clock.Advance(1000);Check(clock.NowMs==-1750,"paused clock frozen");clock.Resume();clock.Advance(1000);Check(clock.NowMs==-500,"resumed clock");
        var mixed=new RhythmSession(new[]{new NoteData{kind=0,lane=0,time=1},new NoteData{kind=0,lane=1,time=2},new NoteData{kind=0,lane=2,time=3}});
        mixed.ImportPlaybackSnapshot(1,1,0,0,1,0,2,4);
        Check(mixed.Score==(int)Math.Round((1.01+1)*1000000/3)&&mixed.Counts[4]==1,"manual result score and failed count");
        foreach(string song in new[]{"stopmotion","unraveling","astellion","supernova"})
        {
            Check(!NativeEntryPolicy.LoadVsm(song,NativePlayEntry.Normal),song+" normal entry excludes story-only VSM");
            Check(NativeEntryPolicy.LoadVsm(song,NativePlayEntry.NodeFlowchart),song+" node flowchart permits authored VSM");
            Check(NativeEntryPolicy.LoadVsm(song,NativePlayEntry.Betweenspace),song+" betweenspace permits authored VSM");
        }
        Check(NativeEntryPolicy.LoadVsm("unraveling",NativePlayEntry.Normal,true),"Unraveling preserves explicit original bossfx override");
        Check(NativeEntryPolicy.LoadVsm("n7",NativePlayEntry.Normal)&&!NativeEntryPolicy.StoryDialogue(NativePlayEntry.Normal),"Normal Supernova keeps visuals without story dialogue");
        Check(NativeEntryPolicy.StoryDialogue(NativePlayEntry.NodeFlowchart)&&NativeEntryPolicy.StoryDialogue(NativePlayEntry.Betweenspace),"Timed story dialogue has explicit entry context");
        Console.WriteLine("PASS: "+checks+" complete-player checks; "+charts+" native charts, "+allUnits+" scoring units. IC alone judged every chart; exact cached hold counts, mirrors and result projection verified.");
    }
}
