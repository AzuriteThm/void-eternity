using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Video;

namespace VisionStarchasers.Editor
{
    // Production startup, video decoder, audio, input and PixelCanvas. No player writes.
    [InitializeOnLoad]
    public static class BootMenuRegression
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Key="VoidEternity.BootMenuAudit";
        static LocalProfile previous;
        static string error;
        static double due,videoTime,warningEpoch;
        static int lastProgress;
        static bool sawLoader;
        static int transitionGraphic;
        static readonly List<string> checks=new List<string>();
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","BootMenu");
        static object Get(PhaseOneGame g,string n)=>typeof(PhaseOneGame).GetField(n,Flags).GetValue(g);
        static void Set(PhaseOneGame g,string n,object v)=>typeof(PhaseOneGame).GetField(n,Flags).SetValue(g,v);
        static void Call(PhaseOneGame g,string n,params object[] args)=>typeof(PhaseOneGame).GetMethod(n,Flags).Invoke(g,args);
        static string State(PhaseOneGame g)=>Get(g,"state").ToString();
        static void State(PhaseOneGame g,string n){var f=typeof(PhaseOneGame).GetField("state",Flags);f.SetValue(g,Enum.Parse(f.FieldType,n));}
        static void Check(bool pass,string message){if(!pass)throw new InvalidOperationException(message);checks.Add(message);}
        static BootMenuRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);checks.Clear();error=null;sawLoader=false;lastProgress=0;Application.logMessageReceived+=OnLog;
            File.Delete(Path.Combine(Folder,"result.txt"));File.Delete(Path.Combine(Folder,"00-photosensitivity.png"));File.Delete(Path.Combine(Folder,"00-loading-mid.png"));
            SessionState.SetBool(Key+"Background",Application.runInBackground);
            SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+120);
            SessionState.SetString(Key,"restart");if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void OnLog(string msg,string trace,LogType type)
        {if(type==LogType.Exception || type==LogType.Error || type==LogType.Assert)error=msg;}
        static void InputUpdate()=>typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        static void Press(PhaseOneGame g,params UnityEngine.InputSystem.Key[] keys)
        {
            var old=Keyboard.current;var device=InputSystem.AddDevice<Keyboard>();
            try{InputSystem.EnableDevice(device);InputUpdate();InputState.Change(device,new KeyboardState(keys),InputUpdateType.Dynamic);device.MakeCurrent();Call(g,"Update");}
            finally{InputSystem.QueueStateEvent(device,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(device);if(old!=null)old.MakeCurrent();}
        }
        static void Mouse(PhaseOneGame g,Vector2 native,bool click=false,float scroll=0)
        {
            var old=UnityEngine.InputSystem.Mouse.current;var device=InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            var point=GuiViewport.Gameplay(Screen.width,Screen.height).MultiplyPoint3x4(native);
            try
            {
                InputSystem.EnableDevice(device);InputUpdate();
                var data=new MouseState{position=new Vector2(point.x,Screen.height-point.y),scroll=new Vector2(0,scroll)};
                if(click)data=data.WithButton(MouseButton.Left);
                InputState.Change(device,data,InputUpdateType.Dynamic);device.MakeCurrent();Call(g,"Update");
            }
            finally{InputSystem.QueueStateEvent(device,new MouseState());InputUpdate();InputSystem.RemoveDevice(device);if(old!=null)old.MakeCurrent();}
        }
        static void Capture(string name)
        {
            var surface=PixelCanvas.Surface;var old=RenderTexture.active;var image=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=surface;image.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static int TransitionBlocks(List<PixelCanvas.Quad> commands,int scale,string capture=null)
        {
            var target=new RenderTexture(320*scale,180*scale,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var old=RenderTexture.active;Texture2D read=null;
            try
            {
                target.Create();PixelCanvas.RenderQuads(commands,target);RenderTexture.active=target;
                read=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
                read.ReadPixels(new Rect(0,0,target.width,target.height),0,0);read.Apply();
                if(capture!=null)File.WriteAllBytes(Path.Combine(Folder,capture+".png"),read.EncodeToPNG());
                var pixels=read.GetPixels32();int varied=0;
                for(int y=0;y<180;y++)for(int x=0;x<320;x++)
                {
                    int at=y*scale*target.width+x*scale;var first=pixels[at];bool uniform=true;
                    for(int dy=0;dy<scale && uniform;dy++)for(int dx=0;dx<scale;dx++)
                        if(!pixels[at+dy*target.width+dx].Equals(first)){uniform=false;break;}
                    if(!uniform)varied++;
                }
                return varied;
            }
            finally{RenderTexture.active=old;if(read!=null)UnityEngine.Object.DestroyImmediate(read);target.Release();UnityEngine.Object.DestroyImmediate(target);}
        }
        static void BeginTransitionProbe(PhaseOneGame g,int graphic)
        {
            transitionGraphic=graphic;var state=typeof(PhaseOneGame).GetField("state",Flags).FieldType;
            Call(g,"StartMainTransition",Enum.Parse(state,"MainMenu"),graphic);
            Set(g,"mainTransitionGraphic",graphic);Set(g,"mainTransitionEpoch",Time.unscaledTimeAsDouble-.233333333);
            Next("hd-transition",.05);
        }
        static bool CheckTransition(PhaseOneGame g)
        {
            var art=(Dictionary<string,Texture2D>)Get(g,"art");var commands=new List<PixelCanvas.Quad>();bool diamond=false;
            foreach(var q in PixelCanvas.RecordedQuads)
            {
                if(q.texture==art["sp_menutrans_diamonds_"+transitionGraphic])diamond=true;
                if(q.texture==art["sp_menutrans_diamonds_"+transitionGraphic] || q.texture==art["sp_menutrans_bg_"+transitionGraphic] ||
                    q.texture==art["sp_menutrans_corners_0"] || q.texture==art["sp_menutrans_corners_1"] ||
                    q.texture==art["sp_menutrans_corners_2"] || q.texture==art["sp_menutrans_corners_3"])commands.Add(q);
            }
            if(!diamond)return false; // Wait for a production frame containing this graphic.
            Check(commands.Count==6 && commands.TrueForAll(q=>q.highResolution && q.texture.filterMode==FilterMode.Point),
                "Transition "+transitionGraphic+": all GUI layers render at output resolution with original point sampling");
            foreach(int scale in new[]{6,12})
            {
                int varied=TransitionBlocks(commands,scale,scale==6?"12-transition-"+transitionGraphic:null);
                Check(varied>0,"Transition "+transitionGraphic+": GPU edges retain subpixel coverage at "+(320*scale)+"x"+(180*scale));
            }
            if(transitionGraphic==3)
            {
                Capture("13-shop-transition-scene");
                for(int i=0;i<commands.Count;i++){var q=commands[i];q.highResolution=false;commands[i]=q;}
                Check(TransitionBlocks(commands,6,"14-shop-transition-old-pixel-control")==0,
                    "Same Shop transition commands reproduce large uniform pixel blocks when forced through the former pixel path");
            }
            return true;
        }
        static void Next(string stage,double delay=0){SessionState.SetString(Key,stage);due=Time.unscaledTimeAsDouble+delay;}
        static void CheckZeroRating(PhaseOneGame g)
        {
            var font=((Array)Get(g,"resultRatingFonts")).GetValue(0);
            var atlas=((Texture2D[])font.GetType().GetField("atlases",Flags).GetValue(font))[0];
            var zeros=new List<PixelCanvas.Quad>();PixelCanvas.Quad dot=default;
            foreach(var q in PixelCanvas.RecordedQuads)
            {
                if(q.texture!=atlas)continue;
                if(Math.Abs(q.b.x-q.a.x-5)<.01 && Math.Abs(q.d.y-q.a.y-7)<.01)zeros.Add(q);
                else if(Math.Abs(q.b.x-q.a.x-1)<.01 && Math.Abs(q.d.y-q.a.y-1)<.01)dot=q;
            }
            Check(zeros.Count==4 && dot.b.x<=zeros[1].a.x-1,"Rating 0.000 has four zero glyphs and a decimal separated from the following digit");
            var target=PixelCanvas.Surface;var before=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();
                int scale=target.width/320;
                foreach(var zero in zeros)
                    for(int y=0;y<7;y++)for(int x=0;x<5;x++)
                    {
                        Color first=image.GetPixel(((int)zeros[0].a.x+x)*scale+scale/2,target.height-1-(((int)zeros[0].a.y+y)*scale+scale/2));
                        Color current=image.GetPixel(((int)zero.a.x+x)*scale+scale/2,target.height-1-(((int)zero.a.y+y)*scale+scale/2));
                        if(first!=current)throw new InvalidOperationException("Decimal changes the visible shape of a zero at "+x+","+y);
                    }
                Check(true,"All four visible zeros in 0.000 match pixel for pixel in the production GPU capture");
            }
            finally{RenderTexture.active=before;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void End()
        {
            Application.logMessageReceived-=OnLog;
            var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g!=null && previous!=null)Set(g,"profile",previous);
            previous=null;SessionState.EraseString(Key);Application.runInBackground=SessionState.GetBool(Key+"Background",false);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            string stage=SessionState.GetString(Key,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(error!=null)throw new InvalidOperationException(error);
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+"Deadline",0))throw new TimeoutException("Boot/menu audit timed out: "+stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;Next("preload");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;
                Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow w in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))w.Repaint();
                var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null)return;
                if(stage=="hd-transition")Set(g,"mainTransitionEpoch",Time.unscaledTimeAsDouble-.233333333);
                if(State(g)=="Error")throw new InvalidOperationException((string)Get(g,"error"));
                if(stage=="preload")
                {
                    int progress=(int)Get(g,"startupCompleted"),total=(int)Get(g,"startupTotal");
                    if(progress<lastProgress || progress>total)throw new InvalidOperationException("Resource progress is not monotonic/bounded");
                    lastProgress=progress;
                    if(State(g)=="Preload")
                    {
                        if(!sawLoader && PixelCanvas.Surface!=null && PixelCanvas.LastCompletedFrameTag==Convert.ToInt32(Get(g,"state")))
                        {Capture("00-loading");sawLoader=true;}
                        if(progress>0 && progress<total && !File.Exists(Path.Combine(Folder,"00-loading-mid.png")))Capture("00-loading-mid");
                        if(progress==total)Capture("00-loading-complete");
                        return;
                    }
                    Check(sawLoader,"Actual incremental resource loading renders a progress page");
                    Check(progress==total && (bool)Get(g,"bootAudioReady"),"Progress reaches 100% only after counted resource tasks and startup audio finish");
                    Check(State(g)=="PhotoWarning","Resource loading naturally enters the photosensitivity warning before the intro");
                    warningEpoch=(double)Get(g,"startupWarningEpoch");Next("warning");return;
                }
                if(stage=="warning")
                {
                    double age=Time.unscaledTimeAsDouble-warningEpoch;
                    if(age<.35)return;
                    if(age<5){if(!File.Exists(Path.Combine(Folder,"00-photosensitivity.png")))Capture("00-photosensitivity");return;}
                    if(State(g)=="PhotoWarning")return;
                    Check(State(g)=="Boot" && age>=6 && age<6.5,"Warning uses its original six-second fade/hold/fade timing");Next("load");
                }
                if(!(bool)Get(g,"contentReady"))return;
                if(State(g)=="Error")throw new InvalidOperationException((string)Get(g,"error"));
                if(previous==null)
                {
                    previous=(LocalProfile)Get(g,"profile");var packs=(NativePack[])Get(g,"nativePacks");
                    Set(g,"profile",new LocalProfile{rating=18.356,pack=Array.FindIndex(packs,p=>p.key=="all")});Call(g,"RebuildMenuEntries");
                }
                File.WriteAllText(Path.Combine(Folder,"progress.txt"),stage+" / "+State(g));
                if(PixelCanvas.Surface==null || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(g,"state")) || Time.unscaledTimeAsDouble<due)return;
                if(stage=="load")
                {
                    if(!(bool)Get(g,"bootAudioReady"))return;
                    Check(State(g)=="Boot" && (int)Get(g,"bootPhase")==1,"Warning completion starts the actual logo stage");Next("logos");
                }
                else if(stage=="logos")
                {if((int)Get(g,"bootPhase")!=1)return;Capture("01-logo");Next("credit1");}
                else if(stage=="credit1")
                {if((int)Get(g,"bootPhase")!=2)return;Capture("02-presenters");Next("credit2");}
                else if(stage=="credit2")
                {if((int)Get(g,"bootPhase")!=3)return;Capture("03-team");Next("title");}
                else if(stage=="title")
                {if(State(g)!="Title" || Time.unscaledTimeAsDouble-(double)Get(g,"titleEpoch")<1)return;Check(true,"Natural startup traverses logos and both credit stages to Title");Capture("04-title");videoTime=((VideoPlayer)Get(g,"titleVideo")).time;Next("video",.6);}
                else if(stage=="video")
                {
                    var v=(VideoPlayer)Get(g,"titleVideo");Check(v.texture!=null && v.frame>0 && v.time>videoTime,"Actual MP4 decoder advances title video frames");
                    Press(g,UnityEngine.InputSystem.Key.A);Check((bool)Get(g,"mainTransition") && State(g)=="Title","Any letter key starts title transition without entering songs");Next("diamond",.5);
                }
                else if(stage=="diamond"){Capture("05-title-transition");Next("main",2.8);}
                else if(stage=="main")
                {
                    Check(State(g)=="MainMenu","Title transition reaches MainMenu");Capture("06-main-menu");
                    var art=(Dictionary<string,Texture2D>)Get(g,"art");bool button=false,portrait=false,box=false;
                    foreach(var q in PixelCanvas.RecordedQuads)
                    {
                        if(q.texture==art["sp_43button_sel_0"] && q.a==new Vector2(24,90) && q.c==new Vector2(174,115))button=true;
                        if(q.texture==art["sp_cs_storytellerport_0"] && q.highResolution && q.a==Vector2.zero)portrait=true;
                        if(q.texture==art["sp_ratingBoxClasses_0"] && q.a==new Vector2(7,7))box=true;
                    }
                    Check(button && portrait && box,"Main button (24,90,150,25), HD reference portrait and Rating box (7,7) have native anchors");
                    ((LocalProfile)Get(g,"profile")).rating=0;Next("zero-rating",.1);
                }
                else if(stage=="zero-rating")
                {
                    Capture("11-rating-zero");CheckZeroRating(g);((LocalProfile)Get(g,"profile")).rating=18.356;
                    BeginTransitionProbe(g,0);
                }
                else if(stage=="hd-transition")
                {
                    if(!CheckTransition(g))return;
                    Set(g,"mainTransition",false);
                    if(transitionGraphic<8){BeginTransitionProbe(g,transitionGraphic+1);return;}
                    Call(g,"PlayBootMusic","_2024mainmenu",true,0f);
                    Press(g,UnityEngine.InputSystem.Key.UpArrow);Check((int)Get(g,"mainSelection")==10,"Up wraps from Rhythm Play to System Options");Next("options-select",.65);
                }
                else if(stage=="options-select"){Capture("07-main-scroll");Press(g,UnityEngine.InputSystem.Key.Enter);Next("options",2.2);}
                else if(stage=="options")
                {
                    Check(State(g)=="Options" && Get(g,"optionsReturn").ToString()=="MainMenu","System Options opens existing settings with MainMenu as return target");Capture("08-options");
                    // Return assignment avoids invoking production Save on the unsaved fixture.
                    State(g,"MainMenu");Press(g,UnityEngine.InputSystem.Key.DownArrow);Check((int)Get(g,"mainSelection")==0,"Down wraps back to Rhythm Play");Next("mouse",.65);
                }
                else if(stage=="mouse")
                {Mouse(g,new Vector2(70,130));Check((int)Get(g,"mainHovered")==1,"Mouse hover resolves the visible Worldcross button");Mouse(g,new Vector2(70,130),true);Check((string)Get(g,"mainNotice")=="Coming soon" && State(g)=="MainMenu","Unimplemented modes give visible feedback and remain in the menu");Mouse(g,new Vector2(70,130),false,-120);Check((int)Get(g,"mainSelection")==1,"Mouse wheel scrolls the main menu");Next("rhythm",.65);}
                else if(stage=="rhythm")
                {Press(g,UnityEngine.InputSystem.Key.UpArrow);Next("rhythm-click",.65);}
                else if(stage=="rhythm-click"){Mouse(g,new Vector2(70,100),true);Next("songs",2.8);}
                else if(stage=="songs")
                {
                    Check(State(g)=="Songs","Clicking Rhythm Play reaches the existing song selection");Capture("09-songs");
                    Check(!((AudioSource)Get(g,"bootAudio")).isPlaying && !((VideoPlayer)Get(g,"titleVideo")).isPlaying,"Title video and main-menu music stop on song selection");
                    // Exercise the production return transition without saving a test profile.
                    var f=typeof(PhaseOneGame).GetField("state",Flags);Call(g,"StartMainTransition",Enum.Parse(f.FieldType,"MainMenu"),-1);Next("return",2.6);
                }
                else if(stage=="return"){Check(State(g)=="MainMenu","Song selection can return to the main menu");Press(g,UnityEngine.InputSystem.Key.Escape);Next("return-title",2.6);}
                else if(stage=="return-title")
                {
                    Check(State(g)=="Title","Esc from MainMenu returns to the video title");Capture("10-return-title");
                    State(g,"Boot");Set(g,"bootPhase",1);Set(g,"bootEpoch",Time.unscaledTimeAsDouble);Call(g,"PlayBootMusic","_2024intro_intro",false,0f);
                    Press(g,UnityEngine.InputSystem.Key.Space);Check(State(g)=="Boot" && (int)Get(g,"bootPhase")==2,"First skip key advances logo to credits only");Next("skip",.1);
                }
                else if(stage=="skip")
                {
                    Press(g,UnityEngine.InputSystem.Key.Space);Check(State(g)=="Title" && !(bool)Get(g,"mainTransition"),"Second skip key reaches Title without activating its any-key action");
                    State(g,"PhotoWarning");Set(g,"startupWarningEpoch",Time.unscaledTimeAsDouble-.2);
                    Press(g,UnityEngine.InputSystem.Key.A);Check(State(g)=="Boot" && (int)Get(g,"bootPhase")==1,"Warning skip key does not also skip the logo stage");
                    File.WriteAllText(Path.Combine(Folder,"result.txt"),"PASS\n"+string.Join("\n",checks)+"\nPlayer profile was not saved.\n");End();
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"result.txt"),"FAIL "+stage+"\n"+e);End();}
        }
    }
}
