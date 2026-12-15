using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using FullIc=InfinityCreatingPlayer;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        FullIc.Game wholeIc;
        FullIc.NativePlayEntry nativePlayEntry=FullIc.NativePlayEntry.Normal;
        RenderPipelineAsset wholeIcPreviousPipeline;
        Camera wholeIcPreviousCamera;
        bool wholeIcPreviousCameraEnabled;
        bool WholeIcActive=>wholeIc!=null;
        bool WholeIcVisible=>WholeIcActive&&(state==ScreenState.Playing||state==ScreenState.Paused||state==ScreenState.GaugeFailed||state==ScreenState.Finishing);
        static readonly string[] WholeIcScanMods={"scrollspeed","wave","scrollspeedind0","scrollspeedind1","scrollspeedind2","scrollspeedind3","scrollspeedind4","scrollspeedind5","scrollspeedind6"};
        void StartWholeIcPlayback()
        {
            StopWholeIcPlayback();
            if(string.IsNullOrEmpty(Chart.icPlayerChart))throw new InvalidDataException("Complete IC chart missing. Run Tools/import_ic_player_content.py.");
            string chartPath=Path.Combine(Root,Chart.icPlayerChart);
            var native=FullIc.NativeChart.Load(chartPath,Path.Combine(Root,"ic-stage-profiles.json"),mirror);
            native.ConfigureEntry(nativePlayEntry);
            native.TimingScale=session.TimingScale;
            native.PlayerName=profile.playerName;
            native.SeedMods=mods=>{mods.Seed("scrollspeed",FullIc.Play.NoteMotion.SpeedToScroll(profile.speed));CopyWholeIcScanMods(mods);};
            native.BeforeJudge=(controller,time)=>
            {
                SampleScanMods(time/1000);CopyWholeIcScanMods(controller.Mods);
                if(soundscanFlow&&(scanRunChallenge==27||scanRunChallenge==28))
                {
                    double speed=scanRunChallenge==27?1+(double)controller.Session.Combo/Math.Max(1,controller.Session.NoteCount):1+Math.Min(1,Math.Max(0,controller.NowMs)/Math.Max(1,musicDuration*1000));
                    if(Math.Abs(controller.MusicSpeed-speed)>1e-6)controller.SetExternalSpeed(speed);
                }
            };
            wholeIcPreviousPipeline=QualitySettings.renderPipeline;wholeIcPreviousCamera=Camera.main;
            wholeIcPreviousCameraEnabled=wholeIcPreviousCamera!=null&&wholeIcPreviousCamera.enabled;
            // Keep IC's original camera stack, including its nested captures.
            QualitySettings.renderPipeline=null;
            if(wholeIcPreviousCamera!=null)wholeIcPreviousCamera.enabled=false;
            var root=new GameObject("IC complete player");root.SetActive(false);
            var cameraObject=new GameObject("IC gameplay camera");cameraObject.transform.SetParent(root.transform,false);
            var camera=cameraObject.AddComponent<Camera>();
            // A proxy sends the gameplay camera to an RT. Keep a real
            // backbuffer camera so Unity presents a full-size Game view and
            // doesn't overlay its "No cameras rendering" placeholder.
            var presentationObject=new GameObject("IC backbuffer presentation");presentationObject.transform.SetParent(root.transform,false);
            var presentation=presentationObject.AddComponent<Camera>();presentation.cullingMask=0;presentation.depth=-100;
            presentation.clearFlags=CameraClearFlags.SolidColor;presentation.backgroundColor=Color.black;
            var settings=new FullIc.App.AppSettings
            {
                NoteSpeed=(int)Math.Round(profile.speed),TimingOffsetMs=-profile.offsetMs,VisualOffsetMs=profile.visualOffsetMs,
                MusicVolume=(int)Math.Round(profile.volume*100),BackgroundParticleDensity=profile.backgroundParticles,
                Autoplay=autoplay,FcAcIndicator=profile.showFcAcIndicator,JudgementCounter=profile.showJudgementCounts,
                ComboDisplay=Math.Max(1,profile.topNumberMode),LaneBeamOpacity=(int)Math.Round(profile.laneBeamOpacity*100),
                LaneKeys=(string[])profile.keys.Clone(),ResolutionWidth=Screen.width,ResolutionHeight=Screen.height,
                Fullscreen=Screen.fullScreen,FrameRateIndex=(int)profile.Option(2,4),VSync=profile.Option(52)!=0,
                GimmickOffsetMs=profile.Option(13),PauseUnfocus=profile.Option(15,1)!=0,Pacemaker=profile.Option(40)!=0
            };
            var configuration=new FullIc.HostedConfiguration
            {
                ContentRoot=Path.Combine(Root,"IcPlayer"),ChartsRoot=Path.Combine(Root,"IcPlayer/Charts"),
                Song=Path.GetFileName(Path.GetDirectoryName(chartPath)),Difficulty=Chart.sourceDifficulty,
                Native=native,Settings=settings,Camera=camera,Clip=songClip,StartDsp=introDsp+SongTransition.SwitchAt,
                NoteSpeed=profile.speed,InitialSpeed=soundscanFlow?scanPitch:1,StagePreview=Chart.noteMechanicsOnly,Mirror=mirror,ShowTopNumber=profile.topNumberMode>0,EnableParticles=profile.hitParticles,
                GameplayGlow=profile.gameplayGlow,JudgementStyle=profile.judgementStyle,EarlyLateMode=profile.earlyLateMode,
                NoteAlignment=(int)profile.Option(55),SpawnThreshold=(int)profile.Option(46),ReducedParticles=profile.Option(23)!=0,
                LagbackThresholdMs=profile.Option(54,100),EscapeKey=KeyLabel(profile.menuCancel),LegacyJudgements=profile.Option(39)!=0,
                Updated=WholeIcUpdated,ReadLane=(lane,held,pressed)=>
                {
                    held[lane]=(PhysicalHeldMask()&(1<<lane))!=0;
                    int mask=0;for(int i=0;i<4;i++)if(Down(laneKeys[i]))mask|=1<<i;
                    pressed[lane]=(ScanInputMask(mask)&(1<<lane))!=0;
                }
            };
            var entry=new FullIc.SongEntry{Root=configuration.ChartsRoot,FolderRel=configuration.Song,Title=SongTitle,Artist=SongArtist,BpmDisplay=SongBpm,JacketPath=native.JacketPath};
            entry.Folders.Add(Path.GetDirectoryName(native.SourcePath));entry.Difficulties.Add(Chart.sourceDifficulty);entry.DifficultyFiles[Chart.sourceDifficulty]=chartPath;entry.DifficultyDisplay[Chart.sourceDifficulty]=Chart.level;
            configuration.ExactSong=entry;
            wholeIc=root.AddComponent<FullIc.Game>();wholeIc.Hosted=configuration;root.SetActive(true);wholeIc.PrepareHosted();
        }
        void CopyWholeIcScanMods(FullIc.Play.ModValueStore mods)
        {
            if(scanMods==null)return;
            foreach(string name in WholeIcScanMods)if(scanMods.TryRead(name,out double value))mods.Write(name,value);
        }
        void WholeIcUpdated(FullIc.App.AppController controller)
        {
            var source=controller.Session;if(source==null)return;
            session.ImportPlaybackSnapshot(source.Acrit,source.Crit,source.Great,source.Good,source.Miss,source.Combo,source.MaxCombo,controller.JudgeTimeMs/1000);
            gameplayFrameTime=controller.JudgeTimeMs/1000;
            // Only the IC judgement stream feeds the existing gauge/reward UI.
            if(controller.JudgedThisFrame)foreach(var hit in source.JudgementsThisUpdate)
            {
                int kind=hit.Kind==FullIc.Play.HitKind.Mine?(hit.Lane>=4?NoteKinds.BumperMine:NoteKinds.Mine)
                    :hit.Kind==FullIc.Play.HitKind.Wide?(hit.TimingBumper?NoteKinds.TimingBumper:NoteKinds.Bumper):hit.Kind==FullIc.Play.HitKind.Chip?NoteKinds.Chip:NoteKinds.Hold;
                FeedbackStyle style=hit.Kind==FullIc.Play.HitKind.HoldTick?FeedbackStyle.Sustain:FeedbackStyle.None;
                if(hit.Indicator)style|=FeedbackStyle.Indicator;
                RegisterResultJudgement(new JudgementFeedback(kind,hit.Lane>=4?hit.Lane-4:hit.Lane,(Judgement)hit.Judge,gameplayFrameTime,hit.ErrorMs/1000,style));
                if(!developerPerfectRun&&hit.Judge!=FullIc.Play.Judge.Miss&&hit.Kind!=FullIc.Play.HitKind.Mine&&(hit.Indicator||hit.Kind==FullIc.Play.HitKind.HoldTick&&profile.Option(20,1)!=0))PlayHit();
                if(wholeIc!=null&&hit.Indicator){wholeIc.Hosted.LastHitErrorMs=hit.ErrorMs;wholeIc.Hosted.LastHitJudge=(int)hit.Judge;wholeIc.RecordHostedGraph(controller.JudgeTimeMs,hit.ErrorMs,(int)hit.Judge);}
                double threshold=profile.earlyLateMode==1?35:70;
                if(wholeIc!=null&&profile.earlyLateMode>0&&(kind==NoteKinds.Chip||kind==NoteKinds.TimingBumper)&&hit.Judge!=FullIc.Play.Judge.Miss&&Math.Abs(hit.ErrorMs)>threshold+1e-7)
                {wholeIc.Hosted.EarlyLateTime=controller.JudgeTimeMs;wholeIc.Hosted.EarlyLateError=hit.ErrorMs;}
            }
            if(wholeIc!=null&&gauge!=null){wholeIc.Hosted.GaugeFrame=gauge.Mode==0?-1:DecryptionGauge.SourceIds[gauge.Mode];wholeIc.Hosted.GaugeHealth=gauge.Health;}
            if(source.NoteCount!=session.TotalUnits)throw new InvalidDataException("IC/VE result unit mismatch");
        }
        bool UpdateWholeIcPlaying()
        {
            if(!WholeIcActive)return false;
            wholeIc.Hosted.Visible=true;
            if(Down(Key.Escape)){Pause();return true;}
            if(!wholeIc.Ready)return true;
            if(gauge?.Failed==true){wholeIc.SetHostedPaused(true);OpenNativeFailure();return true;}
            if(wholeIc.Controller.NowMs/1000>=SongTransition.EndAt(musicDuration,session.EndTime,profile.offsetMs))Finish();
            return true;
        }
        void CompleteWholeIcTheory()
        {
            wholeIc.Controller.CompleteTheoryForDevelopment();var source=wholeIc.Controller.Session;
            session.ImportPlaybackSnapshot(source.Acrit,source.Crit,source.Great,source.Good,source.Miss,source.Combo,source.MaxCombo,wholeIc.Controller.JudgeTimeMs/1000);
            gameplayFrameTime=wholeIc.Controller.JudgeTimeMs/1000;wholeIc.StopHostedAudio();
        }
        void StopWholeIcPlayback()
        {
            if(wholeIc==null)return;
            wholeIc.StopHostedAudio();wholeIc.Hosted.Visible=false;var root=wholeIc.gameObject;root.SetActive(false);Destroy(root);wholeIc=null;
            QualitySettings.renderPipeline=wholeIcPreviousPipeline;
            if(wholeIcPreviousCamera!=null)wholeIcPreviousCamera.enabled=wholeIcPreviousCameraEnabled;
            wholeIcPreviousCamera=null;
        }
    }
}
