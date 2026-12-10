using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace VisionStarchasers.Editor
{
    // Capture real production pages with an isolated, unsaved reference fixture.
    [InitializeOnLoad]
    public static class LayoutAuditCapture
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Key="VoidEternity.LayoutAudit";
        static LocalProfile previous;
        static double due;
        static Keyboard heldKeyboard,previousKeyboard;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","AlignmentAudit");
        static object Get(PhaseOneGame g,string n)=>typeof(PhaseOneGame).GetField(n,Flags).GetValue(g);
        static void Set(PhaseOneGame g,string n,object v)=>typeof(PhaseOneGame).GetField(n,Flags).SetValue(g,v);
        static void Call(PhaseOneGame g,string n)=>typeof(PhaseOneGame).GetMethod(n,Flags).Invoke(g,null);
        static void State(PhaseOneGame g,string n){var f=typeof(PhaseOneGame).GetField("state",Flags);f.SetValue(g,Enum.Parse(f.FieldType,n));}
        static LayoutAuditCapture(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);SessionState.SetString(Key,"restart");
            SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+90);
            SessionState.SetBool(Key+"Background",Application.runInBackground);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Capture(string name)
        {
            var surface=PixelCanvas.Surface;var before=RenderTexture.active;
            var image=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=surface;image.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=before;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void InputUpdate()=>typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        static void Press(PhaseOneGame g,params UnityEngine.InputSystem.Key[] keys)
        {
            var previousDevice=Keyboard.current;var device=InputSystem.AddDevice<Keyboard>();
            try{InputSystem.EnableDevice(device);InputUpdate();InputState.Change(device,new KeyboardState(keys),InputUpdateType.Dynamic);device.MakeCurrent();Call(g,"Update");}
            finally{InputSystem.QueueStateEvent(device,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(device);if(previousDevice!=null)previousDevice.MakeCurrent();}
        }
        static void ReleaseHeld()
        {
            if(heldKeyboard==null)return;
            InputSystem.QueueStateEvent(heldKeyboard,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(heldKeyboard);
            heldKeyboard=null;if(previousKeyboard!=null)previousKeyboard.MakeCurrent();previousKeyboard=null;
        }
        static void End()
        {
            ReleaseHeld();
            var game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();
            if(game!=null && previous!=null){Call(game,"CloseSongConfirm");Set(game,"profile",previous);}
            previous=null;SessionState.EraseString(Key);Application.runInBackground=SessionState.GetBool(Key+"Background",false);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            string stage=SessionState.GetString(Key,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+"Deadline",0))throw new TimeoutException("Layout capture timed out: "+stage);
                if(stage=="restart")
                {if(EditorApplication.isPlayingOrWillChangePlaymode)return;SessionState.SetString(Key,"load");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;
                Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow w in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))w.Repaint();
                var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null || !(bool)Get(g,"contentReady"))return;
                if(Get(g,"state").ToString()=="Error")throw new InvalidOperationException((string)Get(g,"error"));
                if(stage=="play-basic" || stage=="play-gauge" || stage=="play-partial")Set(g,"startDsp",AudioSettings.dspTime+1);
                if(stage=="load")
                {
                    previous=(LocalProfile)Get(g,"profile");var profile=new LocalProfile{rating=18.356,points=16300,battery=1279,speed=5,noteSounds=4,topNumberMode=4,boostMode=1};
                    Set(g,"profile",profile);Set(g,"mirror",false);var packs=(NativePack[])Get(g,"nativePacks");
                    profile.pack=Array.FindIndex(packs,p=>p.key=="ch7");
                    var catalog=(Catalog)Get(g,"catalog");int song=Array.FindIndex(catalog.songs,s=>s.key=="plaudite");
                    Set(g,"songIndex",song);Set(g,"chartIndex",Array.FindIndex(catalog.songs[song].charts,c=>c.menuSlot==3));
                    ((SongMenuSelection)Get(g,"difficultySelection")).Select(3);Call(g,"RebuildMenuEntries");
                    Set(g,"menuScroll",(double)(int)Get(g,"menuCursor"));Set(g,"menuStatsPage",0);Set(g,"menuStatsPosition",0.0);
                    State(g,"Songs");due=Time.unscaledTimeAsDouble+3;SessionState.SetString(Key,"page0");return;
                }
                if(PixelCanvas.Surface==null || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(g,"state")) || Time.unscaledTimeAsDouble<due)return;
                if(stage.StartsWith("page",StringComparison.Ordinal))
                {
                    int page=int.Parse(stage.Substring(4));Capture("replica-"+(page+1));
                    if(page<3){Set(g,"menuStatsPage",page+1);Set(g,"menuStatsPosition",(double)(page+1));due=Time.unscaledTimeAsDouble+.4;SessionState.SetString(Key,"page"+(page+1));}
                    else{Call(g,"OpenSongConfirm");due=Time.unscaledTimeAsDouble+2;SessionState.SetString(Key,"confirm-top");}
                }
                else if(stage=="confirm-top")
                {Capture("replica-5");Set(g,"confirmRow",3);due=Time.unscaledTimeAsDouble+1.2;SessionState.SetString(Key,"confirm-speed");}
                else if(stage=="confirm-speed")
                {
                    Capture("replica-6");
                    Set(g,"confirmRow",0);int chart=(int)Get(g,"chartIndex");Press(g,UnityEngine.InputSystem.Key.RightArrow);
                    if((int)Get(g,"chartIndex")==chart)throw new InvalidOperationException("Difficulty option did not change chart");
                    Press(g,UnityEngine.InputSystem.Key.LeftArrow);if((int)Get(g,"chartIndex")!=chart)throw new InvalidOperationException("Difficulty option did not return to ENCORE");
                    Press(g,UnityEngine.InputSystem.Key.UpArrow);if((int)Get(g,"confirmRow")!=6)throw new InvalidOperationException("Up from Difficulty did not wrap to Gauge Type");
                    due=Time.unscaledTimeAsDouble+1;SessionState.SetString(Key,"gauge");
                }
                else if(stage=="gauge")
                {
                    Capture("replica-gauge");Press(g,UnityEngine.InputSystem.Key.DownArrow);
                    if((int)Get(g,"confirmRow")!=0)throw new InvalidOperationException("Gauge Type did not wrap back to Difficulty");
                    for(int i=0;i<3;i++)Press(g,UnityEngine.InputSystem.Key.DownArrow);
                    Press(g,UnityEngine.InputSystem.Key.LeftShift,UnityEngine.InputSystem.Key.RightArrow);
                    var profile=(LocalProfile)Get(g,"profile");if(Math.Abs(profile.speed-5.1f)>.001)throw new InvalidOperationException("Fractional speed change mapped to the wrong option");
                    Set(g,"confirmRow",0);Call(g,"Update");Set(g,"confirmRow",3);
                    previousKeyboard=Keyboard.current;heldKeyboard=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(heldKeyboard);InputUpdate();
                    InputState.Change(heldKeyboard,new KeyboardState(UnityEngine.InputSystem.Key.RightArrow),InputUpdateType.Dynamic);heldKeyboard.MakeCurrent();
                    due=Time.unscaledTimeAsDouble+.8;SessionState.SetString(Key,"held-speed");
                }
                else if(stage=="held-speed")
                {
                    float speed=((LocalProfile)Get(g,"profile")).speed;ReleaseHeld();
                    if(speed<=6.1f)throw new InvalidOperationException("Holding Right did not repeat speed changes");
                    File.WriteAllText(Path.Combine(Folder,"input-result.txt"),"PASS: actual Input System edges changed Difficulty both ways; Up/Down wrapped all seven rows; Shift+Right adjusted speed by 0.1 and held Right repeated past "+speed+". No profile save.\n");
                    ((LocalProfile)Get(g,"profile")).speed=5;Call(g,"Begin");due=0;SessionState.SetString(Key,"intro-wait");
                }
                else if(stage=="intro-wait" && Get(g,"state").ToString()=="Intro" && AudioSettings.dspTime-(double)Get(g,"introDsp")>=3.25)
                {
                    Capture("replica-8");Call(g,"BackToSongs");
                    var catalog=(Catalog)Get(g,"catalog");int song=Array.FindIndex(catalog.songs,s=>s.key=="self");
                    if(song<0)throw new InvalidOperationException("SELF fixture not found");
                    Set(g,"songIndex",song);Set(g,"chartIndex",Array.FindIndex(catalog.songs[song].charts,c=>c.menuSlot==2));
                    ((SongMenuSelection)Get(g,"difficultySelection")).Select(2);Call(g,"RebuildMenuEntries");
                    ((LocalProfile)Get(g,"profile")).gaugeMode=0;Set(g,"autoplay",false);Call(g,"Begin");SessionState.SetString(Key,"play-wait");
                }
                else if(stage=="play-wait" && Get(g,"state").ToString()=="Intro")
                {
                    ((AudioSource)Get(g,"music")).Stop();((AudioSource)Get(g,"transitionSound")).Stop();
                    Set(g,"openingVisible",false);Set(g,"startDsp",AudioSettings.dspTime+1);State(g,"Playing");due=Time.unscaledTimeAsDouble+.2;SessionState.SetString(Key,"play-basic");
                }
                else if(stage=="play-basic")
                {Capture("replica-9");Set(g,"gauge",new DecryptionGauge(1));due=Time.unscaledTimeAsDouble+.2;SessionState.SetString(Key,"play-gauge");}
                else if(stage=="play-gauge")
                {Capture("replica-10");((DecryptionGauge)Get(g,"gauge")).Judge(Judgement.Failed);due=Time.unscaledTimeAsDouble+.2;SessionState.SetString(Key,"play-partial");}
                else if(stage=="play-partial")
                {
                    Capture("replica-gauge-partial");
                    File.WriteAllText(Path.Combine(Folder,"capture-result.txt"),"PASS: production Unity menu pages 0..3, confirmation top/speed/gauge, settled aefp intro, SELF HUD with FC/AC and full/partial Charge gauge captured. Input check is recorded separately. The final HUD fixture holds its song clock before the first note to compare geometry; it is not a gameplay timing test. Isolated reference rating/wallet values were never saved. Dynamic backgrounds, preview-note timing and tooltips are not synchronized to the supplied originals.\n");End();
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"capture-error.txt"),e.ToString());End();Debug.LogException(e);}
        }
    }
}
