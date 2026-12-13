using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Video;

namespace VisionStarchasers.Editor
{
    [InitializeOnLoad] public static class ReleaseFeatureRegression
    {
        const string Key="VoidEternity.ReleaseFeatures";
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","ReleaseFeatures");
        static readonly List<string> checks=new List<string>();
        static readonly string[] songs={"stopmotion","shatter_16","shatter_21"};
        static readonly string[] startupInputs={"Enter","numpad Enter","left click","right click"};
        static LocalProfile original;
        static byte[] playerBefore;
        static string error;
        static int songIndex,fadeIndex;
        static uint firstHash;
        static float previousLight;
        static double due;
        static double FadeAge=>fadeIndex==0?-.125:fadeIndex==4?.625:fadeIndex*.125;
        static string stage="";
        static object Get(PhaseOneGame g,string n)=>typeof(PhaseOneGame).GetField(n,Flags).GetValue(g);
        static void Set(PhaseOneGame g,string n,object v)=>typeof(PhaseOneGame).GetField(n,Flags).SetValue(g,v);
        static object Call(PhaseOneGame g,string n,params object[] a)=>typeof(PhaseOneGame).GetMethod(n,Flags).Invoke(g,a);
        static void State(PhaseOneGame g,string s){var f=typeof(PhaseOneGame).GetField("state",Flags);f.SetValue(g,Enum.Parse(f.FieldType,s));}
        static string State(PhaseOneGame g)=>Get(g,"state").ToString();
        static void Check(bool b,string s){if(!b)throw new InvalidOperationException(s);checks.Add(s);}
        static ReleaseFeatureRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            SessionState.SetBool(Key+"StartupOnly",false);
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"result.txt"));File.Delete(Path.Combine(Folder,"fade-samples.txt"));checks.Clear();error=null;songIndex=fadeIndex=0;
            playerBefore=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            SessionState.SetBool(Key+"Background",Application.runInBackground);SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+150);
            Application.logMessageReceived+=OnLog;Next("restart");if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        public static void StartStartupSkip(){Start();File.Delete(Path.Combine(Folder,"startup-skip-result.txt"));SessionState.SetBool(Key+"StartupOnly",true);}
        static void OnLog(string m,string t,LogType type){if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)error=m;}
        static void InputUpdate()=>typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        static void Press(PhaseOneGame g,UnityEngine.InputSystem.Key key)
        {
            var old=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>();
            try{InputSystem.EnableDevice(keyboard);InputUpdate();InputState.Change(keyboard,new KeyboardState(key),InputUpdateType.Dynamic);keyboard.MakeCurrent();Call(g,"Update");}
            finally{InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(keyboard);if(old!=null)old.MakeCurrent();}
        }
        static void StartupInput(PhaseOneGame g,int input)
        {
            if(input<2){Press(g,input==0?UnityEngine.InputSystem.Key.Enter:UnityEngine.InputSystem.Key.NumpadEnter);return;}
            var old=UnityEngine.InputSystem.Mouse.current;var mouse=InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            try
            {
                InputSystem.EnableDevice(mouse);InputUpdate();
                InputState.Change(mouse,new MouseState().WithButton(input==2?MouseButton.Left:MouseButton.Right),InputUpdateType.Dynamic);
                mouse.MakeCurrent();Call(g,"Update");
            }
            finally{InputSystem.QueueStateEvent(mouse,new MouseState());InputUpdate();InputSystem.RemoveDevice(mouse);if(old!=null)old.MakeCurrent();}
        }
        static void Next(string s,double delay=0){stage=s;SessionState.SetString(Key,s);due=Time.unscaledTimeAsDouble+delay;}
        static uint Pixels(string file,bool jacket=false)
        {
            var surface=PixelCanvas.Surface;int scale=surface.width/320;var old=RenderTexture.active;
            Rect rect=jacket?new Rect(214*scale,61*scale,100*scale,100*scale):new Rect(0,0,surface.width,surface.height);
            var image=new Texture2D((int)rect.width,(int)rect.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=surface;image.ReadPixels(rect,0,0);image.Apply();
                if(file!=null)File.WriteAllBytes(Path.Combine(Folder,file+".png"),image.EncodeToPNG());
                uint hash=2166136261;foreach(var c in image.GetPixels32()){hash=(hash^c.r)*16777619;hash=(hash^c.g)*16777619;hash=(hash^c.b)*16777619;}return hash;
            }
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static float BackdropLight()
        {
            var surface=PixelCanvas.Surface;int scale=surface.width/320;var old=RenderTexture.active;var image=new Texture2D(1,1,TextureFormat.RGB24,false);
            try{RenderTexture.active=surface;image.ReadPixels(new Rect(0,surface.height-81*scale,1,1),0,0);image.Apply();var c=image.GetPixel(0,0);return Math.Max(c.r,Math.Max(c.g,c.b));}
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void SelectSong(PhaseOneGame g)
        {
            var catalog=(Catalog)Get(g,"catalog");var packs=(NativePack[])Get(g,"nativePacks");var profile=(LocalProfile)Get(g,"profile");
            int index=Array.FindIndex(catalog.songs,s=>s.key==songs[songIndex]);var song=catalog.songs[index];
            profile.pack=Array.FindIndex(packs,p=>p.key==(song.category=="SHATTER"?"boundary-shatter":"all"));
            int chart=song.category=="SHATTER"?0:Array.FindIndex(song.charts,c=>c.menuSlot==2);
            Set(g,"songIndex",index);Set(g,"chartIndex",chart);((SongMenuSelection)Get(g,"difficultySelection")).Select(2);
            Call(g,"RebuildMenuEntries");State(g,"Songs");Next("jacket-load");
        }
        static void End()
        {
            Application.logMessageReceived-=OnLog;var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();
            if(g!=null && original!=null){Set(g,"profile",original);Set(g,"profileSavePathOverride",null);}
            original=null;SessionState.EraseString(Key);Application.runInBackground=SessionState.GetBool(Key+"Background",false);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            stage=SessionState.GetString(Key,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(error!=null)throw new InvalidOperationException(error);
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+"Deadline",0))throw new TimeoutException(stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;Next("preload");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow w in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))w.Repaint();
                var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null)return;
                if(State(g)=="Error")throw new InvalidOperationException((string)Get(g,"error"));
                File.WriteAllText(Path.Combine(Folder,"progress.txt"),stage+" / "+State(g));
                if(stage=="fade-open" || stage=="fade-close" || stage=="fade-reopen")
                {Set(g,"menuBackdropEpoch",Time.unscaledTimeAsDouble-.5);Set(g,"menuBackdropFrame",-1L);Set(g,"packPageEpoch",Time.unscaledTimeAsDouble-FadeAge);}
                if(stage=="preload")
                {
                    if(State(g)!="Preload")return;
                    for(int input=0;input<startupInputs.Length;input++)
                    {
                        Set(g,"startupSkipRequested",false);StartupInput(g,input);
                        Check((bool)Get(g,"startupSkipRequested") && State(g)=="Preload","One "+startupInputs[input]+" queues a full skip without interrupting resource loading");
                    }
                    Next("title");return;
                }
                if(stage=="title")
                {
                    if(State(g)=="Boot" || State(g)=="PhotoWarning")throw new InvalidOperationException("Queued startup skip entered an intro stage");
                    if(!(bool)Get(g,"contentReady") || State(g)!="Title" || ((VideoPlayer)Get(g,"titleVideo")).texture==null)return;
                    Check(true,"Queued click bypasses warnings/logos/credits after resource readiness");
                    Check(!(bool)Get(g,"mainTransition"),"The startup request reaches Title without also opening MainMenu");
                    original=(LocalProfile)Get(g,"profile");Set(g,"profile",new LocalProfile{maxLevel=26});Set(g,"profileSavePathOverride",Path.Combine(Folder,"profile.json"));
                    for(int input=0;input<startupInputs.Length;input++)
                    {
                        for(int i=1;i<=3;i++)
                        {State(g,"Boot");Set(g,"bootPhase",i);StartupInput(g,input);Check(State(g)=="Title" && !(bool)Get(g,"mainTransition"),"One "+startupInputs[input]+" skips intro phase "+i+" directly to Title");}
                        State(g,"PhotoWarning");StartupInput(g,input);Check(State(g)=="Title" && !(bool)Get(g,"mainTransition"),"One "+startupInputs[input]+" skips the warning and remaining intro directly to Title");
                    }
                    Next("title-frame",.2);return;
                }
                if(PixelCanvas.Surface==null || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(g,"state")) || Time.unscaledTimeAsDouble<due)return;
                if(stage=="title-frame")
                {
                    Check(State(g)=="Title" && !(bool)Get(g,"mainTransition"),"Released skip input leaves Title waiting for a separate confirmation");Pixels("01-enter-title");
                    if(SessionState.GetBool(Key+"StartupOnly",false))
                    {
                        byte[] after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                        Check(playerBefore==null?after==null:after!=null && playerBefore.SequenceEqual(after),"Startup skip tests do not modify the player's profile");
                        File.WriteAllText(Path.Combine(Folder,"startup-skip-result.txt"),"PASS\n"+string.Join("\n",checks)+"\n");End();return;
                    }
                    SelectSong(g);
                }
                else if(stage=="jacket-load")
                {
                    if(!(bool)Get(g,"animatedJacketReady"))return;
                    var frames=(Texture2D[])Get(g,"animatedJacketFrames");Check(frames.Length==new[]{103,24,2}[songIndex] && frames.Skip(1).All(f=>f!=null),songs[songIndex]+": every original animated frame loads");
                    firstHash=Pixels("02-"+songs[songIndex]+"-a",true);Next("jacket-advance",.1);
                }
                else if(stage=="jacket-advance")
                {
                    if(Pixels(null,true)==firstHash)return;
                    Pixels("03-"+songs[songIndex]+"-b",true);Check(true,songs[songIndex]+": production GPU jacket pixels change while the selection stays fixed");
                    if(songIndex==0){Call(g,"OpenSongConfirm");Next("confirm-first",.6);}else if(++songIndex<songs.Length)SelectSong(g);else Next("static");
                }
                else if(stage=="confirm-first"){Check(State(g)=="Confirm","Animated jacket enters real play confirmation");firstHash=Pixels(null,true);Next("confirm-advance",.1);}
                else if(stage=="confirm-advance")
                {
                    if(Pixels(null,true)==firstHash)return;
                    Check(true,"Animated jacket keeps advancing on the confirmation page");Press(g,UnityEngine.InputSystem.Key.Escape);songIndex=1;SelectSong(g);
                }
                else if(stage=="static")
                {
                    var packs=(NativePack[])Get(g,"nativePacks");var profile=(LocalProfile)Get(g,"profile");profile.pack=Array.FindIndex(packs,p=>p.key=="all");
                    var catalog=(Catalog)Get(g,"catalog");Set(g,"songIndex",Array.FindIndex(catalog.songs,s=>s.key=="wavetapper"));Set(g,"chartIndex",0);Call(g,"RebuildMenuEntries");Next("fade-ready",.2);
                }
                else if(stage=="fade-ready")
                {Check(Get(g,"animatedJacketFrames")==null,"Leaving an animated song releases its selected-sequence GPU frames");Call(g,"OpenPackSelect");fadeIndex=0;previousLight=1;Next("fade-open",.05);}
                else if(stage=="fade-open" || stage=="fade-close" || stage=="fade-reopen")
                {
                    double age=Math.Max(0,Math.Min(.5,FadeAge));
                    float expectedFade=(float)(stage=="fade-close"?1-Math.Sin(age/.5*Math.PI*.5):Math.Sin(age/.5*Math.PI*.5));
                    var page=(Texture2D)Get(g,"packPageTexture");
                    var pageQuad=PixelCanvas.RecordedQuads.LastOrDefault(q=>q.texture==page);
                    if(Math.Abs(pageQuad.color.a-expectedFade)>.12)return;
                    float light=BackdropLight();bool increase=stage=="fade-reopen";
                    Check(increase?light+0.03f>=previousLight:light<=previousLight+.03f,stage+" sample "+fadeIndex+": background light changes continuously in the expected direction");
                    if(stage=="fade-open")Check(light>.2f,"Ordinary pack opening never flashes to a black background");
                    File.AppendAllText(Path.Combine(Folder,"fade-samples.txt"),stage+" "+fadeIndex+" "+light+"\n");
                    previousLight=light;Pixels(stage+"-"+fadeIndex);fadeIndex++;
                    if(fadeIndex<5){Next(stage,.06);return;}
                    if(stage=="fade-open")
                    {
                        var packs=(NativePack[])Get(g,"nativePacks");Set(g,"popupRow",Array.FindIndex(packs,p=>p.key=="boundary-shatter"));Call(g,"ClosePackSelect",true);
                        fadeIndex=0;previousLight=1;Next("fade-close",.06);
                    }
                    else if(stage=="fade-close")
                    {Check(light<.02f,"Pack closing reaches Boundary Shatter's black background without a single-frame switch");Call(g,"OpenPackSelect");fadeIndex=0;previousLight=0;Next("fade-reopen",.06);}
                    else
                    {
                        Check(light>.2f,"Opening the selector from Boundary Shatter reveals the colored background gradually");
                        byte[] after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                        Check(playerBefore==null?after==null:after!=null && playerBefore.SequenceEqual(after),"Release feature tests do not modify the player's profile");
                        File.WriteAllText(Path.Combine(Folder,"result.txt"),"PASS\n"+string.Join("\n",checks)+"\n");End();
                    }
                }
                if(stage.StartsWith("fade-") && stage!="fade-ready")
                {Set(g,"menuBackdropEpoch",Time.unscaledTimeAsDouble-.5);Set(g,"menuBackdropFrame",-1L);Set(g,"packPageEpoch",Time.unscaledTimeAsDouble-FadeAge);}
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,SessionState.GetBool(Key+"StartupOnly",false)?"startup-skip-result.txt":"result.txt"),"FAIL "+stage+"\n"+e);End();}
        }
    }
}
