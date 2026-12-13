using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using InfinityCreating;
using InfinityCreating.Play;
using InfinityCreating.Play.Cmpf;
using VisionStarchasers;

static class IcGimmickTests
{
    static int checks;
    static void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
    static void Near(double actual,double expected,string message)=>Check(Math.Abs(actual-expected)<1e-5,message+" / "+actual+" vs "+expected);
    static void Main(string[] args)
    {
        string root=args[0];var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=1000};
        var catalog=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(root,"catalog.json")));
        var profiles=json.Deserialize<IcStageCatalog>(File.ReadAllText(Path.Combine(root,"ic-stage-profiles.json")));
        Check(profiles.objects.Length==26,"All native stage HUD/default profiles are imported");
        foreach(var profile in profiles.objects)
        {
            var nativeStage=VsmTimeline.Parse("!obj:"+profile.name,VscParser.Parse(""),120);var nativeMods=new ModValueStore();profiles.Seed(nativeMods);profile.Seed(nativeMods);
            nativeMods.Write("fx_chroma_distort",0);var settings=ProxyPostProcessSettings.Sample(nativeStage,1000,nativeMods);
            Check(!settings.ChromaEnabled,"Zero native chroma does not activate a destructive full-surface pass: "+profile.name);
        }
        var enabledTimeline=VsmTimeline.Parse("!obj:obj_base_gimmick\n0,999,linear,2,2,fx_chroma_distort,-1",VscParser.Parse(""),120);
        Check(ProxyPostProcessSettings.Sample(enabledTimeline,1000).ChromaEnabled,"A chart's nonzero chroma event still enables the effect");
        var resetCrop=GimmickCrop.FromMods((double).35f,(double).35f,0,(double).08f,0);
        Near(resetCrop.Left,113,"Native f32 crop-reset marker restores the lane's left edge");Near(resetCrop.AbsWidth,95,"Native f32 crop-reset marker restores the full lane width");Near(resetCrop.Top,0,"Native f32 vertical reset retains the original top edge");
        Near(GimmickCrop.FromMods(114,138).AbsWidth,24,"A genuine lane crop remains cropped");
        var unravel=IcStageProfile.Find(profiles,"obj_unraveling_gimmick");Check(!unravel.comboInGui && !unravel.judgementInGui && !unravel.earlyLateInGui && !unravel.fadeInTrack,"Unraveling captures its full HUD without inheriting stop-motion's alpha gate");
        var stop=IcStageProfile.Find(profiles,"obj_stopmotion_gimmick");Check(!stop.comboInGui && stop.fadeInTrack,"stop-motion uses native captured combo and track fade");
        foreach(var song in catalog.songs)foreach(var chart in song.charts)
        {
            var tempo=VscParser.ParseFile(Path.Combine(root,chart.icTempoFile));var timeline=VsmTimeline.Load(Path.Combine(root,chart.icTimelineFile),tempo,chart.initialBpm);
            var profile=IcStageProfile.Find(profiles,timeline.ObjectName);var mods=new ModValueStore();profile.Seed(mods);
            foreach(double beat in new[]{0.0,64,300,560,700})
            {
                double ms=timeline.TimeAtBeat(beat);mods.Refresh(timeline,-double.MaxValue,ms);IcNativeMpf.Sample(timeline,ms,mods);
                var hud=IcComboDisplay.Sample(timeline,mods,ms,"123",true);Check(hud.Text!=null,"Every actual stage produces a valid top-number value");
                var proxies=GimmickProxySampler.Sample(timeline,ms,timeline.ObjectName=="obj_custom_gimmick",false,mods);
                foreach(var proxy in proxies)
                {
                    var t=proxy.Transform;Check(!double.IsNaN(t.OffsetX) && !double.IsNaN(t.OffsetY) && !double.IsNaN(t.ScaleX) && !double.IsNaN(t.ScaleY),"Actual proxy transforms remain finite");
                }
                if(song.key=="stopmotion" && beat==700)
                {
                    Near(ms,700.0/288*60000,"stop-motion's visual timeline uses its native 288 BPM override");
                    Check(hud.Label=="CYCLE COUNT" && hud.Text!="123" && hud.Visible,"stop-motion replaces the ordinary counter with the cycle count");
                    Near(ModRead.At(mods,timeline,"uialpha",ms,0),1,"A direct seek applies the earlier zero-duration UI reveal");
                }
            }
            foreach(var entry in timeline.PerFrameEvents)Check(GimmickMpfSampler.HasBuiltIn(timeline.ObjectName,entry.Name),"Every shipped native mpf callback has an execution path: "+entry.Name);
        }
        var native=VsmTimeline.Parse("!obj:obj_unraveling_gimmick\n0,0,linear,1,1,aberamp,-1\nmpf\n0,10,aberControl",VscParser.Parse(""),120);
        var values=new ModValueStore();IcNativeMpf.Sample(native,500,values);Near(ModRead.At(values,native,"abx",500,0),.2*Math.Sin(.25*Math.PI),"Native aberration's x modulation");Near(ModRead.At(values,native,"aby",500,0),-.4*Math.Cos(.25*Math.PI),"Native aberration's y modulation");
        Check(ProxyPostProcessSettings.KindFor("obj_unraveling_gimmick")==ProxyPostProcessKind.UnravelingMain,"Unraveling selects its independent native shader");
        var timing=new RhythmSession(new[]{new NoteData{kind=0,lane=0,time=1}});timing.SetJudgeWindow(0,10);timing.Press(0,1.02);Check(timing.Counts[1]==1,"Script judgement timing reaches the real note judge");
        var reset=new RhythmSession(new[]{new NoteData{kind=0,lane=0,time=1}});reset.SetJudgeWindow(0,10);reset.ResetJudgeWindows();reset.Press(0,1.02);Check(reset.Counts[0]==1,"A timing reset restores the original windows");
        var script=CmpfParser.Parse("::Main::\nset_mod_val(\"gray\", 0.75);\n", "probe");
        Check(script!=null,"The full IC cmpf parser is linked");
        var store=new ModValueStore();var host=new CmpfScriptHost(store){Timeline=native};host.Update(0);
        var executable=CmpfParser.Parse("::Init::\nregister_mod(\"probe\", 2);\n::Main::\nset_mod_val(\"probe\", 9);\nshort_msg(\"counter probe\");\ncall_callback_mod(\"sc_firework\", 0, 20, 5);\n", "probe");
        var state=new CmpfState(executable.SlotCount);CmpfInterpreter.Execute(executable,executable.Init,state,host.Functions);CmpfInterpreter.Execute(executable,executable.Main,state,host.Functions);
        Near(ModRead.At(store,native,"probe",0,0),9,"The actual script VM executes registered mod writes");
        Check(host.Messages.Count==1 && host.Messages[0].Text=="counter probe","The actual VM queues on-screen messages");
        host.Update(1);
        Check(host.Scheduler.TryTakeTrigger(out var callback) && callback.Name=="sc_firework" && callback.Val2==5,"The actual VM dispatches visual callbacks");
        var counter=VsmTimeline.Parse("!obj:obj_stopmotion_gimmick\n0,999,linear,420,420,sm_cyclecount,-1\n0,999,linear,1,1,hide_combo,-1",VscParser.Parse(""),120);
        Check(!IcComboDisplay.Sample(counter,null,1000,"123",true).Visible,"hide_combo also suppresses a stage-specific counter");
        var simple=VsmTimeline.Parse("!obj:obj_distortedfate_gimmick\n0,999,linear,7.52,7.52,df_countdown,-1",VscParser.Parse(""),120);
        var countdown=IcComboDisplay.Sample(simple,null,1000,"123",false);Check(countdown.Visible && countdown.Text=="7.52" && countdown.Label=="COUNTDOWN","A stage countdown replaces even a disabled ordinary combo number");
        var skin=new InfinityCreating.View.NoteSkinView();var custom=VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,0,linear,2,2,changeskin,-1\n0,999,linear,0.5,0.5,chorus_greenleft_overlay,-1",VscParser.Parse(""),120);
        skin.Sample(custom,1000,false);Check(skin.Skin==0 && Math.Abs(skin.AllisonMix-.5)<.01,"The skin-change flag does not disable the independent Allison overlay");
        skin.Sample(custom,1000,true);Check(skin.Skin==2,"A custom timeline selects a configured skin");
        Check(skin.TriggerSkinChange(3,1500,true),"Script skin callbacks are accepted when enabled");skin.Sample(custom,1500,true);Check(skin.Skin==3,"A newer script skin overrides the earlier chart skin");
        foreach(var song in catalog.songs.Where(s=>s.key=="stargazers"))foreach(var chart in song.charts)
        {
            var tempo=VscParser.ParseFile(Path.Combine(root,chart.icTempoFile));var nativeSkin=VsmTimeline.Load(Path.Combine(root,chart.icTimelineFile),tempo,chart.initialBpm);
            foreach(double ms in new[]{76127.999,76128,85000,96758,96758.001,75000})
            {skin.Sample(nativeSkin,ms,false);Check(skin.Skin==(nativeSkin.ObjectName=="obj_stargazers_gimmick" && ms>=76128 && ms<=96758?3:0),"Native STARGAZERS skin follows the original stage and millisecond boundaries, including replay: "+chart.difficulty+" / "+ms);}
        }
        var stargazers=VsmTimeline.Parse("!obj:obj_stargazers_gimmick",VscParser.Parse(""),186);
        skin.Sample(stargazers,76000,false);Check(skin.SkinForNote(76.129f,false)==3 && skin.Skin==0,"Incoming Stargazers notes use their own time before the playhead reaches the segment");
        skin.Sample(stargazers,96500,false);
        Check(skin.SkinForNote(96.532258f,false)==3 && skin.SkinForNote(96.774187f,false)==0,"New-skin timing bumpers coexist with incoming old-skin holds before the playhead boundary");
        Check(skin.SkinForNote(96.758f,false)==3 && skin.SkinForNote(96.75801f,false)==0,"Pending note boundaries use the note seconds' source precision");
        Check(skin.SkinForNote(96.0f,true)==3,"Already pressed holds use the Step-event skin");
        skin.Sample(stargazers,96759,false);Check(skin.SkinForNote(96.0f,true)==0 && skin.SkinForNote(96.75f,false)==3,"Pressed holds and still-pending notes retain their distinct native drawing rules");
        skin.ResetScriptTriggers();skin.Sample(custom,1000,true);Check(skin.SkinForNote(100,false)==2,"Custom changeskin retains its existing global semantics");
        var stopSkin=VsmTimeline.Parse("!obj:obj_stopmotion_gimmick\n0,999,linear,1,1,stopmotionnoteskin,-1",VscParser.Parse(""),120);skin.Sample(stopSkin,1000,false);Check(skin.Skin==1,"Native stop-motion skin uses its existing chart modifier");
        var novaSkin=VsmTimeline.Parse("!obj:obj_extendnova_gimmick\n0,999,linear,1,1,en_whiteoverlay,-1",VscParser.Parse(""),120);skin.Sample(novaSkin,1000,false);Check(skin.Skin==2,"Native Extendnova skin uses its existing white-overlay modifier");
        var seek=new RhythmSession(new[]{new NoteData{kind=0,lane=0,time=1},new NoteData{kind=0,lane=1,time=2}});seek.Press(0,1);seek.SeekForGimmick(0);Check(seek.Resolved==0 && seek.Score==0 && seek.Combo==0 && seek.Notes[0].State==NoteState.Pending,"A gimmick jump clears scoring state and restores notes for replay");
        Console.WriteLine("PASS: "+checks+" IC stage, callback, proxy, counter, tempo and real judgement checks.");
    }
}
