using System;
using System.IO;
using System.Collections;
using UnityEngine;
using InfinityCreatingPlayer.App;
using InfinityCreatingPlayer.View;

namespace InfinityCreatingPlayer
{
    public sealed class HostedConfiguration
    {
        public string ContentRoot,ChartsRoot,Song,Difficulty;
        public Camera Camera;
        public AudioClip Clip;
        public NativeChart Native;
        public SongEntry ExactSong;
        public AppSettings Settings;
        public double StartDsp;
        public double NoteSpeed=5,InitialSpeed=1,GaugeHealth=100;
        public int GaugeFrame=-1;
        public bool StagePreview,Mirror,ShowTopNumber=true,EnableParticles=true;
        public bool GameplayGlow=true;
        public int JudgementStyle=2,EarlyLateMode=1;
        public int NoteAlignment,SpawnThreshold,LastHitJudge=-1;
        public bool ReducedParticles,LegacyJudgements;
        public double LagbackThresholdMs=100,LastHitErrorMs;
        public string EscapeKey="Escape";
        public double EarlyLateTime=double.NegativeInfinity,EarlyLateError;
        public bool Visible=true;
        public Action<AppController> Updated;
        public Action<int,bool[],bool[]> ReadLane;
    }

    // Only app entry/exit and host policy live here. Game.Update, PlaySession,
    // PlayfieldView, effect renderers and the camera/proxy order are upstream IC.
    public sealed partial class Game
    {
        public HostedConfiguration Hosted {get;set;}
        public AppController Controller=>app;
        public bool Ready=>app?.Session!=null&&!audioLoading;
        public Camera GameplayCamera=>cam;
        public ProxyCompositeView Compositor=>proxyComposite;
        bool hostedStarted;
        bool hostedLagback;
        readonly System.Collections.Generic.List<NativeHitMarker> hostedGraphMarkers=new System.Collections.Generic.List<NativeHitMarker>();
        public void RecordHostedGraph(double timeMs,double errorMs,int judge)
        {hostedGraphMarkers.Add(new NativeHitMarker{TimeMs=timeMs,ErrorMs=errorMs,Judge=judge});}
        public void PrepareHosted()=>StartHosted();
        bool HostedCapturesJudgement=>Hosted?.Native!=null&&!Hosted.Native.Stage.comboInGui;

        void StartHosted()
        {
            if(hostedStarted)return;hostedStarted=true;
            settings=Hosted.Settings;
            settings.Clamp();ApplySettings();
            app.ExternalResultFlow=true;
            app.Boot(Hosted.Song,Hosted.Difficulty);
            if(!app.StartPlay())throw new InvalidDataException(app.LastError);
            app.SetExternalSpeed(Hosted.InitialSpeed);
            lastState=app.State;
        }
        IEnumerator LoadHostedAudio()
        {
            audioClock.AudioDriven=false;
            track.AttachClip(Hosted.Clip);
            if(app.JacketCatalog!=null)foreach(string jacket in app.JacketCatalog.JacketPaths)yield return skin.PreloadJacket(jacket);
            while(AudioSettings.dspTime<Hosted.StartDsp)yield return null;
            track.SetVolume(settings.MusicVolume/100f);
            app.SetMusicDurationMs(track.LengthMs);
            audioClock.AudioDriven=true;track.SetSpeed((float)app.MusicSpeed);
            track.PlayFrom(app.NowMs);audioClock.Rebase(app.NowMs);app.SetPaused(false);audioLoading=false;
        }
        void UpdateHostedBeforeFrame()
        {
            if(Hosted==null)return;
            proxyComposite.NativeDifficulty=app.CurrentDifficulty;
            proxyComposite.NativeCamera=cam;
            proxyComposite.NativeStoryRoom=NativeEntryPolicy.StoryDialogue(app.Native.Entry);
            view.NativeStoryRoom=proxyComposite.NativeStoryRoom;
            view.NativeAlignmentOffset=3-7*Hosted.NoteAlignment;view.NativeSpawnThreshold=Hosted.SpawnThreshold;
            if(view.HitFx!=null)view.HitFx.Reduced=Hosted.ReducedParticles;
            hostedLagback=!audioLoading&&audioClock.AudioDriven&&app.IsRunning&&Hosted.LagbackThresholdMs>=35&&Time.unscaledDeltaTime*1000>=Hosted.LagbackThresholdMs&&app.JudgedCount<app.Session.NoteCount;
            if(hostedLagback){double now=app.NowMs;track.PlayFrom(now);audioClock.Rebase(now);}
            double targetAspect=16.0/9.0,aspect=(double)Screen.width/Screen.height;
            cam.rect=aspect>targetAspect?new Rect((float)((1-targetAspect/aspect)/2),0,(float)(targetAspect/aspect),1):new Rect(0,(float)((1-aspect/targetAspect)/2),1,(float)(aspect/targetAspect));
            if(app.Vsm?.ObjectName=="obj_stargazers_gimmick")backgroundParticles.SetDensity(Play.ModRead.At(app.Mods,app.Vsm,"uialpha",app.GimmickTimeMs,1)<=0?0:settings.BackgroundParticleDensity);
        }
        double HostedDeltaMs(double delta)=>hostedLagback?0:delta;
        public void SetHostedPaused(bool pause)
        {
            if(app?.Session==null)return;
            app.SetPaused(pause);
            if(pause)track.Stop();
            else {track.PlayFrom(app.NowMs);audioClock.Rebase(app.NowMs);}
        }
        public void StopHostedAudio(){StopAllCoroutines();track?.Stop();audioLoading=false;}
        public void SetHostedSpeed(double speed)=>app?.SetExternalSpeed(speed);
        public void SeekHosted(double timeMs)
        {app.JumpToSeconds(timeMs,false);}
        public void FreezeHostedForCapture(double timeMs)
        {SeekHosted(timeMs);audioClock.AudioDriven=false;track.Stop();}

        HudState AdaptHostedHud(HudState state)
        {
            if(Hosted?.Native==null)return state;
            var stage=Hosted.Native.Stage;
            // These native objects decide whether the HUD belongs to the
            // application surface; IC's custom charts retain their original rule.
            bool fade=stage.fadeInTrack||stage.uiAlphaFromCover1||app.Vsm.HasTrack("uialpha")||app.Vsm.ObjectName=="obj_stargazers_gimmick";
            if(!fade)state.UiAlpha=1;
            // o_combodisplay and o_judgement_ingame use fade_in_track,
            // independently of whether the chart animates ordinary UI alpha.
            // This applies before, during and after a countdown.
            state.ComboAlpha=stage.fadeInTrack?state.UiAlpha:1;
            state.PersistentTopNumber=true;
            state.GaugeFrame=Hosted.GaugeFrame;state.GaugeHealth=Hosted.GaugeHealth;state.StagePreview=Hosted.StagePreview;state.Mirror=Hosted.Mirror;
            state.SuppressJudgement=Hosted.JudgementStyle==0||Hosted.JudgementStyle==3;
            state.EscapeKey=Hosted.EscapeKey;state.JudgementGraph=Hosted.JudgementStyle==3;state.GraphErrorMs=Hosted.LastHitErrorMs;state.LegacyJudgements=Hosted.LegacyJudgements;
            hostedGraphMarkers.RemoveAll(hit=>app.JudgeTimeMs-hit.TimeMs>1167||hit.TimeMs>app.JudgeTimeMs);
            state.GraphMarkers=hostedGraphMarkers;
            if(state.Judge>=0)state.JudgeTexture=state.SuppressJudgement||state.JudgementGraph?null:skin.NativeTexture(Hosted.JudgementStyle==1?"sp_judgements_"+(state.Judge+1):"judge2_"+(state.Judge+1));
            state.EarlyLateAlpha=(float)Math.Max(0,Math.Min(1,3-(app.JudgeTimeMs-Hosted.EarlyLateTime)/1000));
            state.EarlyLateText=(Hosted.EarlyLateError<0?"-":"+")+Math.Floor(Math.Abs(Hosted.EarlyLateError)+1e-7)+" ms";
            state.EarlyLateEarly=Hosted.EarlyLateError<0;
            double ms=app.GimmickTimeMs;
            double countdown=Play.ModRead.At(app.Mods,app.Vsm,"df_countdown",ms,0);
            if(countdown>0)
            {
                state.TopText=countdown.ToString("F2",System.Globalization.CultureInfo.InvariantCulture);state.TopLabel="COUNTDOWN";state.JudgeTexture=null;
                state.HideTopNumber=false;
            }
            double cycle=Play.ModRead.At(app.Mods,app.Vsm,"sm_cyclecount",ms,0);
            if(app.Vsm.ObjectName=="obj_stopmotion_gimmick"&&cycle!=0)
            {state.TopText=Math.Round(cycle,MidpointRounding.AwayFromZero).ToString(System.Globalization.CultureInfo.InvariantCulture);state.TopLabel="CYCLE COUNT";state.JudgeTexture=null;}
            if(state.TopText==null&&!Hosted.ShowTopNumber)state.HideTopNumber=true;
            if(state.TopText!=null)state.SuppressJudgement=true;
            return state;
        }
        void DisposeHostedAssets()
        {hudWorld?.DisposeHosted();hud.DisposeHosted();skin?.DisposeHosted();}
    }
}

namespace InfinityCreatingPlayer.Audio
{
    public sealed partial class TrackPlayer
    {
        bool borrowedClip;
        public void AttachClip(AudioClip value)
        {Unload();clip=value;source.clip=value;borrowedClip=true;}
    }
}
