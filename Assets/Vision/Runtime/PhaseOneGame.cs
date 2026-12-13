using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame : MonoBehaviour
    {
        enum ScreenState { Title, Songs, Confirm, Loading, Intro, Playing, Paused, GaugeFailed, Finishing, Results, Options, Error, Boot, MainMenu, MainInfo, Shop, Preload, PhotoWarning, Soundscan }
        ScreenState state=ScreenState.Loading, optionsReturn=ScreenState.Songs;
        Catalog catalog;
        LocalProfile profile;
        int songIndex, chartIndex, bindLane=-1, loadTicket;
        bool autoplay, mirror,displayOptions,suppressHudFeedback,pauseClosing,contentReady,pausedDuringIntro;
        bool developerPerfectRun;
        int developerIntroTabs;
        double developerIntroTabUntil;
        double pauseOpenedTime,pauseClosingTime;
        string error="", saveWarning="";
        RhythmSession session;
        AudioSource music;
        AudioSource hitSound;
        AudioClip songClip;
        AudioClip hitClip;
        double startDsp, pausedTime, musicDuration, gameplayFrameTime;
        OriginalLaneFeedback laneFeedback=new OriginalLaneFeedback();
        NativeBackgroundRenderer nativeBackground;

        readonly Dictionary<string,Texture2D> art=new Dictionary<string,Texture2D>();
        readonly Key[] laneKeys = {Key.E,Key.F,Key.J,Key.I};
        readonly OriginalHitEffects hitEffects=new OriginalHitEffects(Environment.TickCount);
        readonly Texture2D[] squareParticleArt=new Texture2D[5], diamondParticleArt=new Texture2D[4];
        GUIStyle text, button;
        static readonly Color Cyan=new Color(.24f,.8f,1), Pink=new Color(1,.22f,.64f);
        SongData Song => catalog.songs[songIndex];
        ChartInfo Chart => Song.charts[chartIndex];
        string SongTitle => string.IsNullOrEmpty(Chart.title)?Song.title:Chart.title;
        string SongArtist => string.IsNullOrEmpty(Chart.artist)?Song.artist:Chart.artist;
        string SongBpm => string.IsNullOrEmpty(Chart.bpm)?Song.bpm:Chart.bpm;
        string AudioKey => string.IsNullOrEmpty(Chart.audioKey)?Song.key:Chart.audioKey;
        string JacketKey => string.IsNullOrEmpty(Chart.jacketKey)?Song.key:Chart.jacketKey;
        string Root => Path.Combine(Application.streamingAssetsPath,"Vivid");
        string RecordKey => "rules-v3/"+Song.key+"/"+Chart.difficulty+(Chart.noteMechanicsOnly?"/notes-only":"")+(mirror?"/mirror":"");
        double SongTime => WholeIcActive&&wholeIc.Controller?.Session!=null?wholeIc.Controller.NowMs/1000:IcSongTime();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(FindAnyObjectByType<PhaseOneGame>()!=null) return;
            new GameObject("void/eternity phase 02J").AddComponent<PhaseOneGame>();
        }
        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate=240;
            QualitySettings.vSyncCount=0;
            music=gameObject.AddComponent<AudioSource>();music.playOnAwake=false;music.spatialBlend=0;
            hitSound=gameObject.AddComponent<AudioSource>();hitSound.playOnAwake=false;hitSound.spatialBlend=0;
            transitionSound=gameObject.AddComponent<AudioSource>();transitionSound.playOnAwake=false;transitionSound.spatialBlend=0;
            if(Camera.main==null)
            {
                var camera=new GameObject("Vision Camera").AddComponent<Camera>();
                camera.tag="MainCamera";
            }
            Camera.main.clearFlags=CameraClearFlags.SolidColor;
            Camera.main.backgroundColor=Color.black;
            if(FindAnyObjectByType<AudioListener>()==null) Camera.main.gameObject.AddComponent<AudioListener>();
            try
            {
                hudFont=new HudBitmapFont(Path.Combine(Root,"Fonts"),"fnt_monacovs");
                state=ScreenState.Preload;
                StartCoroutine(new GuardedEnumerator(LoadStartupContent(),()=>true,Fail));
            }
            catch(Exception e) { Fail(e); }
        }
        bool RawDown(Key key)=>Keyboard.current!=null&&Keyboard.current[key].wasPressedThisFrame;
        bool Down(Key key)
        {
            if(profile!=null&&(key==Key.Enter||key==Key.Escape))
            {string binding=key==Key.Enter?profile.menuConfirm:profile.menuCancel;if(Enum.TryParse(binding,out Key mapped)&&Enum.IsDefined(typeof(Key),mapped)&&mapped!=Key.None)key=mapped;}
            return RawDown(key);
        }
        int PhysicalHeldMask()
        {
            int mask=0;
            for(int lane=0;lane<4;lane++)
                if(Keyboard.current!=null && Keyboard.current[laneKeys[lane]].isPressed)mask|=1<<lane;
            return ScanInputMask(mask);
        }
        void Update()
        {
            if(WholeIcActive)wholeIc.Hosted.Visible=WholeIcVisible;
            if(resultExitActive){UpdateResultExit();return;}
            if(UpdateStartup())return;
            if(UpdateNativeOptions())return;
            if(profile!=null)
            {
                Cursor.visible=!(profile.Option(56,1)!=0&&(state==ScreenState.Playing||state==ScreenState.Intro));
                if(state==ScreenState.Playing&&profile.Option(14)!=0&&Enum.TryParse(profile.restartKey,out Key restart)&&Enum.IsDefined(typeof(Key),restart)&&RawDown(restart)){Begin();return;}
            }
            UpdateSongMenu();
            if(UpdateDeveloperIntroShortcut())return;
            if(state==ScreenState.Options && bindLane>=0)
            {
                if(Down(Key.Escape)) {bindLane=-1;return;}
                if(Keyboard.current!=null)
                    foreach(var key in Keyboard.current.allKeys)
                        if(key.wasPressedThisFrame && key.keyCode!=Key.None)
                        {
                            if(key.keyCode==Key.Enter || key.keyCode==Key.Escape || key.keyCode==Key.F11) return;
                            for(int i=0;i<4;i++) if(i!=bindLane && laneKeys[i]==key.keyCode) return;
                            laneKeys[bindLane]=key.keyCode;profile.keys[bindLane]=key.keyCode.ToString();
                            bindLane=-1;Save();return;
                        }
                return;
            }
            if(Down(Key.F11)) UnityEngine.Screen.fullScreen=!UnityEngine.Screen.fullScreen;
            if(UpdateBootMenu())return;
            if(state==ScreenState.Shop){UpdateShop();return;}
            if(state==ScreenState.Soundscan){UpdateSoundscan();return;}
            if(state==ScreenState.Songs)
            {
                if(MenuPopupInput())return;
                NativeMenuShortcuts();if(menuPopup!=0)return;
                float wheel=Mouse.current==null?0:Mouse.current.scroll.ReadValue().y;
                if(Math.Abs(wheel)>.01f)ChangeSong(wheel<0?1:-1,false);
                if(Down(Key.LeftArrow)) ChangeChart(-1);
                if(Down(Key.RightArrow)) ChangeChart(1);
                if(Down(Key.Enter)) OpenSongConfirm();

                if(Down(Key.F1)){optionsReturn=ScreenState.Songs;state=ScreenState.Options;}
                if(Down(Key.Escape)){Save();StartMainTransition(ScreenState.MainMenu,-1);}
            }
            else if(state==ScreenState.Confirm)
            {
                if(Down(Key.UpArrow)){confirmRow=SongMenuLogic.Wrap(confirmRow-1,ConfirmOptionCount);confirmRepeat.Reset();}
                if(Down(Key.DownArrow)){confirmRow=SongMenuLogic.Wrap(confirmRow+1,ConfirmOptionCount);confirmRepeat.Reset();}
                int adjustment=confirmRow==3?confirmRepeat.Poll(KeyboardHeld(Key.RightArrow)?1:KeyboardHeld(Key.LeftArrow)?-1:0,Time.unscaledTimeAsDouble):Down(Key.RightArrow)?1:Down(Key.LeftArrow)?-1:0;
                if(adjustment!=0)AdjustConfirm(adjustment);
                if(Down(Key.F8))autoplay=!autoplay;
                for(int i=0;i<4;i++)if(Down(new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4}[i]))
                {if(!menuShatter && ChartAtMenuSlot(i)>=0)SelectMenuDifficulty(i);}
                if(Down(Key.Enter)){Save();Begin();}
                if(Down(Key.Escape)){Save();CloseSongConfirm();}
            }

            else if(state==ScreenState.Intro)
            {
                if(SongTransition.CanPauseOpening(AudioSettings.dspTime-introDsp))
                {state=ScreenState.Playing;if(Down(Key.Escape))Pause();}
            }
            else if(state==ScreenState.Playing)
            {
                if(UpdateWholeIcPlaying())return;
                if(Down(Key.Escape)) {Pause();return;}
                double time=SongTime+profile.offsetMs/1000;
                gameplayFrameTime=time;
                laneFeedback.SetHeldMask(PhysicalHeldMask(),time);
                int previousSounds=session.HitSoundEvents;
                // Physical key events are independent of IME text composition.
                // Resolve presses before expiry at the current frame boundary.
                if(!autoplay && Keyboard.current!=null)
                {
                    int presses=0,releases=0;
                    for(int lane=0;lane<4;lane++)
                    {
                        if(Down(laneKeys[lane])) presses|=1<<lane;
                        if(Keyboard.current[laneKeys[lane]].wasReleasedThisFrame) releases|=1<<lane;
                    }
                    session.InputFrame(ScanInputMask(presses),ScanInputMask(releases),time);
                }
                session.Tick(time,autoplay);
                if(gauge?.Failed==true){OpenNativeFailure();return;}
                AdvanceClearEffect(time);
                hitEffects.Prune(time);
                hudAnimation.Advance(time,session.Score,session.ExScore);
                if(session.HitSoundEvents>previousSounds) PlayHit();
                if(SongTime>=SongTransition.EndAt(musicDuration,session.EndTime,profile.offsetMs)) Finish();
            }
            else if(state==ScreenState.Paused)
            {
                laneFeedback.SetHeldMask(PhysicalHeldMask(),gameplayFrameTime);
                if(pauseClosing)
                {if(Time.unscaledTimeAsDouble-pauseClosingTime>=.25)ResumePlayback();}
                else if(Down(Key.Escape))Resume();
                else if(Down(Key.LeftArrow) || Down(Key.UpArrow))pauseIndex=(pauseIndex+2)%3;
                else if(Down(Key.RightArrow) || Down(Key.DownArrow))pauseIndex=(pauseIndex+1)%3;
                else if(Down(Key.Enter))ActivatePauseSelection();
            }
            else if(state==ScreenState.GaugeFailed)
            {if(Time.unscaledTimeAsDouble-failureOpened>=SongTransition.FailureHold)Finish();}
            else if(state==ScreenState.Finishing)
            {
                if(!lifeFailed)
                {
                    gameplayFrameTime=SongTime+profile.offsetMs/1000;
                    AdvanceClearEffect(gameplayFrameTime);
                    hitEffects.Prune(gameplayFrameTime);
                    hudAnimation.Advance(gameplayFrameTime,session.Score,session.ExScore);
                }
                if(AudioSettings.dspTime-finishDsp>=1){state=ScreenState.Results;OpenNativeResults();}
            }
            else if(state==ScreenState.Results)
            {
                UpdateNativeResults();
                if(Down(Key.Enter) || Down(Key.Escape)) StartResultExit();
                else if(Down(Key.R) && !soundscanFlow) Begin();
            }
            else if(state==ScreenState.Options && Down(Key.Escape)) {Save();state=optionsReturn;}
        }
        void ChangeSong(int step,bool wrap=true)
        {
            if(menuEntries.Count==0)return;
            int unwrapped=menuCursor+step;
            int next=wrap?SongMenuLogic.Wrap(unwrapped,menuEntries.Count):Math.Max(0,Math.Min(menuEntries.Count-1,unwrapped));
            // Rebase the visual scroll by the same whole-list offset. A single
            // boundary step must not animate through and load every intervening jacket.
            if(wrap && next!=unwrapped && next!=menuCursor)menuScroll+=next-unwrapped;
            SelectMenuEntry(next);MenuSound("sfx_songsel_cursor");
        }
        void ChangeChart(int step)
        {if(menuShatter)return;difficultySelection.Change(step,KeyboardHeld(Key.LeftShift)||KeyboardHeld(Key.RightShift));RebuildMenuEntries();MenuSound("sfx_songsel_diff");}
        void Begin()
        {
            StopWholeIcPlayback();
            if(!contentReady || nativeBackground==null)
            {Fail(new InvalidOperationException("Game content was not initialized. Restart after fixing the startup error."));return;}
            if(!soundscanFlow && !NativeLibrary.IsPlayable(profile,Song,Chart))
            {MenuSound("sfx_songsel_select");return;}
            developerPerfectRun=false;developerIntroTabs=0;developerIntroTabUntil=0;
            if(!StartSoundscanRun())return;
            menuAudio.Stop();menuAudio.loop=false;RequestMenuJacket();StartSongPreparation();transitionSound.Stop();StopPreview();openingVisible=false;clearEffect.Reset();
            int ticket=++loadTicket;state=ScreenState.Loading;
            StartCoroutine(new GuardedEnumerator(LoadSong(ticket),()=>ticket==loadTicket,Fail));
        }
        IEnumerator LoadHitSound()
        {
            using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.Combine(Root,"Audio","critical.ogg")).AbsoluteUri,AudioType.OGGVORBIS))
            {
                yield return request.SendWebRequest();
                if(request.result==UnityWebRequest.Result.Success) hitClip=DownloadHandlerAudioClip.GetContent(request);
            }
        }
        void PlayHit() {if(profile.noteSounds>0 && menuSounds.TryGetValue(NoteSoundName,out var clip))hitSound.PlayOneShot(clip,profile.NoteSoundVolume);}
        IEnumerator LoadTransitionSounds()
        {
            foreach(string name in new[]{"sfx_startsong_2024","sfx_songsel_beginsong"})
            {
                using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.Combine(Root,"Audio",name+".ogg")).AbsoluteUri,AudioType.OGGVORBIS))
                {
                    request.timeout=30;
                    yield return request.SendWebRequest();
                    if(request.result!=UnityWebRequest.Result.Success)throw new IOException(request.error);
                    var clip=DownloadHandlerAudioClip.GetContent(request);
                    if(name=="sfx_startsong_2024")entrySoundClip=clip;else exitSoundClip=clip;
                }
            }
        }
        IEnumerator LoadSong(int ticket)
        {
            music.Stop();
            double deadline=Time.realtimeSinceStartupAsDouble+30;
            while(preparedNotes==null || !preparedNotes.IsCompleted || preparedAudio!=AudioKey || !art.ContainsKey("song_"+JacketKey+"_0"))
            {
                if(ticket!=loadTicket)yield break;
                if(preparationError!=null)throw preparationError;
                if(preparedNotes?.IsFaulted==true)throw preparedNotes.Exception.GetBaseException();
                if(Time.realtimeSinceStartupAsDouble>=deadline)throw new TimeoutException("Song preparation timed out");
                yield return null;
            }
            if(preparedNotes.IsFaulted)throw preparedNotes.Exception.GetBaseException();
            var prepared=preparedNotes.Result;
            if(session!=null)session.Judged-=OnJudged;
            session=prepared.session;session.Judged+=OnJudged;gameplayNotes=prepared.drawing;
            icTimeline=prepared.timeline;icChart=prepared.chart;nativeBackground.Timeline=icTimeline;
            ResetResultStatistics();
            // A prepared session is consumed once. Retrying gets a fresh session,
            // while its streamed music clip can be reused.
            preparedIdentity="";preparedNotes=null;
            hitEffects.Clear();gauge=new DecryptionGauge(profile.gaugeMode);lifeFailed=false;resultsReady=false;
            leadIn=SongTransition.LeadIn(prepared.firstNote);
            hudAnimation=new HudAnimationState(session.TotalUnits,-leadIn+profile.offsetMs/1000);
            if(songClip!=null && songClip!=preparedClip)Destroy(songClip);songClip=preparedClip;
            music.clip=songClip;music.volume=profile.volume;musicDuration=songClip.length;
            gameplayFrameTime=-leadIn+profile.offsetMs/1000;
            nativeBackground.Reset(Artwork("song_"+JacketKey+"_0"),gameplayFrameTime,Environment.TickCount);
            introDsp=AudioSettings.dspTime;
            startDsp=introDsp+SongTransition.SwitchAt+leadIn;
            InitializeScanGameplay();
            StartWholeIcPlayback();
            laneFeedback=new OriginalLaneFeedback();
            openingVisible=true;state=ScreenState.Intro;
            if(entrySoundClip!=null)transitionSound.PlayOneShot(entrySoundClip,profile.SoundEffectVolume);
        }
        void Pause()
        {
            pausedDuringIntro=state==ScreenState.Intro;
            pausedTime=SongTime;
            gameplayFrameTime=pausedTime+profile.offsetMs/1000;
            pauseIndex=0;
            pauseClosing=false;pauseOpenedTime=Time.unscaledTimeAsDouble;
            if(pausedTime<0) music.Stop(); else music.Pause();
            transitionSound.Pause();
            if(WholeIcActive)wholeIc.SetHostedPaused(true);
            state=ScreenState.Paused;
        }
        void Resume()
        {
            if(pauseClosing)return;
            pauseClosing=true;pauseClosingTime=Time.unscaledTimeAsDouble;
        }
        void ResumePlayback()
        {
            if(WholeIcActive)
            {
                wholeIc.SetHostedPaused(false);transitionSound.UnPause();pauseClosing=false;
                state=pausedDuringIntro?ScreenState.Intro:ScreenState.Playing;return;
            }
            startDsp=AudioSettings.dspTime-pausedTime;
            ResumeScanClock(AudioSettings.dspTime,pausedTime);
            icBaseTime=icClockPosition=pausedTime;icClockReady=true;
            introDsp=startDsp-SongTransition.SwitchAt-leadIn;
            if(pausedTime<0) music.PlayScheduled(startDsp);else music.UnPause();
            transitionSound.UnPause();
            // Synchronize held keys after focus loss/pause; a released hold cannot stick forever.
            double time=pausedTime+profile.offsetMs/1000;
            int heldMask=PhysicalHeldMask();
            gameplayFrameTime=time;
            laneFeedback.SetHeldMask(heldMask,time);
            suppressHudFeedback=true;
            try
            {if(!autoplay)hitEffects.SynchronizeAfterPause(session,heldMask,time);else hitEffects.Clear();}
            finally {suppressHudFeedback=false;}
            pauseClosing=false;
            state=pausedDuringIntro?ScreenState.Intro:ScreenState.Playing;
        }
        void OnApplicationFocus(bool focused) {if(!focused && profile!=null&&profile.Option(15,1)!=0&&(state==ScreenState.Playing || state==ScreenState.Intro)) Pause();}
        void BackToSongs() {StopWholeIcPlayback();if(soundscanFlow){ReturnSoundscan();return;}RestoreConfirmFocus();menuAudio.Stop();menuAudio.loop=false;loadTicket++;music.Stop();transitionSound.Stop();music.pitch=1;openingVisible=false;clearEffect.Reset();if(shopSongFlow)OpenShop(true);else state=ScreenState.Songs;}
        void Finish()
        {
            if(WholeIcActive){wholeIc.SetHostedPaused(true);wholeIc.StopHostedAudio();}
            resultPreviousBest=profile.Find(RecordKey)?.score??0;ComputeLocalEarnings();
            music.Stop();openingVisible=false;finishDsp=AudioSettings.dspTime;state=ScreenState.Finishing;
            if(lifeFailed)MenuSound("sfx_songsel_beginsong");
            else if(exitSoundClip!=null)transitionSound.PlayOneShot(exitSoundClip,profile.SoundEffectVolume);
            if(developerPerfectRun){if(!soundscanFlow)Save();return;}
            if(autoplay) return;
            var record=profile.Find(RecordKey);
            if(record==null) {record=new BestRecord{key=RecordKey};profile.records.Add(record);}
            record.score=Math.Max(record.score,session.Score);
            record.maxCombo=Math.Max(record.maxCombo,session.MaxCombo);
            record.exScore=Math.Max(record.exScore,session.ExScore);
            record.exRatio=Math.Max(record.exRatio,session.TotalUnits==0?0:(double)session.ExScore/(session.TotalUnits*3));
            record.fullCombo|=!lifeFailed && session.FullCombo;record.allCritical|=!lifeFailed && session.AllCritical;
            Save();
        }
        void Save()
        {
            RememberSongMenuPosition();
            try {ProfileStore.Save(profile,profileSavePathOverride??ProfileStore.FilePath);saveWarning="";if(songMenuPositionProfile==profile)songMenuPositionDirty=false;}
            catch(Exception e) {saveWarning="Could not save profile: "+e.Message;Debug.LogWarning(saveWarning);}
        }
        void Fail(Exception e)
        {StopWholeIcPlayback();loadTicket++;music.Stop();transitionSound.Stop();openingVisible=false;clearEffect.Reset();error=e.Message;state=ScreenState.Error;Debug.LogException(e);}
        void OnJudged(JudgementFeedback hit)
        {
            RegisterResultJudgement(hit);
            if(developerPerfectRun)return;
            hitEffects.ParticlesEnabled=profile.hitParticles;
            hitEffects.Emit(hit);
            if(!suppressHudFeedback)hudAnimation?.Hit(hit,profile.earlyLateMode);
        }
        bool UpdateDeveloperIntroShortcut()
        {
            if(profile?.developerOptions!=true || state!=ScreenState.Intro || session==null)
            {developerIntroTabs=0;developerIntroTabUntil=0;return false;}
            if(Now>developerIntroTabUntil)developerIntroTabs=0;
            if(!Down(Key.Tab))return false;
            if(developerIntroTabs==0)developerIntroTabUntil=Now+1.5;
            if(++developerIntroTabs<3)return false;
            developerIntroTabs=0;developerIntroTabUntil=0;
            // F8 review runs normally skip the Boost debit. A developer clear
            // still pays the selected tickets before awarding normal rewards.
            if(soundscanFlow && !scanRunBoostPaid)
            {
                if(!ScanTransaction(()=>
                {
                    if(profile.soundscan.boostTickets<scanRunBoost)return false;
                    profile.soundscan.boostTickets-=scanRunBoost;return true;
                }))return false;
                scanRunBoostPaid=true;
            }
            developerPerfectRun=true;lifeFailed=false;
            if(WholeIcActive)CompleteWholeIcTheory();else session.Tick(session.EndTime+1,true);
            gameplayFrameTime=session.EndTime+1;
            Finish();
            transitionSound.Stop();hitSound.Stop();hitEffects.Clear();clearEffect.Reset();
            finishDsp=AudioSettings.dspTime-2;state=ScreenState.Results;OpenNativeResults();
            return true;
        }
        void OnApplicationQuit()=>PersistPendingSongMenuPosition();
        void OnDestroy()
        {
            StopWholeIcPlayback();
            if(session!=null) session.Judged-=OnJudged;
            icScene?.Dispose();DisposeIcSkins();PixelCanvas.Dispose();DisposeGameplayArt();resultsFont?.Dispose();resultLabelFont?.Dispose();foreach(var font in resultRatingFonts)font?.Dispose();
            if(resultBackdropTexture!=null)Destroy(resultBackdropTexture);
            if(resultScoreTexture!=null)Destroy(resultScoreTexture);
            DisposeSongMenu();DisposeSongPreparation();DisposeMenuJackets();DisposeBootMenu();DisposeShop();DisposeSoundscan();DisposeNativeOptions();Cursor.visible=true;
            nativeBackground?.Dispose();
            if(songClip!=null) Destroy(songClip);
            if(hitClip!=null) Destroy(hitClip);
            if(entrySoundClip!=null)Destroy(entrySoundClip);
            if(exitSoundClip!=null)Destroy(exitSoundClip);
            foreach(var texture in art.Values) Destroy(texture);
        }

        // Menus use 1280x720; gameplay sets its own absolute 320x180 transform.
        void OnGUI()
        {
            if(text==null)
            {
                text=new GUIStyle(GUI.skin.label){fontSize=24,alignment=TextAnchor.MiddleLeft};
                button=new GUIStyle(GUI.skin.button){fontSize=22,alignment=TextAnchor.MiddleCenter};
            }
            var previousMatrix=GUI.matrix;var previousColor=GUI.color;bool previousEnabled=GUI.enabled;
            GUI.depth=0;
            if(hudFont!=null)PixelCanvas.BeginFrame((int)state,WholeIcVisible);
            try
            {
                GUI.matrix=Matrix4x4.identity;GUI.color=Color.white;
                if(!WholeIcVisible)PixelCanvas.DrawTexture(new Rect(0,0,UnityEngine.Screen.width,UnityEngine.Screen.height),Texture2D.blackTexture);
                GUI.matrix=GuiViewport.Menus(UnityEngine.Screen.width,UnityEngine.Screen.height);
                if(resultExitActive)GUI.enabled=false;
                switch(state)
                {
                    case ScreenState.Preload: DrawStartupLoader();break;
                    case ScreenState.PhotoWarning: DrawPhotoWarning();break;
                    case ScreenState.Title: DrawTitle();break;
                    case ScreenState.Boot: DrawBootMenu();break;
                    case ScreenState.MainMenu: DrawMainMenu();break;
                    case ScreenState.MainInfo: DrawMainInfo();break;
                    case ScreenState.Shop: DrawShop();break;
                    case ScreenState.Soundscan: DrawSoundscan();break;
                    case ScreenState.Songs: DrawSongs();break;
                    case ScreenState.Confirm: DrawConfirm();break;
                    case ScreenState.Intro:
                        DrawOpeningUnderlay();
                        DrawOriginalOpening(AudioSettings.dspTime-introDsp);break;
                    case ScreenState.Playing: DrawPlay();DrawOpeningOverlay();break;
                    case ScreenState.Paused:
                        if(pausedDuringIntro)DrawOpeningUnderlay();else DrawPlay();
                        DrawOpeningOverlay();DrawPause();break;
                    case ScreenState.GaugeFailed: DrawPlay();DrawNativeFailure();break;
                    case ScreenState.Finishing: DrawPlay();if(lifeFailed)DrawNativeFailure();else DrawOriginalFinish(AudioSettings.dspTime-finishDsp);break;
                    case ScreenState.Results: DrawResults();DrawOriginalFinish(AudioSettings.dspTime-finishDsp);DrawNativeResultFlash();break;
                    case ScreenState.Options: DrawOptions();break;
                    case ScreenState.Loading:
                        if(contentReady){if(soundscanFlow)DrawSoundscan();else DrawNativeSongMenu(true);}break;
                    case ScreenState.Error:
                        Label(100,180,1080,60,"CONTENT LOAD ERROR",40,Pink);
                        Label(100,260,1080,200,error,22,Color.white);
                        if(contentReady && Button(100,520,300,60,"RETURN TO SONGS")) BackToSongs();
                        else if(!contentReady && Button(100,520,300,60,"QUIT"))Application.Quit();break;
                }
                if(!string.IsNullOrEmpty(saveWarning)) Label(20,670,1240,45,saveWarning,15,Pink);
                if(resultExitActive)DrawResultExit();
                DrawMainTransition();
            }
            finally {try{PixelCanvas.EndFrame();}finally{GUI.matrix=previousMatrix;GUI.color=previousColor;GUI.enabled=previousEnabled;}}
        }
        void Rect(float x,float y,float w,float h,Color color)
        {GUI.color=color;PixelCanvas.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;}
        void Label(float x,float y,float w,float h,string value,int size,Color color,TextAnchor alignment=TextAnchor.MiddleLeft)
        {text.fontSize=size;text.alignment=alignment;text.normal.textColor=color;PixelCanvas.Label(new Rect(x,y,w,h),value,text);}
        bool Button(float x,float y,float w,float h,string value)
        {
            var box=new Rect(x,y,w,h);bool pressed=GUI.Button(box,GUIContent.none,GUIStyle.none);
            Rect(x,y,w,h,new Color(.12f,.14f,.18f));Rect(x,y,w,4,Color.white);
            Label(x,y,w,h,value,button.fontSize,Color.white,TextAnchor.MiddleCenter);return pressed;
        }
        void Image(string name,float x,float y,float w,float h,float alpha=1)
        {
            var texture=Artwork(name);if(texture==null)return;
            GUI.color=new Color(1,1,1,alpha);PixelCanvas.DrawTexture(new Rect(x,y,w,h),texture,ScaleMode.StretchToFill);GUI.color=Color.white;
        }
        Texture2D Artwork(string name)
        {
            if(!name.StartsWith("song_",StringComparison.Ordinal))return art.TryGetValue(name,out var image)?image:null;
            if(art.TryGetValue(name,out var cached))
            {TouchJacket(name);return cached;}
            string path=Path.Combine(Root,"Art",name+".png");
            if(!File.Exists(path))throw new FileNotFoundException("Missing original jacket",path);
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            if(!texture.LoadImage(File.ReadAllBytes(path))){Destroy(texture);throw new InvalidDataException(path);}
            // Native Draw GUI enables filtering only for jackets wider than 100.
            // PixelCanvas still point-samples this texture in thumbnail commands.
            if(texture.width>100)texture.filterMode=FilterMode.Bilinear;
            CacheJacket(name,texture);
            return texture;
        }
        void Top(string title)
        {
            Rect(0,0,1280,9,Cyan);Label(35,25,1100,55,title,34,Color.white);
            Label(35,660,1210,40,"void/eternity   /   phase 02J   /   local reconstruction",17,new Color(.6f,.62f,.7f));
        }
        Color DifficultyColor => MenuColor(Chart.difficulty=="OPENING"?2227968:Chart.difficulty=="MIDDLE"?16746496:Chart.difficulty=="FINALE"?255:Chart.difficulty=="BACKSTAGE"?12459263:16711858);
        void DrawTitle()
        {
            DrawNativeTitle();
        }
        void DrawSongs(){DrawNativeSongMenu(false);}
        void DrawConfirm(){if(soundscanFlow)DrawSoundscan();else DrawNativeSongMenu(true);}
        void DrawPlay() {if(!WholeIcActive)DrawOriginalGameplay();}
        static Color JudgementColor(Judgement judgement,float alpha)
        {
            uint rgb=OriginalHitEffects.ColorRgb(judgement);
            return new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,alpha);
        }
        void DrawPause() {DrawOriginalPause();}
        void DrawResults(){DrawNativeResults();}
        void DrawOptions()=>DrawNativeOptions();
        void ToggleDeveloperOptions(){profile.developerOptions=!profile.developerOptions;Save();}
    }
}
