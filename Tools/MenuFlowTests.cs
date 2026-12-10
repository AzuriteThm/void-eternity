using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Diagnostics;
using VisionStarchasers;
using InfinityCreating;
using InfinityCreating.Play;

static class MenuFlowTests
{
    static int checks;
    static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
    static void Near(double a,double b,string name)=>Check(Math.Abs(a-b)<.0001,name);
    static int Main(string[] args)
    {
        try{Run(args[0]);return 0;}catch(Exception error){Console.WriteLine("FAILED: "+error);return 1;}
    }
    static void Run(string root)
    {
        var json=new JavaScriptSerializer{MaxJsonLength=100000000};
        var catalog=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(root,"catalog.json")));
        var packs=json.Deserialize<NativePackCatalog>(File.ReadAllText(Path.Combine(root,"packs.json"))).packs;
        var all=Array.Find(packs,p=>p.key=="all");var profile=new LocalProfile();
        var rows=NativeLibrary.Build(catalog,profile,all,0,3,false);
        Check(rows.Count==702,"All 703 main charts except the tutorial are available across the complete range");
        Check(rows.All(r=>catalog.songs[r.song].category!="SHATTER" && catalog.songs[r.song].key!="tutorial"),"Normal wheel excludes tutorial and all hidden Shatter entries");
        var fourth=NativeLibrary.Build(catalog,profile,all,3,3,false);
        Check(fourth.Count>0 && fourth.All(r=>NativeLibrary.Slot(catalog.songs[r.song].charts[r.chart])==3),"Encore-only selection never manufactures a Finale fallback row");
        Check(SongMenuLogic.ChartsForRange(new[]{0,1,2},3,3).Length==0,"Missing fourth difficulty produces no row");
        var boundary=Array.Find(packs,p=>p.key=="boundary-shatter");
        Check(boundary!=null,"Boundary Shatter is a visible named pack");
        var special=NativeLibrary.Build(catalog,profile,boundary,0,0,true);
        Check(special.Count==21 && special.All(r=>catalog.songs[r.song].category=="SHATTER"),"Shatter is an independent 21-entry source-ordered wheel");
        Check(catalog.songs[special[0].song].key=="shatter_1" && catalog.songs[special[2].song].key=="shatter_0","Shatter order follows the native list rather than catalog ID");
        var favourites=Array.Find(packs,p=>p.key=="favourites");
        Check(NativeLibrary.Build(catalog,profile,favourites,0,3,false).Count==0,"Empty favorites is a valid empty list");
        var fav=catalog.songs[rows[12].song];profile.favourites.Add(fav.id);
        Check(NativeLibrary.Build(catalog,profile,favourites,0,3,false).All(r=>catalog.songs[r.song].id==fav.id),"Favorite selection filters by native song ID");
        profile.favourites.Remove(fav.id);Check(NativeLibrary.Build(catalog,profile,favourites,0,3,false).Count==0,"Removing the final favorite does not invent a placeholder chart");
        for(int sort=0;sort<6;sort++)
        {
            profile.sortType=sort;profile.sortReverse=false;var normal=NativeLibrary.Build(catalog,profile,all,0,3,false);
            profile.sortReverse=true;var reverse=NativeLibrary.Build(catalog,profile,all,0,3,false);
            Check(normal.Count==reverse.Count,"Reverse retains every row for sort "+sort);
            Check(normal.Select(r=>r.song+"/"+r.chart+"/"+r.artist).Reverse().SequenceEqual(reverse.Select(r=>r.song+"/"+r.chart+"/"+r.artist)),"Reverse is the exact reversal, including equal-key ties, for sort "+sort);
            if(sort==4)
            {
                Check(normal.Count>rows.Count,"Artist aliases expand collaborations into their native multiple artist rows");
                Check(normal.Select(r=>r.artist).SequenceEqual(normal.Select(r=>r.artist).OrderBy(v=>v,StringComparer.Ordinal)),"Artist rows are sorted by the per-row artist alias");
            }
        }
        profile.sortType=2;profile.sortReverse=false;
        rows=NativeLibrary.Build(catalog,profile,all,0,3,false);
        Check(rows.Select(r=>catalog.songs[r.song].charts[r.chart].constant).SequenceEqual(rows.Select(r=>catalog.songs[r.song].charts[r.chart].constant).OrderBy(c=>c)),"Difficulty sorts use native decimal constants");
        Check(NativeLibrary.CompareVersion("1.10.0","1.9.9")>0,"Version order compares numeric components rather than strings");
        profile.sortType=3;var winning=rows[12];var ws=catalog.songs[winning.song];var wc=ws.charts[winning.chart];
        profile.records.Add(new BestRecord{key=NativeLibrary.RecordKey(ws,wc,false),score=1005000});
        rows=NativeLibrary.Build(catalog,profile,all,0,3,false);Check(rows[0].song==winning.song && rows[0].chart==winning.chart,"Score order places the highest actual local record first");
        var held=new HeldRepeat();Near(held.Poll(1,0),1,"Long press starts with one adjustment");
        Check(held.Poll(1,.2)==0,"Held speed does not repeat before its initial delay");
        Check(held.Poll(1,.35)==1 && held.Poll(1,.395)==1,"Held speed repeats at the configured fast interval");
        Check(held.Poll(-1,.4)==-1 && held.Poll(0,.41)==0 && held.Poll(1,.42)==1,"Direction changes and release reset the repeat state");
        foreach(int fps in new[]{30,60,240})
        {
            held.Reset();int adjustments=0;for(int f=0;f<=fps;f++)adjustments+=held.Poll(1,(double)f/fps);
            Check(adjustments==16,"One-second held adjustment count is frame-rate independent at "+fps);
        }
        var charge=new DecryptionGauge(1);charge.Judge(Judgement.Failed);Near(charge.Health,82,"Charge first miss loses 18 HP");
        charge.Judge(Judgement.Failed);Near(charge.Health,65.8,"Consecutive misses use the native miss-chain attenuation");
        charge.Judge(Judgement.Good);Near(charge.Health,66,"Good heals 0.4 of the base gain and resets the chain");
        charge.Judge(Judgement.Failed,true);Near(charge.Health,57,"Sustain penalty is halved");
        var harmony=new DecryptionGauge(2);harmony.Judge(Judgement.Failed);Near(harmony.Health,75,"Harmony uses its own loss value");
        var ultimate=new DecryptionGauge(3);ultimate.Judge(Judgement.Good);Check(!ultimate.Failed,"Ultimate kill threshold is Failed, not Good");ultimate.Judge(Judgement.Failed);Check(ultimate.Failed,"Ultimate fails immediately on the native kill judgement");
        var basic=new DecryptionGauge(0);for(int i=0;i<100;i++)basic.Judge(Judgement.Failed);Check(!basic.Failed && basic.Health==100,"Basic remains a no-fail style");
        Near(ResultMath.Rating(1010000,14.2,2),17.2,"Result rating follows the current native formula and clear bonus");
        Near(ResultMath.ExRating(1,14.2),1.58,"Result EX rating follows the source rounded-constant formula");
        Check(!SongTransition.CanPauseOpening(SongTransition.SwitchAt-.00001) && SongTransition.CanPauseOpening(SongTransition.SwitchAt),"Opening Esc is ignored before the room handoff and pauses from the handoff onward");
        int charts=0,events=0,rainbowCharts=0;var times=new List<double>();
        foreach(var song in catalog.songs)foreach(var info in song.charts)
        {
            var watch=Stopwatch.StartNew();var data=PlayCache.Read(Path.Combine(root,info.playCacheFile));var session=new RhythmSession(data.notes);
            Check(data.notes.Length==info.notes && session.TotalUnits==info.scoringNotes,"Compact cache preserves all scoring units: "+info.file);
            double cacheMs=watch.Elapsed.TotalMilliseconds;
            var source=json.Deserialize<ChartData>(File.ReadAllText(Path.Combine(root,info.file)));
            for(int i=0;i<data.notes.Length;i++)
            {
                var a=data.notes[i];var b=source.notes[i];
                Check(a.kind==b.kind && a.lane==b.lane && a.time==b.time && a.end==b.end && a.ticks==b.ticks && Math.Abs(a.tickInterval-b.tickInterval)<1e-9 && a.sourceReverseHold==b.sourceReverseHold,"Compact cache retains exact source note fields");
            }
            watch.Restart();var tempo=VscParser.ParseFile(Path.Combine(root,info.icTempoFile));
            var timeline=VsmTimeline.Load(Path.Combine(root,info.icTimelineFile),tempo,info.initialBpm,5);
            Check(timeline.Warnings.Count==0,"Every exported native timeline parses without silently changing malformed fields: "+info.file+" "+string.Join(";",timeline.Warnings));
            events+=timeline.Events.Count;rainbowCharts+=timeline.Events.Any(e=>e.Name=="rainbow" && e.Proxy==-1)?1:0;
            times.Add(cacheMs+watch.Elapsed.TotalMilliseconds);charts++;
        }
        Check(charts==724 && events==196083,"All finite native tween records are mapped to their actual registered IC names");
        Check(rainbowCharts>0,"Real shipped charts contain mapped rainbow tracks");
        var tempoFixture=VscParser.Parse("0,3,0,b:120\n");
        var colored=VsmTimeline.Parse("!obj:obj_base_gimmick\n0,0,linear,1,1,rainbow,-1\n",tempoFixture,120,5);
        var white=VsmTimeline.Empty(tempoFixture,120,5);
        var coloredState=new IcAmbientState(0,colored);coloredState.Advance(.8,2);
        Check(coloredState.Particles.Count>0 && coloredState.Particles.Any(p=>p.Rgb!=0xffffff),"IC rainbow sampling reaches the actual renderer particle tint");
        var whiteState=new IcAmbientState(0,white);whiteState.Advance(.8,2);Check(whiteState.Particles.All(p=>p.Rgb==0xffffff),"No rainbow track retains the native white branch");
        foreach(int fps in new[]{30,60,240})
        {
            var state=new IcAmbientState(0,colored);for(int f=0;f<=fps;f++)state.Advance((double)f/fps,2);
            var once=new IcAmbientState(0,colored);once.Advance(1,2);
            Check(state.Particles.Select(p=>p.X+"/"+p.Y+"/"+p.Rgb).SequenceEqual(once.Particles.Select(p=>p.X+"/"+p.Y+"/"+p.Rgb)),"IC particles are deterministic through skipped frames and pause/seek at "+fps);
        }
        var motion=NoteMotionSampler.Sample(colored,1000,5,null,tempoFixture);
        Near(motion.Y(0,0)-4,140,"IC motion retains the accepted default note anchor");Near(motion.Y(1000,0)-4,-60,"IC speed 5 retains the source 200 px/s mapping");
        var wave=VsmTimeline.Parse("0,0,linear,100,100,wave,-1\n0,0,linear,2,2,scrollind0,-1\n",tempoFixture,120,5);
        motion=NoteMotionSampler.Sample(wave,1000,5,null,tempoFixture);
        Check(Math.Abs(motion.Y(500,0)-motion.Y(500,1))>50,"Mapped lane scroll modifiers reach the IC motion sampler");
        times.Sort();Console.WriteLine("INFO: all-chart managed compact preparation + IC timeline parse P50="+times[times.Count/2].ToString("F2")+"ms P95="+times[(int)(times.Count*.95)].ToString("F2")+"ms; runs separately from the Unity animation thread.");
        Console.WriteLine("PASS: "+checks+" menu/library, held-input, gauge, compact-cache and actual IC timeline/motion/particle assertions; "+charts+" charts, "+events+" native tweens, "+rainbowCharts+" rainbow charts.");
    }
}
