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
    [InitializeOnLoad] public static class NativeOptionsRegression
    {
        const string Key="VE.NativeOptionsRegression";
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation/Options");
        static string stage,error;static double due,deadline;
        static LocalProfile original;static byte[] playerBefore;static int oldFps,oldVsync;
        static InputSettings.BackgroundBehavior oldBackground;
        static readonly List<string> checks=new List<string>();
        static object Get(object g,string name)=>g.GetType().GetField(name,Flags).GetValue(g);
        static void Set(object g,string name,object value)=>g.GetType().GetField(name,Flags).SetValue(g,value);
        static object Call(object g,string name,params object[] args)=>g.GetType().GetMethod(name,Flags).Invoke(g,args);
        static LocalProfile Profile(PhaseOneGame g)=>(LocalProfile)Get(g,"profile");
        static string State(PhaseOneGame g)=>Get(g,"state").ToString();
        static void State(PhaseOneGame g,string value){var f=g.GetType().GetField("state",Flags);f.SetValue(g,Enum.Parse(f.FieldType,value));}
        static void Check(bool pass,string text){if(!pass)throw new Exception(text);checks.Add(text);}
        static NativeOptionsRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"result.txt"));File.Delete(Path.Combine(Folder,"input-trace.txt"));checks.Clear();error=null;original=null;
            playerBefore=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            oldFps=Application.targetFrameRate;oldVsync=QualitySettings.vSyncCount;
            oldBackground=InputSystem.settings.backgroundBehavior;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            stage="restart";deadline=EditorApplication.timeSinceStartup+180;SessionState.SetBool(Key,true);
            Application.logMessageReceived+=Log;EditorApplication.isPaused=false;Time.timeScale=1;
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Log(string msg,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)error=msg+"\n"+trace;}
        static void End(PhaseOneGame g)
        {
            Application.logMessageReceived-=Log;SessionState.EraseBool(Key);
            if(g!=null){Call(g,"StopWholeIcPlayback");Call(g,"LeaveOptionsPanel");if(original!=null){Set(g,"profile",original);Set(g,"profileSavePathOverride",null);}}
            Application.targetFrameRate=oldFps;QualitySettings.vSyncCount=oldVsync;Time.timeScale=1;
            InputSystem.settings.backgroundBehavior=oldBackground;
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Next(string value,double delay=.15){stage=value;due=EditorApplication.timeSinceStartup+delay;}
        static void InputUpdate()=>typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        static void Press(PhaseOneGame g,params UnityEngine.InputSystem.Key[] keys)
        {
            var old=Keyboard.current;var device=InputSystem.AddDevice<Keyboard>();bool injected=false;
            Action inject=()=>
            {
                if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
                injected=true;
                device.MakeCurrent();foreach(var key in keys){bool prime=device[key].wasPressedThisFrame;}
                InputState.Change(device,new KeyboardState(keys),InputUpdateType.Dynamic);
                int before=(int)Get(g,"optionsTab");bool pressed=device[keys[0]].wasPressedThisFrame;Call(g,"Update");
                File.AppendAllText(Path.Combine(Folder,"input-trace.txt"),string.Join("+",keys)+" edge="+pressed+" value="+device[keys[0]].ReadValue()+" enabled="+device.enabled+" update="+InputState.currentUpdateType+" tab="+before+"->"+Get(g,"optionsTab")+" panel="+Get(g,"optionsPanel")+"\n");
            };
            try
            {
                InputSystem.EnableDevice(device);InputUpdate();InputSystem.onAfterUpdate+=inject;InputUpdate();
                if(!injected)throw new Exception("Dynamic input update did not execute while editor paused="+EditorApplication.isPaused);
            }
            finally{InputSystem.onAfterUpdate-=inject;InputSystem.QueueStateEvent(device,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(device);if(old!=null)old.MakeCurrent();((HeldRepeat)Get(g,"optionsRepeat")).Reset();}
        }
        static void Select(PhaseOneGame g,int tab,int id)
        {
            var catalog=(SystemOptionCatalog)Get(g,"systemOptionCatalog");
            Set(g,"optionsTab",tab);Set(g,"optionsCursor",Array.IndexOf(catalog.categories[tab].options,id));
            Set(g,"optionsMoveEpoch",Time.unscaledTimeAsDouble-2);Call(g,"Update");
        }
        static void Capture(string name)
        {
            var surface=PixelCanvas.Surface;var old=RenderTexture.active;var image=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=surface;image.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static Color Pixel(int x,int y)
        {
            var rt=PixelCanvas.Surface;var old=RenderTexture.active;var tex=new Texture2D(1,1,TextureFormat.RGBA32,false);int scale=rt.width/320;
            try{RenderTexture.active=rt;tex.ReadPixels(new Rect(x*scale,rt.height-1-y*scale,1,1),0,0);tex.Apply();return tex.GetPixel(0,0);}
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(tex);}
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;PhaseOneGame g=null;
            try
            {
                if(error!=null)throw new Exception(error);if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException(stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;EditorApplication.EnterPlaymode();stage="ready";return;}
                if(!EditorApplication.isPlaying)return;
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                if(stage=="ready")EditorApplication.Step();else EditorApplication.isPaused=false;
                Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow w in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))w.Repaint();
                g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null)return;
                if(State(g)=="Error")throw new Exception((string)Get(g,"error"));
                File.WriteAllText(Path.Combine(Folder,"progress.txt"),stage+" / "+State(g));
                if(stage=="ready")
                {
                    if(!(bool)Get(g,"contentReady")||!(bool)Get(g,"bootAudioReady"))return;
                    original=Profile(g);var p=new LocalProfile();((SystemOptionCatalog)Get(g,"systemOptionCatalog")).Initialize(p);
                    foreach(var item in ((ShopCatalog)Get(g,"shopCatalog")).products)p.shopPurchases.Add(item.key);
                    Set(g,"profile",p);Set(g,"profileSavePathOverride",Path.Combine(Folder,"fixture.json"));Set(g,"mainTransition",false);
                    var f=g.GetType().GetField("optionsReturn",Flags);f.SetValue(g,Enum.Parse(f.FieldType,"MainMenu"));
                    State(g,"Options");Set(g,"optionsActive",false);Call(g,"SetOption",0,6d);Call(g,"SetOption",1,1d);Call(g,"Update");Next("video",.8);return;
                }
                if(EditorApplication.timeSinceStartup<due)return;
                var profile=Profile(g);var data=(SystemOptionCatalog)Get(g,"systemOptionCatalog");
                if(stage=="video")
                {
                    Capture("01-video-performance");ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"01-video-screen.png"));
                    Check(data.categories.Select(c=>c.title).SequenceEqual(new[]{"Video / Performance","Audio","Gameplay","Accessibility","Save Data / Other"}),"All five native categories retain source order");
                    Check(data.options.Length==59&&data.categories[3].options.Last()==58,"Developer Mode is the last Accessibility row");
                    Check(Pixel(61,21).r>.98f&&Pixel(61,45).r>.98f&&Pixel(62,40).r<.02f&&Pixel(62,79).r>.98f&&Pixel(100,92).r<.02f,"Actual GPU frame preserves inset border, list clip and selected white/black bars");
                    foreach(int tab in Enumerable.Range(0,5)){Check((int)Get(g,"optionsTab")==tab,"E switches to category "+tab);Press(g,UnityEngine.InputSystem.Key.E);}
                    Check((int)Get(g,"optionsTab")==0,"Category navigation wraps");Press(g,UnityEngine.InputSystem.Key.W);Check((int)Get(g,"optionsTab")==4,"W navigates to previous category");
                    Select(g,1,5);Next("audio-shot",.8);return;
                }
                if(stage=="audio-shot")
                {Capture("02-audio");Select(g,2,4);Next("gameplay-shot",.8);return;}
                if(stage=="gameplay-shot")
                {Capture("03-gameplay");Select(g,4,41);Next("save-shot",.8);return;}
                if(stage=="save-shot")
                {Capture("04-save-other");Select(g,3,58);Next("access",.8);return;
                }
                if(stage=="access")
                {
                    Capture("02-accessibility-developer");Press(g,UnityEngine.InputSystem.Key.RightArrow);
                    Check(profile.developerOptions&&JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Path.Combine(Folder,"fixture.json"))).developerOptions,"Developer toggle uses existing persisted shortcut policy");
                    Select(g,2,4);float speed=profile.speed;Press(g,UnityEngine.InputSystem.Key.RightArrow);Check(Math.Abs(profile.speed-speed-1)<.001,"Default scroll speed step is 1");
                    Press(g,UnityEngine.InputSystem.Key.LeftShift,UnityEngine.InputSystem.Key.RightArrow);Check(Math.Abs(profile.speed-speed-1.1)<.001,"Shift uses native fine speed step 0.1");
                    foreach(var item in new[]{(5,21d),(6,32d),(7,43d),(19,54d)})Call(g,"SetOption",item.Item1,item.Item2);
                    Check(Math.Abs(profile.volume-.21)<.001&&Math.Abs(profile.BgmVolume-.32)<.001&&Math.Abs(profile.SoundEffectVolume-.43)<.001&&Math.Abs(profile.NoteSoundVolume-.54)<.001,"Music, BGM, SE and note sound volumes are independent");
                    Call(g,"SetOption",2,5d);Call(g,"SetOption",52,1d);Check(Application.targetFrameRate==144&&QualitySettings.vSyncCount==1,"FPS and VSync options reach Unity");Call(g,"SetOption",52,0d);
                    foreach(var item in new[]{(11,12d),(12,-5d),(13,20d),(23,1d),(26,3d),(40,1d),(55,1d)})Call(g,"SetOption",item.Item1,item.Item2);
                    Check(profile.offsetMs==-12&&profile.visualOffsetMs==-5,"Native offset signs map to existing profiles without inversion");
                    Call(g,"OpenOptionAction",29);Next("keyboard");return;
                }
                if(stage=="keyboard")
                {
                    Capture("05-keyboard");Press(g,UnityEngine.InputSystem.Key.Enter);Press(g,UnityEngine.InputSystem.Key.U);
                    Check(profile.keys[0]=="U","Keyboard page captures physical lane key");
                    Press(g,UnityEngine.InputSystem.Key.DownArrow);Press(g,UnityEngine.InputSystem.Key.Enter);Press(g,UnityEngine.InputSystem.Key.U);
                    Check((int)Get(g,"optionsBinding")==1&&profile.keys[1]=="F","Duplicate lane binding is rejected");Press(g,UnityEngine.InputSystem.Key.Escape);
                    Press(g,UnityEngine.InputSystem.Key.LeftCtrl);Check(profile.keys.SequenceEqual(DefaultBindings.CreateKeys()),"CTRL restores the agreed E/F/J/I bindings");
                    Press(g,UnityEngine.InputSystem.Key.Escape);Call(g,"OpenOptionAction",10);Next("calibration");return;
                }
                if(stage=="calibration")
                {
                    Capture("04-calibration");Press(g,UnityEngine.InputSystem.Key.Enter);
                    var cal=(IC.Play.CalibrationSession)Get(g,"optionCalibration");Check(cal.Current==IC.Play.CalibrationSession.Phase.Timing,"Calibration enters the original fourth-beat audio phase");
                    Check(cal.Press(cal.TargetTime(cal.StartMs)+27),"Calibration accepts a fourth-beat sample");Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(cal.Current==IC.Play.CalibrationSession.Phase.Visual,"Calibration advances to the visual phase");
                    Check(cal.Press(cal.TargetTime(cal.StartMs)-13),"Visual phase accepts a timing sample");Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(profile.offsetMs==-27&&profile.visualOffsetMs==-13&&(string)Get(g,"optionsPanel")=="","Calibration commits both measured offsets");
                    Call(g,"OpenOptionAction",41);Press(g,UnityEngine.InputSystem.Key.Enter);
                    var backups=(string[])Get(g,"optionBackupFiles");Check(backups.Length>0,"Backup page creates a real isolated profile backup");
                    profile.points=123;Press(g,UnityEngine.InputSystem.Key.DownArrow);Press(g,UnityEngine.InputSystem.Key.Enter);Check(profile.points==123&&(string)Get(g,"optionConfirm")=="restore","Restore waits for explicit confirmation");
                    Press(g,UnityEngine.InputSystem.Key.Enter);profile=Profile(g);Check(profile.points==0,"Confirmed restore reloads actual backup bytes");
                    Next("backups-shot");return;
                }
                if(stage=="backups-shot")
                {
                    Capture("07-backups");Press(g,UnityEngine.InputSystem.Key.Escape);Call(g,"OpenOptionAction",42);
                    Check(((OptionAchievement[])Get(g,"optionAchievements")).Length>20,"Achievement manager contains original local catalogue");
                    Next("achievements-shot");return;
                }
                if(stage=="achievements-shot")
                {
                    Capture("08-achievements");Press(g,UnityEngine.InputSystem.Key.Escape);Call(g,"OpenOptionAction",51);
                    Set(g,"optionCode","6239384112");Press(g,UnityEngine.InputSystem.Key.Enter);long capacity=Profile(g).batteryCapacity;Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(Profile(g).soundscan.titles.Contains("thanksforplaying")&&Profile(g).batteryCapacity==capacity,"Original one-time code grants its title/capacity once");
                    Next("code-shot");return;
                }
                if(stage=="code-shot")
                {
                    Capture("09-code-entry");Press(g,UnityEngine.InputSystem.Key.Escape);Next("playback");return;
                }
                if(stage=="playback")
                {
                    profile=Profile(g);var catalog=(Catalog)Get(g,"catalog");int song=Array.FindIndex(catalog.songs,s=>s.key=="wavetapper");
                    Call(g,"SetOption",31,1d);Check((bool)Get(g,"autoplay"),"Accessibility Autoplay controls the production playback policy");
                    Set(g,"songIndex",song);Set(g,"chartIndex",0);Set(g,"soundscanFlow",false);Call(g,"Begin");Next("play-ready");return;
                }
                if(stage=="play-ready")
                {
                    var player=(IC.Game)Get(g,"wholeIc");if(player==null)return;player.Hosted.StartDsp=AudioSettings.dspTime;if(!player.Ready)return;
                    Check(Math.Abs(player.Hosted.NoteSpeed-profile.speed)<.001&&player.Controller.TimingOffsetMs==-profile.offsetMs&&player.Controller.GimmickOffsetMs==20&&player.Controller.Autoplay,"Full IC player receives speed, timing, gimmick offsets and Autoplay");
                    Check(player.Hosted.ReducedParticles&&player.Hosted.NoteAlignment==1&&player.Hosted.JudgementStyle==3,"Full IC player receives particle, alignment and graph options");
                    player.FreezeHostedForCapture(5000);State(g,"Playing");Set(g,"openingVisible",false);Next("play-shot",.4);return;
                }
                if(stage=="play-shot")
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"10-ic-settings-screen.png"));Next("play-finish");return;
                }
                if(stage=="play-finish")
                {
                    Call(g,"StopWholeIcPlayback");State(g,"Options");Set(g,"optionsActive",false);
                    Call(g,"Update");Call(g,"OpenOptionAction",50);int records=Profile(g).records.Count;Press(g,UnityEngine.InputSystem.Key.Escape);
                    Check((string)Get(g,"optionsPanel")==""&&Profile(g).records.Count==records,"Reset can be cancelled without changing the profile");
                    Press(g,UnityEngine.InputSystem.Key.Escape);Check(State(g)=="MainMenu","Settings return to their opening menu");
                    byte[] after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                    Check(playerBefore==null?after==null:after!=null&&playerBefore.SequenceEqual(after),"Actual player's save remains byte-for-byte unchanged");
                    File.WriteAllText(Path.Combine(Folder,"result.txt"),"PASS: "+checks.Count+" actual Unity settings checks.\n"+string.Join("\n",checks));End(g);
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"result.txt"),"FAIL "+stage+"\n"+e.GetBaseException()+"\n"+string.Join("\n",checks));End(g);}
        }
    }
}
