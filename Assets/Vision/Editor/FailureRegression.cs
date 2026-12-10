using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    // Opt-in real Play check. A real missed note triggers the production gauge.
    // Autoplay is enabled AFTER capture of death, before result persistence.
    [InitializeOnLoad]
    public static class FailureRegression
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Stage="VoidEternity.FailureCheck";
        static double frozenTime;
        static int frozenResolved,oldGauge;
        static double nextDiagnostic;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","UnityRender");
        static FailureRegression(){EditorApplication.update+=Tick;}
        static object Get(PhaseOneGame game,string name)=>typeof(PhaseOneGame).GetField(name,Flags).GetValue(game);
        static void Set(PhaseOneGame game,string name,object value)=>typeof(PhaseOneGame).GetField(name,Flags).SetValue(game,value);
        static void Call(PhaseOneGame game,string name)=>typeof(PhaseOneGame).GetMethod(name,Flags).Invoke(game,null);
        static void State(PhaseOneGame game,string name)
        {var field=typeof(PhaseOneGame).GetField("state",Flags);field.SetValue(game,Enum.Parse(field.FieldType,name));}
        static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        public static void Validate()
        {
            Directory.CreateDirectory(Folder);PixelCanvasRegression.Run("failure");
            EditorApplication.isPaused=false;
            SessionState.SetBool(Stage+"Background",Application.runInBackground);
            Application.runInBackground=true;
            SessionState.SetFloat(Stage+"Deadline",(float)EditorApplication.timeSinceStartup+90);
            SessionState.SetString(Stage,"restart");
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Capture(string name)
        {
            // Use the actual final canvas, not a replacement drawing implementation.
            var target=PixelCanvas.Surface;var previous=RenderTexture.active;
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void Tick()
        {
            string stage=SessionState.GetString(Stage,"");if(stage=="" || EditorApplication.isCompiling)return;
            try
            {
                Check(EditorApplication.timeSinceStartup<SessionState.GetFloat(Stage+"Deadline",0),"Death Play check timed out");
                if(stage=="restart")
                {if(EditorApplication.isPlayingOrWillChangePlaymode)return;SessionState.SetString(Stage,"load");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;
                Application.runInBackground=true;
                EditorApplication.QueuePlayerLoopUpdate();
                var game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(game==null || !(bool)Get(game,"contentReady"))return;
                foreach(EditorWindow window in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))window.Repaint();
                string screen=Get(game,"state").ToString();var profile=(LocalProfile)Get(game,"profile");
                if(EditorApplication.timeSinceStartup>=nextDiagnostic)
                {
                    nextDiagnostic=EditorApplication.timeSinceStartup+1;
                    var active=(RhythmSession)Get(game,"session");var gauge=(DecryptionGauge)Get(game,"gauge");
                    File.WriteAllText(Path.Combine(Folder,"failure-progress.txt"),stage+" / "+screen+" paused="+EditorApplication.isPaused+" frame="+PixelCanvas.LastCompletedFrameTag+" dsp="+AudioSettings.dspTime+" start="+Get(game,"startDsp")+" time="+Time.unscaledTimeAsDouble+" resolved="+active?.Resolved+" health="+gauge?.Health+" auto="+Get(game,"autoplay"));
                }
                if(stage=="load")
                {
                    var catalog=(Catalog)Get(game,"catalog");int song=Array.FindIndex(catalog.songs,s=>s.key=="wavetapper");
                    Check(song>=0,"Real ordinary chart fixture is missing");
                    Set(game,"songIndex",song);Set(game,"chartIndex",0);
                    ((SongMenuSelection)Get(game,"difficultySelection")).Select(0);Call(game,"RebuildMenuEntries");
                    oldGauge=profile.gaugeMode;profile.gaugeMode=3;Set(game,"autoplay",false);
                    Call(game,"Begin");SessionState.SetString(Stage,"intro");
                }
                else if(stage=="intro" && screen=="Intro")
                {
                    var session=(RhythmSession)Get(game,"session");double first=double.PositiveInfinity;
                    foreach(var note in session.Notes)first=Math.Min(first,note.Data.time);
                    ((AudioSource)Get(game,"music")).Stop();((AudioSource)Get(game,"transitionSound")).Stop();
                    Set(game,"openingVisible",false);Set(game,"startDsp",AudioSettings.dspTime-first-1.5);
                    State(game,"Playing");Call(game,"Update");SessionState.SetString(Stage,"miss");
                }
                else if(stage=="miss" && screen=="GaugeFailed" && PixelCanvas.LastCompletedFrameTag==Convert.ToInt32(Get(game,"state")))
                {
                    var session=(RhythmSession)Get(game,"session");
                    Check(session.Counts[4]>0 && !session.Finished,"Death must come from a real missed note in a partial chart");
                    frozenTime=(double)Get(game,"gameplayFrameTime");frozenResolved=session.Resolved;
                    Check(!((AudioSource)Get(game,"music")).isPlaying,"Song music continued after death");
                    SessionState.SetString(Stage,"hold");
                }
                else if(stage=="hold" && Time.unscaledTimeAsDouble-(double)Get(game,"failureOpened")>=1)
                {
                    Check(screen=="GaugeFailed","Death left its hold too early");CheckFrozen(game);
                    Capture("failure-hold");Set(game,"autoplay",true); // No earnings or profile writes.
                    SessionState.SetString(Stage,"diamond");
                }
                else if(stage=="diamond" && screen=="Finishing" && AudioSettings.dspTime-(double)Get(game,"finishDsp")>=.35 && PixelCanvas.LastCompletedFrameTag==Convert.ToInt32(Get(game,"state")))
                {CheckFrozen(game);Capture("failure-diamond");SessionState.SetString(Stage,"results");}
                else if(stage=="results" && screen=="Results" && AudioSettings.dspTime-(double)Get(game,"finishDsp")>=1.5 && PixelCanvas.LastCompletedFrameTag==Convert.ToInt32(Get(game,"state")))
                {
                    CheckFrozen(game);Capture("failure-results");
                    profile.gaugeMode=oldGauge;Call(game,"BackToSongs");
                    File.WriteAllText(Path.Combine(Folder,"failure-flow-result.txt"),"PASS: real chart miss triggered Ultimate death through production Update; music stopped, partial chart/clock stayed frozen through the natural 2.5-second hold and red diamond, automatic result handoff and reveal completed. Background Play enabled for the hidden Editor; death/result clocks were not overwritten. Autoplay enabled only after death capture to prevent earnings/profile writes.\n");
                    Application.runInBackground=SessionState.GetBool(Stage+"Background",false);
                    SessionState.EraseString(Stage);EditorApplication.ExitPlaymode();
                }
                else if(screen=="Error")throw new InvalidOperationException((string)Get(game,"error"));
            }
            catch(Exception error)
            {File.WriteAllText(Path.Combine(Folder,"failure-flow-result.txt"),"FAILED: "+error);Application.runInBackground=SessionState.GetBool(Stage+"Background",false);SessionState.EraseString(Stage);if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();Debug.LogException(error);}
        }
        static void CheckFrozen(PhaseOneGame game)
        {
            Check((double)Get(game,"gameplayFrameTime")==frozenTime,"Gameplay clock moved after death");
            Check(((RhythmSession)Get(game,"session")).Resolved==frozenResolved,"Partial chart kept judging after death");
        }
    }
}
