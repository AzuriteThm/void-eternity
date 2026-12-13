using System;
using System.IO;
using InfinityCreating;
using InfinityCreating.Play;
using InfinityCreating.Play.Cmpf;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame:ICmpfJudge,ICmpfGameVars
    {
        IcGimmickScene icScene;
        ModValueStore icMods;
        CmpfScriptHost icHost;CmpfRunner icRunner;
        double icPreviousMs=double.NaN,icPlayback=1,icBaseTime,icClockPosition;
        bool icClockReady,icAnySlash;
        bool icMusicControl=true,icSkinChange,icDistortBackground=true,icJacketGlow;
        readonly InfinityCreating.View.NoteSkinView icNoteSkins=new InfinityCreating.View.NoteSkinView();
        IcStageCatalog icStages;IcStageProfile icStage=new IcStageProfile();
        readonly System.Random icRandom=new System.Random(20261212);
        void InitializeIcGimmicks()
        {
            icPlayback=1;icClockReady=false;icPreviousMs=double.NaN;icMods=scanMods??new ModValueStore();
            icStages??=JsonUtility.FromJson<IcStageCatalog>(File.ReadAllText(Path.Combine(Root,"ic-stage-profiles.json")));
            icStage=IcStageProfile.Find(icStages,icTimeline?.ObjectName);
            if(icTimeline?.ObjectName!="obj_custom_gimmick")icStages.Seed(icMods);icStage.Seed(icMods);
            icScene??=new IcGimmickScene(Root);
            icScene.SetMods(icMods);
            string source=Path.Combine(Root,Chart.originalChartFile);
            icMusicControl=ChartLibrary.ReadGimmickFlag(source,Chart.sourceDifficulty,"ENABLE_MUSIC_CONTROL",true);
            icSkinChange=ChartLibrary.ReadGimmickFlag(source,Chart.sourceDifficulty,"ENABLE_SKIN_CHANGE",false);
            icDistortBackground=ChartLibrary.ReadGimmickFlag(source,Chart.sourceDifficulty,"ENABLE_DISTORT_BG",true);
            icJacketGlow=ChartLibrary.ReadGimmickFlag(source,Chart.sourceDifficulty,"JACKET_GLOW",false);
            icScene.NewTrapezoidCalculation=ChartLibrary.ReadGimmickFlag(source,Chart.sourceDifficulty,"NEW_PRTRX_CALCULATION",false);
            icNoteSkins.Mods=icMods;icNoteSkins.ResetScriptTriggers();
            icScene.ChartStartMs=gameplayFrameTime*1000;
            icScene.SetChart(icTimeline,source,Path.Combine(Root,"Art","song_"+JacketKey+"_0.png"));
            icHost=new CmpfScriptHost(icMods){Timeline=icTimeline,Judge=this,GameVars=this,Input=new IcInput(this),LogLine=Debug.Log,ModDefault=IcModDefault,GameVarWarning=Debug.LogWarning};
            var scripts=CmpfScriptLibrary.Load(source,Chart.sourceDifficulty);foreach(string warning in scripts.Warnings)Debug.LogWarning(warning);
            icRunner=new CmpfRunner(scripts,icHost){Log=Debug.Log,ErrorLog=s=>Debug.LogWarning(s)};
        }
        double? IcModDefault(string name)
        {
            var image=icScene?.ModDefault(name);if(image.HasValue)return image;
            if(TextCatalog.TryDefaultModValue(name,out double text))return text;
            if(name.Equals("scrollspeed",StringComparison.OrdinalIgnoreCase))return NoteMotion.SpeedToScroll(profile.speed);
            return ModDefaults.TryGet(name,out double value)?value:(double?)null;
        }
        double IcSongTime()
        {
            double basis=soundscanFlow?ScanSongTime():AudioSettings.dspTime-startDsp;
            if(basis<0 || !icClockReady){icClockPosition=basis;icBaseTime=basis;icClockReady=true;}
            else{icClockPosition+=(basis-icBaseTime)*icPlayback;icBaseTime=basis;}
            music.pitch=(float)((soundscanFlow?scanPitch:1)*icPlayback);return icClockPosition;
        }
        void SampleIcGimmicks(double time)
        {
            double ms=time*1000;if(icHost==null || ms==icPreviousMs)return;
            double previous=IcCompatibility.Finite(icPreviousMs)?icPreviousMs:-double.MaxValue;
            icMods.Refresh(icTimeline,previous,ms);icHost.Update(ms);icRunner.Update(icTimeline,ms);IcNativeMpf.Sample(icTimeline,ms,icMods);
            if(icMusicControl && PlaySpeedGimmick.TryFindCrossings(icTimeline,previous,ms,out double speed,out _))icPlayback=PlaySpeedGimmick.ClampSpeed(icPlayback*speed);
            if(icMusicControl && JumptoBeatGimmick.TryFindCrossing(icTimeline,previous,ms,out var jump)){SeekIc(jump.TargetMs);return;}
            while(icHost.Scheduler.TryTakeTrigger(out var trigger))
            {
                if(trigger.Phase!=CmpfTriggerPhase.Start)continue;
                switch(trigger.Name)
                {
                    case "playspeed":if(icMusicControl)icPlayback=PlaySpeedGimmick.ClampSpeed(icPlayback*PlaySpeedGimmick.Quantize(trigger.Val2));break;
                    case "jumpto_beat":if(icMusicControl){SeekIc(icTimeline.TimeAtBeat(trigger.Val2));return;}break;
                    case "jumpto_s":if(icMusicControl){SeekIc(trigger.Val1!=0?trigger.Val2*1000:trigger.Val2);return;}break;
                    case "recolor":GimmickRecolor.Trigger(icMods,icRandom);break;
                    case "changeskin":icNoteSkins.TriggerSkinChange(trigger.Val2,trigger.TimeMs,icSkinChange);break;
                    default:if(!icScene.Trigger(trigger.Name,trigger.TimeMs,trigger.Val1,trigger.Val2))Debug.LogWarning("Unsupported IC callback: "+trigger.Name);break;
                }
            }
            icAnySlash=icMods.TryRead(SlashGimmick.AnyColorFlag,out double slash) && slash>0;
            if(icAnySlash)icMods.Write(SlashGimmick.AnyColorFlag,0);icPreviousMs=ms;
            icNoteSkins.Sample(icTimeline,icTimeline?.ObjectName=="obj_custom_gimmick"?ms:NativeSkinTime(ms),icSkinChange);
        }
        void SeekIc(double targetMs)
        {
            if(!IcCompatibility.Finite(targetMs))return;double target=targetMs/1000;
            music.Stop();startDsp=AudioSettings.dspTime-target;ResumeScanClock(AudioSettings.dspTime,target);
            if(target>=0){music.time=(float)Math.Min(target,Math.Max(0,musicDuration-.001));music.Play();}else music.PlayScheduled(startDsp);
            icClockPosition=icBaseTime=target;icClockReady=true;gameplayFrameTime=target+profile.offsetMs/1000;
            session.SeekForGimmick(target+profile.offsetMs/1000);icMods.Clear();if(icTimeline?.ObjectName!="obj_custom_gimmick")icStages.Seed(icMods);icStage.Seed(icMods);icMods.Refresh(icTimeline,-double.MaxValue,targetMs);
            icHost.Reset();icRunner.Reset();icNoteSkins.ResetScriptTriggers();icNoteSkins.Sample(icTimeline,targetMs,icSkinChange);icPreviousMs=targetMs;hitEffects.Clear();
        }
        double NativeSkinTime(double visualMs)=>visualMs-profile.offsetMs+profile.visualOffsetMs;
        float IcHudAlpha(double time)=>icStage.fadeInTrack?Mathf.Clamp01((float)ModRead.At(icMods,icTimeline,"uialpha",time*1000,1)):1;
        void DrawIcMessages(double time)
        {
            var queue=icHost?.Messages;if(queue==null)return;
            for(int i=0;i<queue.Count;i++)
            {
                var message=queue[i];float width=Mathf.Min(310,hudFont.Metrics.Measure(message.Text)+8),x=320-width+width*(float)message.OffscreenFraction(time*1000),y=92+message.Slot*16;
                Rect(x,y,width,15,Color.black);hudFont.Draw(message.Text,x+4,y+2,Color.white);
            }
        }
        void DrawIcLayer(int from,int until)
        {
            var layer=icScene?.Layer(from,until);if(layer!=null)PixelCanvas.DrawHighResolutionTexture(new Rect(0,0,320,180),layer);
        }
        void ComposeIcScene(Texture background)
        {
            var output=icScene?.Compose(PixelCanvas.RecordedQuads,background);
            if(output!=null){GUI.color=Color.white;PixelCanvas.DrawHighResolutionTexture(new Rect(0,0,320,180),output);}
        }
        void DrawIcCombo(double time)
        {
            var display=IcComboDisplay.Sample(icTimeline,icMods,time*1000,TopNumberDisplay.Text(profile.topNumberMode,session),profile.topNumberMode>0);
            if(!display.Visible)return;
            var previous=GUI.color;float alpha=icStage.fadeInTrack?Mathf.Clamp01((float)ModRead.At(icMods,icTimeline,"uialpha",time*1000,1)):1;
            comboFont.Draw(display.Text,GameplayLayout.ComboCenterX,11+(float)hudAnimation.ComboOffset(time),new Color(1,1,1,alpha),1,visibleBounds:true);
            if(display.Label.Length>0)hudFont.Draw(display.Label,160,23+(float)hudAnimation.ComboOffset(time),new Color(1,1,1,alpha),1);
            GUI.color=previous;
        }
        double ICmpfJudge.JudgeCount(int type)=>session!=null && type>=0 && type<5?session.Counts[type]:0;
        void ICmpfJudge.AddJudgeCount(int type,int count,bool early)
        {
            if(session==null || type<0 || type>=5)return;session.AdjustJudgement(type,count);
            if(type>0)(early?earlyCounts:lateCounts)[type]=Math.Max(0,(early?earlyCounts:lateCounts)[type]+count);
        }
        double ICmpfJudge.Combo=>session?.Combo??0;
        double ICmpfJudge.MaxCombo=>session?.MaxCombo??0;
        double ICmpfJudge.Score(bool minus)=>session==null?0:minus?1010000-session.MaximumScore:session.Score;
        double ICmpfJudge.ScoreEx=>session?.ExScore??0;
        void ICmpfJudge.SetJudgeWindow(int slot,double ms)=>session?.SetJudgeWindow(slot,ms);
        void ICmpfJudge.ResetJudgeWindows()=>session?.ResetJudgeWindows();
        bool ICmpfGameVars.TryReadGlobal(string name,out CmpfValue value)
        {
            switch(name)
            {
                case "chart_id":value=CmpfValue.FromString(Song.key);return true;
                case "current_difficulty":value=CmpfValue.FromString(Chart.sourceDifficulty);return true;
                case "player_name":value=CmpfValue.FromString(profile.playerName);return true;
                case "song_speed":value=CmpfValue.FromNumber(icPlayback*(soundscanFlow?scanPitch:1));return true;
                case "op_note_speed":value=CmpfValue.FromNumber(profile.speed);return true;
            }
            double? number=name switch
            {
                "op_autoplay"=>autoplay?1:0,"op_timing_offset"=>profile.offsetMs,"op_visual_offset"=>profile.visualOffsetMs,
                "op_bgparticles"=>profile.backgroundParticles,"paused"=>state==ScreenState.Paused?1:0,
                "notecount"=>session?.TotalUnits??0,"notevalue"=>session?.TotalUnits>0?1010000.0/session.TotalUnits:0,
                "currentscore"=>session?.Score??0,"minusscore"=>session==null?0:1010000-session.MaximumScore,"gamescore"=>session?.ExScore??0,
                "currentcombo"=>session?.Combo??0,"maxcombo"=>session?.MaxCombo??0,
                "count_acrit"=>session?.Counts[0]??0,"count_crit"=>session?.Counts[1]??0,"count_great"=>session?.Counts[2]??0,"count_good"=>session?.Counts[3]??0,"count_miss"=>session?.Counts[4]??0,
                "count_early_crit"=>earlyCounts[1],"count_early_great"=>earlyCounts[2],"count_early_good"=>earlyCounts[3],"count_early_miss"=>earlyCounts[4],
                "count_late_crit"=>lateCounts[1],"count_late_great"=>lateCounts[2],"count_late_good"=>lateCounts[3],"count_late_miss"=>lateCounts[4],
                "earlynotes"=>earlyCounts[1]+earlyCounts[2]+earlyCounts[3],"latenotes"=>lateCounts[1]+lateCounts[2]+lateCounts[3],_=>null
            };
            value=number.HasValue?CmpfValue.FromNumber(number.Value):CmpfValue.Undefined;return number.HasValue;
        }
        bool ICmpfGameVars.TryReadInstance(string obj,string name,int index,out CmpfValue value)
        {
            double n=double.NaN;
            if(obj=="cc" && index==0)
            {
                if(name=="timings"){var windows=new CmpfArray(5);for(int slot=0;slot<5;slot++)windows.Items.Add(CmpfValue.FromNumber(session.JudgeWindow(slot)));value=CmpfValue.FromArray(windows);return true;}
                if(name.StartsWith("mod_",StringComparison.Ordinal))n=ModRead.At(icMods,icTimeline,name.Substring(4),icHost.TimeMs,0);
                else if(name=="currentbeataccurate")n=icTimeline.BeatAtTime(icHost.TimeMs);
                else if(name=="bpm")n=icTimeline.BpmAtTime(icHost.TimeMs);
                else if(name=="bps")n=icTimeline.BpmAtTime(icHost.TimeMs)/60;
                else if(name=="life")n=gauge?.Health??100;
                else if(name=="currentms")n=icHost.TimeMs;
                else if(name=="cpos")n=icHost.TimeMs/1000;
                else if(name=="song_speed")n=icPlayback*(soundscanFlow?scanPitch:1);
                else if(name=="notecount")n=session.TotalUnits;
                else if(name=="enable_music_control")n=icMusicControl?1:0;
                else if(name=="enable_skin_change")n=icSkinChange?1:0;
                else if(name=="enable_distort_bg")n=icDistortBackground?1:0;
                else if(name=="jacket_glow")n=icJacketGlow?1:0;
                else if(name=="new_prtrx_calculation")n=icScene.NewTrapezoidCalculation?1:0;
            }
            value=IcCompatibility.Finite(n)?CmpfValue.FromNumber(n):CmpfValue.Undefined;return IcCompatibility.Finite(n);
        }
        sealed class IcInput:ICmpfInput
        {
            readonly PhaseOneGame game;public IcInput(PhaseOneGame value){game=value;}
            public bool LanePressed(int lane)=>lane>=0 && lane<4 && game.Down(game.laneKeys[lane]);
            public bool LaneReleased(int lane)=>lane>=0 && lane<4 && Keyboard.current!=null && Keyboard.current[game.laneKeys[lane]].wasReleasedThisFrame;
            public bool LaneHeld(int lane)=>lane>=0 && lane<4 && game.KeyboardHeld(game.laneKeys[lane]);
            public bool KeyState(int code,int state)
            {
                if(!IcKeyMap.TryMap(code,out var primary,out var secondary))return false;
                return Query(primary,state)||Query(secondary,state);
            }
            static bool Query(Key key,int state){if(key==Key.None || Keyboard.current==null)return false;var k=Keyboard.current[key];return state==0?k.wasPressedThisFrame:state==1?k.wasReleasedThisFrame:k.isPressed;}
            public bool MouseButton(int button,int state)
            {
                var mouse=Mouse.current;if(mouse==null)return false;
                if(button==3)return MouseButton(0,state)||MouseButton(1,state)||MouseButton(2,state);
                var b=button==1?mouse.middleButton:button==2?mouse.rightButton:mouse.leftButton;return state==0?b.wasPressedThisFrame:state==1?b.wasReleasedThisFrame:b.isPressed;
            }
            public bool WheelUp()=>Mouse.current?.scroll.ReadValue().y>0;
            public bool WheelDown()=>Mouse.current?.scroll.ReadValue().y<0;
            public void MousePosition(out double x,out double y){var p=Mouse.current==null?Vector2.zero:game.MainMousePosition();x=p.x;y=p.y;}
        }
    }
}
