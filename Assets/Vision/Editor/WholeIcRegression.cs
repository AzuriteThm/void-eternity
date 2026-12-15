using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using IC=InfinityCreatingPlayer;

namespace VisionStarchasers.Editor
{
    [InitializeOnLoad] public static class WholeIcRegression
    {
        const string Key="VE.WholeIcRegression";
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly (string Song,double Time)[] Cases={
            ("stargazers",15),("stargazers",75.8),("stargazers",85),("stargazers",96.25),("stargazers",96.5),
            ("unraveling",45),("stopmotion",50),("rena",70),("shatter_16",85),("n7",50),
            ("astellion",45),("plaudite",45),("shatter_12",50),("shatter_9",50),("collab_7boss",50),
            ("marenol",2),("marenol",35),("marenol",41),("marenol",130),("collab_time",45),("pictured",45),
            ("marenol",1.8),("marenol",2.2),("marenol",2.5),
            ("lastwish",146.5),("lastwish",162.01),("lastwish",210.1),
            ("aleph",18.264),("apocalypse",110),("eo",207),("crimson",78),
            ("shatter_17",73),("shatter_11",3.1),("collab_time",115.28),("n7",51.8),("unraveling",59),
            ("collab_8boss2",128),("collab_8boss2",94.4),("collab_8boss2",124.4),
            ("collab_8boss2",124.6),("collab_8boss2",150.6),
            ("shatter_11",1),("shatter_11",3),("shatter_11",4),("shatter_11",50),("shatter_11",198.15),
            ("starcrashers",.5),("starcrashers",10),("starcrashers",13),("starcrashers",30),
            ("starcrashers",100),("starcrashers",145),("starcrashers",208),
            ("lastwish",1),("stopmotion",1),("eo",240),("plaudite",130),
            ("self",-1),("stopmotion",-1),("unraveling",-2),
            ("n7",6.8),("n7",7.05),("shatter_12",55.3),("shatter_12",57.6),("starcrashers",208.3),("starcrashers",211.4),
            ("stopmotion",-3),("unraveling",-3),("astellion",-3),("supernova",-3),("self",50),("n7",7.05)};
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation/WholeIC");
        static string phase,error;static int index;static double due,deadline;
        static LocalProfile original;static byte[] saved;static float oldTimeScale;
        static int pausedCount;static double pausedTime,pausedHealth;
        static bool openingCaptured,manualOnly,videoOnly;
        static string PausePrefix=>index==0?"":index+"-"+Cases[index].Song+"-";
        static readonly List<string> report=new List<string>();
        static object Get(object obj,string name)=>obj.GetType().GetField(name,Flags).GetValue(obj);
        static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,Flags).SetValue(obj,value);
        static object Call(object obj,string name,params object[] args)=>obj.GetType().GetMethod(name,Flags).Invoke(obj,args);
        static WholeIcRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"result.txt"));report.Clear();error=null;original=null;index=0;openingCaptured=false;manualOnly=videoOnly=false;
            saved=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            SessionState.SetBool(Key,true);phase="restart";deadline=EditorApplication.timeSinceStartup+900;
            EditorApplication.isPaused=false;Time.timeScale=1;
            Application.logMessageReceived+=Log;if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        public static void StartManual(){Start();index=56;openingCaptured=true;manualOnly=true;}
        public static void StartVideo(){Start();index=59;openingCaptured=true;videoOnly=true;}
        static void Log(string msg,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)error=msg+"\n"+stack;}
        static void Select(PhaseOneGame game)
        {
            Time.timeScale=1;Call(game,"StopWholeIcPlayback");var catalog=(Catalog)Get(game,"catalog");
            Set(game,"nativePlayEntry",index>=Cases.Length-6?IC.NativePlayEntry.Normal:IC.NativePlayEntry.Validation);
            int song=Array.FindIndex(catalog.songs,s=>s.key==Cases[index].Song);
            if(song<0)throw new Exception("Unknown fixture song: "+Cases[index].Song);
            var profile=(LocalProfile)Get(game,"profile");var selected=catalog.songs[song];
            profile.topNumberMode=Cases[index].Song=="collab_8boss2"?(Cases[index].Time==124.4?5:4):1;
            profile.judgementStyle=Cases[index].Song=="collab_8boss2"?3:2;
            if(Cases[index].Song=="shatter_11"){profile.topNumberMode=4;profile.showJudgementCounts=true;}
            string locked=NativeLibrary.LockHint(profile,selected,selected.charts[selected.charts.Length-1]);
            if(locked.Length>0)throw new Exception("Fixture song locked: "+Cases[index].Song+" "+locked);
            Set(game,"songIndex",song);Set(game,"chartIndex",catalog.songs[song].charts.Length-1);Set(game,"soundscanFlow",false);Set(game,"autoplay",true);Call(game,"Begin");phase="intro";
        }
        static void Finish(PhaseOneGame game)
        {
            Time.timeScale=oldTimeScale;Application.logMessageReceived-=Log;SessionState.EraseBool(Key);
            if(game!=null){Call(game,"StopWholeIcPlayback");if(original!=null){Set(game,"profile",original);Set(game,"profileSavePathOverride",null);}}
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Save(RenderTexture target,string path)
        {
            var old=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=target;image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void CheckDfTopRaster(string path)
        {
            var image=new Texture2D(2,2,TextureFormat.RGB24,false);
            try
            {
                image.LoadImage(File.ReadAllBytes(path));var pixels=image.GetPixels32();int colored=0;
                for(int y=5*image.height/180;y<20*image.height/180;y++)for(int x=130*image.width/320;x<190*image.width/320;x++)
                {
                    var p=pixels[(image.height-1-y)*image.width+x];
                    if(p.r>140&&p.b>100&&p.g<100)colored++;
                }
                if(colored<20)throw new Exception("DF top digits absent from the actual screen: "+path+" colored pixels="+colored);
                report.Add("DF top digits raster verified: "+colored+" pixels");
            }
            finally{UnityEngine.Object.DestroyImmediate(image);}
        }
        static void CheckManualBeam(PhaseOneGame game,IC.Game player)
        {
            var oldKeyboard=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>();bool autoplay=player.Controller.Autoplay;
            var held=(bool[])Get(player,"laneHeld");var pressed=(bool[])Get(player,"lanePressed");
            var layer=(IC.View.PressIndicatorLayer)Get(player,"pressIndicators");double now=player.Controller.VisualTimeMs;
            try
            {
                var update=typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null);
                InputSystem.EnableDevice(keyboard);update.Invoke(null,new object[]{InputUpdateType.Dynamic});keyboard.MakeCurrent();
                var keys=(Key[])Get(game,"laneKeys");InputState.Change(keyboard,new KeyboardState(keys[1]));keyboard.MakeCurrent();
                for(int lane=0;lane<4;lane++)player.Hosted.ReadLane(lane,held,pressed);
                if(!held[1])throw new Exception("Physical manual lane input did not reach IC: "+keys[1]+" deviceHeld="+keyboard[keys[1]].isPressed+" current="+(Keyboard.current==keyboard)+" mask="+typeof(PhaseOneGame).GetMethod("PhysicalHeldMask",Flags).Invoke(game,null)+" native="+string.Join(",",held));
                // The feedback consumer must also preserve an already sampled
                // key-down pulse when the held state has since been released.
                held[1]=false;pressed[1]=true;
                player.Controller.Autoplay=false;layer.Clear(now);Call(player,"UpdatePressIndicators");layer.Render(now+40);
                if(!layer.DebugState(1).Contains("enabled=True")||!layer.DebugState(1).Contains("sprite=True"))throw new Exception("Manual quick tap lost its lane feedback: "+layer.DebugState(1));
                report.Add("Manual input: physical held key reaches IC; a sampled key-down pulse still lights the correct lane after release; autoplay disabled");
            }
            finally
            {
                player.Controller.Autoplay=autoplay;Array.Clear(held,0,held.Length);Array.Clear(pressed,0,pressed.Length);layer.Clear(now);
                InputSystem.RemoveDevice(keyboard);if(oldKeyboard!=null)oldKeyboard.MakeCurrent();
            }
        }
        static void CheckPauseRaster()
        {
            var target=PixelCanvas.Surface;var old=RenderTexture.active;var pixel=new Texture2D(1,1,TextureFormat.RGBA32,false);
            try
            {
                RenderTexture.active=target;
                pixel.ReadPixels(new Rect(target.width/2,target.height-1-81*target.height/180,1,1),0,0);pixel.Apply();
                var actual=pixel.GetPixel(0,0);
                if(actual.r<.95f||actual.g<.95f||actual.b<.95f||actual.a<.99f)throw new Exception("Pause strip raster is not centered: "+actual);
            }
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(pixel);}
        }
        static void CheckPauseBackdrop()
        {
            var before=new Texture2D(2,2,TextureFormat.RGB24,false);var after=new Texture2D(2,2,TextureFormat.RGB24,false);
            try
            {
                before.LoadImage(File.ReadAllBytes(Path.Combine(Folder,index+"-"+Cases[index].Song+"-screen.png")));
                after.LoadImage(File.ReadAllBytes(Path.Combine(Folder,PausePrefix+"pause-screen.png")));
                if(before.width!=after.width||before.height!=after.height)throw new Exception("Pause changed the viewport size");
                var a=before.GetPixels32();var b=after.GetPixels32();int samples=0,matches=0;long source=0,dimmed=0;
                for(int y=0;y<before.height;y++)
                {
                    // Outside the central pause strip, compare actual backbuffer
                    // pixels against the frozen gameplay, not just the UI layer.
                    float nativeY=180f*y/before.height;if(nativeY>65&&nativeY<115)continue;
                    for(int x=0;x<before.width;x+=3)
                    {
                        int at=y*before.width+x;var p=a[at];var q=b[at];
                        void Channel(int original,int paused)
                        {if(original<64)return;samples++;source+=original;dimmed+=paused;if(Math.Abs(paused-original*.35)<=4)matches++;}
                        Channel(p.r,q.r);Channel(p.g,q.g);Channel(p.b,q.b);
                    }
                }
                double ratio=(double)dimmed/Math.Max(1,source);
                if(samples<1000||ratio<.30||ratio>.40||matches<samples*.85)
                    throw new Exception($"Pause backdrop disappeared or changed: samples={samples} brightness={ratio:F4} matched={(double)matches/Math.Max(1,samples):P2}");
                report.Add($"{Cases[index].Song}: frozen gameplay retained under pause; brightness={ratio:F4}, matching channels={(double)matches/samples:P2}");
            }
            finally{UnityEngine.Object.DestroyImmediate(before);UnityEngine.Object.DestroyImmediate(after);}
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;PhaseOneGame game=null;
            try
            {
                if(error!=null)throw new Exception(error);if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException(phase);
                if(phase=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;EditorApplication.EnterPlaymode();phase="ready";return;}
                if(!EditorApplication.isPlaying)return;
                // Unity's video decoder does not service Play/seek while the
                // Editor itself is paused. Keep chart time frozen, but let the
                // unscaled decoder produce the requested movie frame.
                if(index==59&&phase=="draw")EditorApplication.isPaused=false;
                else EditorApplication.Step();
                Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow window in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))window.Repaint();
                game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(game==null)return;
                File.WriteAllText(Path.Combine(Folder,"progress.txt"),phase+" "+index+" "+Get(game,"state")+" paused="+EditorApplication.isPaused+" scale="+Time.timeScale+" loaded="+Get(game,"startupCompleted")+"/"+Get(game,"startupTotal"));
                if(phase=="ready")
                {
                    if(!(bool)Get(game,"contentReady"))return;oldTimeScale=Time.timeScale;original=(LocalProfile)Get(game,"profile");
                    var profile=new LocalProfile{developerOptions=true,highestClass=13};Set(game,"profile",profile);Set(game,"profileSavePathOverride",Path.Combine(Folder,"fixture.json"));
                    profile.soundscan.scarletQuestProgress=4;
                    Call(game,"LoadNativePacks");Call(game,"RebuildMenuEntries");
                    foreach(var map in ((SoundscanCatalog)Get(game,"soundscanCatalog")).maps)profile.shopSoundscanProgress.Add(new ShopProgress{map=map.id,points=map.maxEp,gate=map.gates.Length,claimed=new List<int>()});
                    foreach(var product in ((ShopCatalog)Get(game,"shopCatalog")).products)profile.shopPurchases.Add(product.key);
                    Select(game);return;
                }
                var player=(IC.Game)Get(game,"wholeIc");
                if(phase=="intro")
                {
                    if(player==null||player.Controller?.Session==null)return;
                    if(index==0&&!openingCaptured){due=EditorApplication.timeSinceStartup+.35;phase="opening";return;}
                    player.Hosted.StartDsp=AudioSettings.dspTime;
                    if(!player.Ready)return;
                    double captureTime=Cases[index].Time*1000;
                    if(Cases[index].Time==-3)captureTime=50000;
                    if(Cases[index].Time==-1||Cases[index].Time==-2)
                    {
                        string channel=Cases[index].Time==-1?"storycheck2":"video";
                        var trigger=player.Controller.Vsm.Events.First(e=>e.Name==channel&&(channel!="video"||e.To>0));
                        captureTime=trigger.StartMs+(channel=="video"?5000:20);
                    }
                    Time.timeScale=0;player.FreezeHostedForCapture(captureTime);player.Hosted.Visible=true;
                    if(Cases[index].Time==-1)
                    {
                        if(!player.Controller.IsRunning)throw new Exception("A story-room callback paused ordinary free play");
                        report.Add("Free play ignores the dedicated story-room pause callback: "+Cases[index].Song);
                    }
                    var stateField=game.GetType().GetField("state",Flags);stateField.SetValue(game,Enum.Parse(stateField.FieldType,"Playing"));
                    Set(game,"openingVisible",false);due=EditorApplication.timeSinceStartup+.4;phase="draw";return;
                }
                if(phase=="opening"||phase=="opening-shot")
                {
                    Set(game,"introDsp",AudioSettings.dspTime-2.6);
                    if(EditorApplication.timeSinceStartup<due)return;
                    if(phase=="opening")
                    {
                        Save(PixelCanvas.Surface,Path.Combine(Folder,"opening-overlay.png"));ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"opening-screen.png"));
                        due=EditorApplication.timeSinceStartup+.3;phase="opening-shot";return;
                    }
                    openingCaptured=true;Set(game,"introDsp",AudioSettings.dspTime-SongTransition.SwitchAt);phase="intro";return;
                }
                if(phase=="draw")
                {
                    if(EditorApplication.timeSinceStartup<due)return;
                    if(Cases[index].Time==-2&&!((IC.View.NativeStageScene)Get(player,"nativeScene")).VideoPrepared)
                    {File.WriteAllText(Path.Combine(Folder,"video-progress.txt"),((IC.View.NativeStageScene)Get(player,"nativeScene")).VideoState);due=EditorApplication.timeSinceStartup+.2;return;}
                    string name=index+"-"+Cases[index].Song;
                    var timedScene=(IC.View.NativeStageScene)Get(player,"nativeScene");
                    if(index>=60)
                    {
                        var frame=timedScene.SampleTimedDialogue("Player");
                        if(index<Cases.Length-6)
                        {
                            double[] stamps={533,6933,55147,57507,208040,211290};
                            if(!frame.Visible||Math.Abs(frame.PageTimeMs-stamps[index-60])>.01||!player.Controller.IsRunning)throw new Exception("Timed dialogue page/clock differs from source: "+name+" time="+frame.PageTimeMs);
                            var before=frame;var previousKeyboard=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>();
                            try
                            {
                                keyboard.MakeCurrent();InputState.Change(keyboard,new KeyboardState(UnityEngine.InputSystem.Key.Enter,UnityEngine.InputSystem.Key.Space));
                                Call(player,"Update");frame=timedScene.SampleTimedDialogue("Player");
                                if(frame.PageTimeMs!=before.PageTimeMs||frame.VisibleText!=before.VisibleText||!player.Controller.IsRunning)throw new Exception("Confirm keys advanced or paused timed dialogue");
                            }
                            finally{InputSystem.RemoveDevice(keyboard);if(previousKeyboard!=null&&previousKeyboard.added)previousKeyboard.MakeCurrent();}
                            report.Add("Timed dialogue: source timestamp="+frame.PageTimeMs+"; confirm/space cannot advance page; chart remains running; textbox Y="+frame.BoxY+" covers only its own region");
                        }
                        else
                        {
                            if(frame.Visible)throw new Exception("Story dialogue leaked into ordinary free play: "+name);
                            bool disabled=IC.NativeEntryPolicy.LoadVsm(Cases[index].Song,IC.NativePlayEntry.Normal)==false;
                            if(disabled&&(player.Controller.Vsm.ObjectName!="obj_base_gimmick"||player.Controller.Vsm.Events.Count!=0||player.Controller.Vsm.PerFrameEvents.Count!=0))throw new Exception("Suppressed VSM still executes in ordinary free play");
                            if((Cases[index].Song=="self"||Cases[index].Song=="stopmotion")&&player.Compositor.NativeAppliedFilters.Any(f=>f.StartsWith("sh_OLDTV")))throw new Exception("Story-room television leaked into ordinary play");
                            report.Add("Normal entry: "+Cases[index].Song+" VSM="+!disabled+"; no timed dialogue or story-room television");
                        }
                    }
                    // Capture the actual source camera, including world HUD and
                    // effects. A separate screenshot verifies OnGUI composition.
                    var camera=player.GameplayCamera;var target=camera.targetTexture;bool temporary=target==null;
                    if(temporary){target=new RenderTexture(1280,720,24);target.Create();camera.targetTexture=target;}
                    camera.Render();Save(target,Path.Combine(Folder,name+"-camera.png"));
                    if(temporary){camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);}
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder,name+"-screen.png"));
                    report.Add(name+" IC="+player.Controller.NowMs+"ms units="+player.Controller.Session.NoteCount+" proxy="+player.Compositor.Active+" oldScene="+(Get(game,"icScene")!=null));
                    var native=player.Compositor.NativeAppliedFilters;
                    if(native.Count>0)report.Add(name+" native="+string.Join(",",native.Distinct()));
                    if(index>=24&&index<=45)
                    {
                        string expected=Cases[index].Song=="lastwish"?index==26?"_filter_underwater_shader":"_filter_old_film_shader":Cases[index].Song=="apocalypse"?"_filter_old_film_shader":Cases[index].Song=="crimson"?"_filter_posterise_shader":Cases[index].Song=="n7"?"_filter_edgedetect_shader":null;
                        if(native.Count==0||expected!=null&&!native.Any(p=>p.StartsWith(expected,StringComparison.Ordinal)))throw new Exception("Native filter not drawn: "+name+" expected "+expected+"; actual "+string.Join(",",native));
                    }
                    if(Cases[index].Song=="rena"||Cases[index].Song=="collab_8boss2")
                    {
                        var hud=(IC.View.HudState)typeof(IC.Game).GetMethod("BuildHud",Flags).Invoke(player,null);
                        if(hud.ComboAlpha<.99f||hud.HideCombo||hud.HideTopNumber)throw new Exception("DF top display hidden with ordinary UI: "+name+" text="+hud.TopText+" alpha="+hud.ComboAlpha);
                        bool countdown=Cases[index].Song=="rena"||Cases[index].Time==128;
                        if(countdown?(hud.TopLabel!="COUNTDOWN"||string.IsNullOrEmpty(hud.TopText)):(hud.TopText!=null||!string.IsNullOrEmpty(hud.TopLabel)))throw new Exception("Incorrect DF top display phase: "+name);
                        string number=hud.TopText??IC.View.HudView.ComboDisplayText(hud.ComboDisplay,hud.Combo,hud.Score,hud.GameScore,hud.MinusScore,hud.Accuracy,hud.XAccuracy);
                        report.Add("DF top display="+number+" "+hud.TopLabel+"; UI alpha="+hud.UiAlpha+"; combo alpha="+hud.ComboAlpha+"; mode="+hud.ComboDisplay+"; graph="+hud.JudgementGraph);
                        if(Cases[index].Song=="collab_8boss2"&&hud.UiAlpha>.001f)throw new Exception("DF fixture missed the hidden ordinary UI section");
                    }
                    if(Cases[index].Song=="shatter_11")
                    {
                        var hud=(IC.View.HudState)typeof(IC.Game).GetMethod("BuildHud",Flags).Invoke(player,null);
                        float expected=Cases[index].Time<=2.4?1:Cases[index].Time>=3.6?0:(float)((3.6-Cases[index].Time)/1.2);
                        if(Math.Abs(hud.UiAlpha-expected)>.002f||hud.ComboAlpha<.99f||hud.HideCombo||hud.HideTopNumber)throw new Exception("Underscore cover/Combo visibility differs from source: "+name+" UI="+hud.UiAlpha+" expected="+expected+" combo="+hud.ComboAlpha);
                        var world=Get(player,"hudWorld");var pool=(List<SpriteRenderer>)Get(world,"pool");
                        var visible=pool.Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&r.sprite!=null&&r.color.a>.001f).ToArray();
                        var skin=(IC.View.SkinProvider)Get(player,"skin");var ap=skin.FcBadge(2);
                        if(expected==0&&visible.Any(r=>r.sprite.texture!=ap))throw new Exception("Ordinary HUD or clipped judgement counters survived the underscore cover: "+string.Join(",",visible.Select(r=>r.sprite.texture.name)));
                        if(expected==1&&visible.Length<10)throw new Exception("Underscore HUD was hidden before the cover animation");
                        report.Add("Underscore cover visibility: UI="+hud.UiAlpha+" Combo="+hud.ComboAlpha+" world HUD draws="+visible.Length+"; only AP badge remains after fade");
                    }
                    if(player.Controller.CmpfScripts.Errors.Count>0)throw new Exception("MPF script error in "+name+": "+string.Join("; ",player.Controller.CmpfScripts.Errors));
                    if(Cases[index].Song=="starcrashers")
                    {
                        var scene=(IC.View.NativeStageScene)Get(player,"nativeScene");
                        int expected=player.Controller.Vsm.Events.Count(e=>e.Name=="spawn_star_mask"&&e.StartMs<=Cases[index].Time*1000&&e.StartMs>Cases[index].Time*1000-3000)*2;
                        if(scene.ActiveIntroStars!=expected)throw new Exception("Native STARCRASHERS opening callback emissions missing: "+scene.ActiveIntroStars+" / "+expected);
                        if(Cases[index].Time==13&&scene.ActiveMovingStars==0)throw new Exception("Native STARCRASHERS continuous spawner missing");
                        report.Add("STARCRASHERS: paired mask stars="+scene.ActiveIntroStars+"; moving stars="+scene.ActiveMovingStars+"; scene layers="+scene.DrawnLayers);
                    }
                    if(player.Controller.Session.Autoplay&&(player.Hosted.LastHitErrorMs!=0||!double.IsNegativeInfinity(player.Hosted.EarlyLateTime)))
                        throw new Exception("Autoplay frame delay leaked into the timing graph or early/late display: "+name);
                    for(int m=0;m<player.Controller.CmpfHost.Messages.Count;m++)
                        if(player.Controller.CmpfHost.Messages[m].Text.StartsWith("script ",StringComparison.Ordinal))throw new Exception("MPF script error in "+name+": "+player.Controller.CmpfHost.Messages[m].Text);
                    if(Cases[index].Song=="marenol")
                    {
                        var material=(Material)typeof(IC.View.ProxyCompositeView).GetField("postProcessMaterial",Flags).GetValue(player.Compositor);
                        if(!player.Compositor.Active||material?.shader.name!="InfinityCreatingPlayer/Marenol")throw new Exception("MARENOL final-surface filter is not active");
                        foreach(var message in ShaderUtil.GetShaderMessages(material.shader))if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)throw new Exception(message.message);
                        var noise=material.GetTexture("_NoiseTex");
                        if(noise==null||noise.name!="marenol_noise_page"||noise.width!=4096||noise.height!=4096)throw new Exception("MARENOL is sampling a cropped sprite instead of the original texture page");
                        var output=(RenderTexture)typeof(IC.View.ProxyCompositeView).GetField("postProcessed",Flags).GetValue(player.Compositor);
                        if(output==null||output.height<Screen.height-1&&Screen.width*9==Screen.height*16||output.width<=320||output.height<=180)
                            throw new Exception("MARENOL distortion output is reduced to logical pixels");
                        report.Add($"MARENOL filter framebuffer {output.width}x{output.height}; display {Screen.width}x{Screen.height}");
                        report.Add($"MARENOL noise={noise.name} {noise.width}x{noise.height}; glitch={player.Compositor.PostProcess.Glitch}; offset={player.Compositor.PostProcess.GlitchOffset}");
                    }
                    if(Cases[index].Song=="marenol"&&Cases[index].Time==35)
                    {
                        if(!player.Controller.Mods.TryRead("twx1",out double twist)||Math.Abs(twist)<1e-6)throw new Exception("MARENOL spinDizzy callback is not executing");
                        report.Add("MARENOL native spinDizzy modifies the twist track without a missing-script message");
                    }
                    if(Get(game,"icScene")!=null)throw new Exception("Legacy split renderer is still active");
                    if(player.Controller.Session.NoteCount!=((RhythmSession)Get(game,"session")).TotalUnits)throw new Exception("Scoring units changed");
                    if(index==3||index==4)
                    {
                        var renderers=player.GetComponentsInChildren<SpriteRenderer>().Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&r.color.a>.9f&&r.sprite!=null).ToArray();
                        if(!renderers.Any(r=>r.sprite.texture.name.StartsWith("sp_note_bumper_timing_stargazers"))||!renderers.Any(r=>r.sprite.texture.name.StartsWith("sp_note_hold_normal")))throw new Exception("Mixed old/new Stargazers skins missing");
                        if(renderers.Any(r=>r.sprite.texture.name=="sp_hud_overlay"))throw new Exception("Stargazers HUD failed to fade");
                        report.Add("Verified mixed new timing bumpers + old hold bodies, faded HUD at "+Cases[index].Time);
                    }
                    if(index==0||index==15)
                    {
                        // Let the pre-pause screenshot finish before changing state.
                        due=EditorApplication.timeSinceStartup+.3;phase="pause-before";return;
                    }
                    File.WriteAllLines(Path.Combine(Folder,"frames.txt"),report);due=EditorApplication.timeSinceStartup+.3;phase="advance";return;
                }
                if(phase=="pause-before")
                {
                    if(EditorApplication.timeSinceStartup<due)return;
                    Call(game,"Pause");pausedTime=player.Controller.NowMs;pausedCount=player.Controller.JudgedCount;
                    pausedHealth=((DecryptionGauge)Get(game,"gauge")).Health;due=EditorApplication.timeSinceStartup+.7;phase="paused";return;
                }
                if(phase=="paused")
                {
                    if(EditorApplication.timeSinceStartup<due)return;
                    if(player.Controller.NowMs!=pausedTime||player.Controller.JudgedCount!=pausedCount||((DecryptionGauge)Get(game,"gauge")).Health!=pausedHealth)throw new Exception("Paused IC replayed time or judgements");
                    if(!Camera.allCameras.Any(c=>c.enabled&&c.targetTexture==null))throw new Exception("No camera presents to the backbuffer");
                    CheckPauseRaster();
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder,PausePrefix+"pause-screen.png"));
                    Save(PixelCanvas.Surface,Path.Combine(Folder,PausePrefix+"pause-overlay.png"));
                    var pauseArt=((Dictionary<string,Texture2D[]>)Get(game,"gameplayFrames"))["sp_2024pause_menu"][0];
                    var quads=PixelCanvas.RecordedQuads;var cursor=quads.FirstOrDefault(q=>q.texture==pauseArt);
                    // Assert against the actual submitted native rectangles.
                    if(cursor.texture==null||cursor.a.x<0||cursor.a.x>100||cursor.a.y<60||cursor.a.y>100)throw new Exception("Pause UI moved to a corner");
                    report.Add("Paused IC clock, counts and gauge remain unchanged; backbuffer camera remains active; centered pause GPU pixel verified");
                    due=EditorApplication.timeSinceStartup+.3;phase="pause-shot";return;
                }
                if(phase=="pause-shot")
                {
                    if(EditorApplication.timeSinceStartup<due)return;
                    CheckPauseBackdrop();
                    Call(game,"ResumePlayback");player.FreezeHostedForCapture(Cases[index].Time*1000);
                    due=EditorApplication.timeSinceStartup+.1;phase="advance";return;
                }
                if(phase=="advance")
                {
                    if(EditorApplication.timeSinceStartup<due)return;
                    if(index==Cases.Length-1||manualOnly)CheckManualBeam(game,player);
                    if(Cases[index].Song=="collab_8boss2"||Cases[index].Song=="shatter_11")CheckDfTopRaster(Path.Combine(Folder,index+"-"+Cases[index].Song+"-screen.png"));
                    if(!manualOnly&&!videoOnly&&++index<Cases.Length){Select(game);return;}
                    var after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                    if(saved==null?after!=null:after==null||!saved.SequenceEqual(after))throw new Exception("Player save changed");
                    File.WriteAllText(Path.Combine(Folder,"result.txt"),(manualOnly?"PASS manual input production path: 1 capture":videoOnly?"PASS native video: 1 capture":"PASS complete IC production path: "+Cases.Length+" captures")+"; no old renderer; scoring counts and player save unchanged.\n"+string.Join("\n",report));Finish(game);
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"result.txt"),"FAIL "+phase+" "+e.GetBaseException());Finish(game);}
        }
    }
}
