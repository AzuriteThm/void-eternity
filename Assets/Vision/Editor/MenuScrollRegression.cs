using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace VisionStarchasers.Editor
{
    // Opt-in sustained INPUT test in actual Play. No profile saves or chart play.
    [InitializeOnLoad]
    public static class MenuScrollRegression
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Stage="VoidEternity.MenuScrollCheck";
        static Keyboard keyboard,previous;
        static InputSettings.BackgroundBehavior backgroundBehavior;
        static Key held;
        static double started;
        static int lastFrame=-1,lastCursor,changes,preparations;
        static string lastPrepared;
        static readonly List<double> frames=new List<double>();
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","UnityRender");
        [Serializable] sealed class Report {public string direction;public int frames,selections,preparations,over33ms,over100ms;public double mean,p95,p99,max,firstHalfMean,secondHalfMean;}
        static MenuScrollRegression(){EditorApplication.update+=Tick;}
        static object Get(PhaseOneGame game,string name)=>typeof(PhaseOneGame).GetField(name,Flags).GetValue(game);
        static void Set(PhaseOneGame game,string name,object value)=>typeof(PhaseOneGame).GetField(name,Flags).SetValue(game,value);
        static void Call(PhaseOneGame game,string name)=>typeof(PhaseOneGame).GetMethod(name,Flags).Invoke(game,null);
        public static void Start(string revision)
        {
            SessionState.SetString(Stage+"Revision",revision);
            SessionState.SetBool(Stage+"Background",Application.runInBackground);Application.runInBackground=true;
            SessionState.SetFloat(Stage+"Deadline",(float)EditorApplication.timeSinceStartup+100);
            SessionState.SetString(Stage,"restart");
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Input()
        {
            if(InputState.currentUpdateType!=InputUpdateType.Dynamic || keyboard==null)return;
            InputState.Change(keyboard,held==Key.None?new KeyboardState():new KeyboardState(held));keyboard.MakeCurrent();
        }
        static void Begin(PhaseOneGame game,Key key)
        {
            frames.Clear();lastFrame=-1;changes=preparations=0;lastCursor=(int)Get(game,"menuCursor");
            lastPrepared=(string)Get(game,"preparedIdentity");held=key;started=Time.unscaledTimeAsDouble;
        }
        static void Save(string direction)
        {
            var sorted=new List<double>(frames);sorted.Sort();int n=frames.Count;
            var report=new Report{direction=direction,frames=n,selections=changes,preparations=preparations};
            for(int i=0;i<n;i++){double ms=frames[i];report.mean+=ms;if(i<n/2)report.firstHalfMean+=ms;else report.secondHalfMean+=ms;if(ms>33.333)report.over33ms++;if(ms>100)report.over100ms++;}
            report.mean/=n;report.firstHalfMean/=n/2;report.secondHalfMean/=n-n/2;
            report.p95=sorted[Math.Min(n-1,(int)(n*.95))];report.p99=sorted[Math.Min(n-1,(int)(n*.99))];report.max=sorted[n-1];
            File.WriteAllText(Path.Combine(Folder,SessionState.GetString(Stage+"Revision","")+"-"+direction+".json"),JsonUtility.ToJson(report,true));
        }
        static void End()
        {
            InputSystem.onAfterUpdate-=Input;held=Key.None;
            if(keyboard!=null)InputSystem.RemoveDevice(keyboard);keyboard=null;if(previous!=null)previous.MakeCurrent();previous=null;
            InputSystem.settings.backgroundBehavior=backgroundBehavior;
            Application.runInBackground=SessionState.GetBool(Stage+"Background",false);SessionState.EraseString(Stage);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            string stage=SessionState.GetString(Stage,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Stage+"Deadline",0))throw new TimeoutException(stage);
                if(stage=="restart")
                {if(EditorApplication.isPlayingOrWillChangePlaymode)return;SessionState.SetString(Stage,"warmup");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;
                Application.runInBackground=true;
                EditorApplication.QueuePlayerLoopUpdate();
                var game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(game==null || !(bool)Get(game,"contentReady"))return;
                if(Get(game,"state").ToString()=="Error")throw new InvalidOperationException((string)Get(game,"error"));
                if(stage=="warmup")
                {
                    if(Time.unscaledTimeAsDouble<3)return;
                    var profile=(LocalProfile)Get(game,"profile");var packs=(NativePack[])Get(game,"nativePacks");profile.pack=Array.FindIndex(packs,p=>p.key=="all");
                    Call(game,"RebuildMenuEntries");Call(game,"BackToSongs");Call(game,"SelectMenuEntry",0);
                    backgroundBehavior=InputSystem.settings.backgroundBehavior;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                    previous=Keyboard.current;keyboard=InputSystem.AddDevice<Keyboard>();InputSystem.EnableDevice(keyboard);InputSystem.onAfterUpdate+=Input;
                    Begin(game,Key.DownArrow);SessionState.SetString(Stage,"down");return;
                }
                if(Time.frameCount==lastFrame)return;lastFrame=Time.frameCount;
                if(stage=="down" || stage=="up")
                {
                    frames.Add(Time.unscaledDeltaTime*1000);
                    int cursor=(int)Get(game,"menuCursor");if(cursor!=lastCursor){changes++;lastCursor=cursor;}
                    string prepared=(string)Get(game,"preparedIdentity");if(prepared!=lastPrepared){preparations++;lastPrepared=prepared;}
                    if(Time.unscaledTimeAsDouble-started<20)return;
                    Save(stage);
                    if(changes<200)throw new InvalidOperationException("Held keyboard was not continuously delivered: "+changes+" selections in "+stage);
                    if(stage=="down"){Begin(game,Key.UpArrow);SessionState.SetString(Stage,"up");}
                    else{held=Key.None;started=Time.unscaledTimeAsDouble;SessionState.SetString(Stage,"settle");}
                }
                else if(stage=="settle" && Time.unscaledTimeAsDouble-started>2)
                {File.WriteAllText(Path.Combine(Folder,SessionState.GetString(Stage+"Revision","")+"-done.txt"),"Completed 20 seconds Down and 20 seconds Up using a temporary keyboard through production Update and actual Game rendering; idle preparation resumed. Editor measurements, not Player FPS. No profile save.\n");End();}
            }
            catch(Exception error){File.WriteAllText(Path.Combine(Folder,"menu-perf-error.txt"),error.ToString());End();Debug.LogException(error);}
        }
        static void Call(PhaseOneGame game,string name,int arg)=>typeof(PhaseOneGame).GetMethod(name,Flags).Invoke(game,new object[]{arg});
    }
}
