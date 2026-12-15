using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreatingPlayer
{
    [Serializable] public sealed class NativeNote
    {public int kind,lane,ticks; public double time,end,tickInterval;}
    [Serializable] public sealed class NativeMod {public string name;public double value;}
    [Serializable] public sealed class NativeStage
    {public string name;public bool comboInGui=true,judgementInGui=true,earlyLateInGui=true,fadeInTrack,uiAlphaFromCover1;public NativeMod[] initialMods=Array.Empty<NativeMod>();}
    [Serializable] public sealed class NativeStages
    {public NativeStage[] objects;public NativeMod[] initialMods;}
    [Serializable] public sealed class NativeChart
    {
        public string source,jacket,song;
        public int chart,scoringNotes;
        public NativeNote[] notes;
        [NonSerialized] public string Directory,SourcePath,JacketPath;
        [NonSerialized] public NativeStages Stages;
        [NonSerialized] public NativeStage Stage;
        [NonSerialized] public bool Mirror;
        [NonSerialized] public string PlayerName="Player";
        [NonSerialized] public double TimingScale=1;
        [NonSerialized] public NativePlayEntry Entry=NativePlayEntry.Normal;
        [NonSerialized] public bool VsmEnabled=true;
        public void ConfigureEntry(NativePlayEntry entry,bool bossEffects=false)
        {
            Entry=entry;VsmEnabled=NativeEntryPolicy.LoadVsm(song,entry,bossEffects);
            if(!VsmEnabled)Stage=new NativeStage{name="obj_base_gimmick"};
        }
        [NonSerialized] public Action<Play.ModValueStore> SeedMods;
        [NonSerialized] public Action<App.AppController,double> BeforeJudge;
        public static NativeChart Load(string path,string stageProfiles,bool mirror)
        {
            var native=JsonUtility.FromJson<NativeChart>(File.ReadAllText(Path.Combine(Path.GetDirectoryName(path),"native.json")));
            native.Directory=Path.GetDirectoryName(path);native.Mirror=mirror;
            native.SourcePath=Path.GetFullPath(Path.Combine(native.Directory,native.source));
            native.JacketPath=Path.GetFullPath(Path.Combine(native.Directory,native.jacket));
            native.Stages=JsonUtility.FromJson<NativeStages>(File.ReadAllText(stageProfiles));
            string obj=VsmTimeline.Load(Path.ChangeExtension(path,".vsm"),VscParser.ParseFile(path),120,5).ObjectName;
            native.Stage=Array.Find(native.Stages.objects,s=>s.name==obj)??new NativeStage{name=obj};
            return native;
        }
    }
}

namespace InfinityCreatingPlayer.App
{
    public sealed partial class AppController
    {
        public NativeChart Native {get;set;}
        public bool ExternalResultFlow {get;set;}
        double externalSpeed=1;
        public void BindHostedSong(SongEntry song,string root)
        {songs.Clear();songs.Add(song);chartRoots.Clear();chartRoots.Add(root);songIndex=diffIndex=0;}
        bool nativeFirstFrame;
        void PrepareNativeSession(Play.PlaySession session,VscChart chart)
        {if(Native!=null)session.ApplyNativeChart(Native);}
        VscChart NativeTempo(VscChart fallback)
        {return Native==null?fallback:VscParser.ParseFile(Path.Combine(Native.Directory,"stage-tempo.vsc"));}
        VsmTimeline NativeTimeline(string path,VscChart chart,double bpm,double speed)
        {return Native?.VsmEnabled==false?VsmTimeline.Parse("!obj:obj_base_gimmick\n!proxies:0",NativeTempo(chart),bpm,speed):VsmTimeline.Load(path,NativeTempo(chart),bpm,speed);}
        void SeedNativeDefaults()
        {
            nativeFirstFrame=true;
            CmpfScripts.ExternalBuiltIn=Native!=null?NativeMpf.Handles:(Func<string,string,bool>)null;
            if(Native==null)return;
            if(Vsm?.ObjectName!="obj_custom_gimmick")foreach(var value in Native.Stages.initialMods)Mods.Seed(value.name,value.value);
            foreach(var value in Native.Stage.initialMods)Mods.Seed(value.name,value.value);
            Native.SeedMods?.Invoke(Mods);
        }
        void NativeBeforeJudge(double timeMs)
        {
            if(Native==null)return;
            NativeMpf.Sample(Vsm,timeMs,Mods);
            if(Native.Stage.uiAlphaFromCover1)Mods.Write("uialpha",1-Play.ModRead.At(Mods,Vsm,"cover1",timeMs,0));
            Native.BeforeJudge?.Invoke(this,timeMs);
        }
        // The development completion uses this same session. It never invokes
        // the old VE judge and its caller explicitly suppresses record writes.
        public void CompleteTheoryForDevelopment()
        {
            if(Session==null)return;
            bool auto=Session.Autoplay;Session.Autoplay=true;
            double end=Math.Max(ChartEndMs,DurationMs)+1000;
            for(int step=0;step<=Session.NoteCount+1&&!Session.IsComplete();step++)Session.Update(end,new bool[4],new bool[4]);
            if(!Session.IsComplete()||JudgedCount!=Session.NoteCount)throw new InvalidOperationException("IC development completion did not resolve the chart");
            Session.Autoplay=auto;clock.Seek(end);clock.Pause();
        }
        public void SetExternalSpeed(double speed)
        {
            if(!IcCompatibility.Finite(speed)||speed<=0||Math.Abs(externalSpeed-speed)<1e-9)return;
            double effective=MusicSpeed*speed/externalSpeed;externalSpeed=speed;ApplyMusicSpeed(effective,-1);
        }
    }
}

namespace InfinityCreatingPlayer.Play
{
    public sealed partial class PlaySession
    {
        double judgementNow;
        double nativeTimingScale=1;
        public void ApplyNativeChart(NativeChart source)
        {
            nativeTimingScale=source.TimingScale;
            // VSC's text format cannot express the binary chart's exact cached
            // hold cadence. Supply those fields before ANY judgement is run.
            // Native VSB timestamps are f32 milliseconds. Decimal JSON and VSC
            // readers can differ by one double ULP after seconds conversion.
            var lookup=new Dictionary<(int,float,float),Queue<NativeNote>>();
            foreach(var n in source.notes)
            {
                if(n.kind!=2)continue;
                var key=(n.lane,(float)(n.time*1000),(float)(n.end*1000));
                if(!lookup.TryGetValue(key,out var q))lookup[key]=q=new Queue<NativeNote>();q.Enqueue(n);
            }
            for(int lane=0;lane<7;lane++)foreach(var n in Lanes[lane])
            {
                if(n.Kind!=NoteKind.Hold)continue;
                if(!lookup.TryGetValue((lane,(float)n.Ms,(float)n.End),out var q)||q.Count==0)throw new InvalidDataException("Native hold handoff mismatch: "+source.song+" "+lane+" "+n.Ms+".."+n.End);
                var original=q.Dequeue();n.MsPerBeat=original.tickInterval*1000;n.Parts=original.ticks;
            }
            NoteCount=0;foreach(var lane in Lanes)foreach(var n in lane)NoteCount+=n.Kind==NoteKind.Hold?2+n.Parts:1;
            if(NoteCount!=source.scoringNotes)throw new InvalidDataException("IC/native scoring count mismatch: "+NoteCount+" / "+source.scoringNotes);
            if(source.Mirror)
            {
                (Lanes[0],Lanes[3])=(Lanes[3],Lanes[0]);(Lanes[1],Lanes[2])=(Lanes[2],Lanes[1]);(Lanes[4],Lanes[6])=(Lanes[6],Lanes[4]);
            }
        }
    }
}
