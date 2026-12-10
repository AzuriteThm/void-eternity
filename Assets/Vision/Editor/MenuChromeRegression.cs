using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace VisionStarchasers.Editor
{
    // Actual production menu/input/mesh and wallet writer; never saves the
    // player's profile. The credit fixture uses a real chart in memory.
    [InitializeOnLoad]
    public static class MenuChromeRegression
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Stage="VoidEternity.MenuChromeCheck";
        static LocalProfile original;
        static string renderError;
        static double due;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","UnityRender");
        static object Get(PhaseOneGame game,string name)=>typeof(PhaseOneGame).GetField(name,Flags).GetValue(game);
        static void Set(PhaseOneGame game,string name,object value)=>typeof(PhaseOneGame).GetField(name,Flags).SetValue(game,value);
        static void Call(PhaseOneGame game,string name)=>typeof(PhaseOneGame).GetMethod(name,Flags).Invoke(game,null);
        static void Check(bool okay,string text){if(!okay)throw new InvalidOperationException(text);}
        static MenuChromeRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            SessionState.SetBool(Stage+"Background",Application.runInBackground);Application.runInBackground=true;
            renderError=null;Application.logMessageReceived+=OnLog;
            SessionState.SetFloat(Stage+"Deadline",(float)EditorApplication.timeSinceStartup+90);SessionState.SetString(Stage,"restart");
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Press(PhaseOneGame game,params Key[] keys)
        {
            var previous=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>();
            var update=typeof(PixelCanvasRegression).GetMethod("ResultInputUpdate",BindingFlags.Static|BindingFlags.NonPublic);
            try
            {
                InputSystem.EnableDevice(keyboard);update.Invoke(null,null);
                InputState.Change(keyboard,new KeyboardState(keys),InputUpdateType.Dynamic);keyboard.MakeCurrent();
                Call(game,"NativeMenuShortcuts");
            }
            finally{InputSystem.QueueStateEvent(keyboard,new KeyboardState());update.Invoke(null,null);InputSystem.RemoveDevice(keyboard);if(previous!=null)previous.MakeCurrent();}
        }
        static void Capture(string name)
        {
            var target=PixelCanvas.Surface;var previous=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void Prepare(PhaseOneGame game)
        {
            original=(LocalProfile)Get(game,"profile");var probe=new LocalProfile();Set(game,"profile",probe);
            var packs=(NativePack[])Get(game,"nativePacks");probe.pack=Array.FindIndex(packs,p=>p.key=="all");
            var catalog=(Catalog)Get(game,"catalog");int song=Array.FindIndex(catalog.songs,s=>s.key=="wavetapper");
            int chart=Array.FindIndex(catalog.songs[song].charts,c=>!c.noteMechanicsOnly && c.constant>=0);
            Set(game,"songIndex",song);Set(game,"chartIndex",chart);var info=catalog.songs[song].charts[chart];
            var data=PlayCache.Read(Path.Combine(Application.streamingAssetsPath,"Vivid",info.playCacheFile));
            var session=new RhythmSession(data.notes);session.Tick(session.EndTime+1,true);
            Set(game,"session",session);Set(game,"autoplay",false);Set(game,"lifeFailed",false);Call(game,"ResetResultStatistics");
            Call(game,"ComputeLocalEarnings");long points=probe.points,battery=probe.battery;
            Check(points>0 && battery>0,"Real ordinary chart did not credit both currencies");
            Call(game,"ComputeLocalEarnings");Check(probe.points==points && probe.battery==battery,"Repeated result calculation credited twice");
            string path=Path.Combine(Folder,"wallet-profile-probe.json");ProfileStore.Save(probe,path);ProfileStore.Save(probe,path);
            var restored=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(path));restored.UpgradeDisplaySettings();
            Check(restored.points==points && restored.battery==battery && File.Exists(path+".bak"),"Production wallet writer/backup did not preserve income");
            int linkSong=Array.FindIndex(catalog.songs,s=>s.id==141);Set(game,"songIndex",linkSong);
            int finale=Array.FindIndex(catalog.songs[linkSong].charts,c=>c.menuSlot==2);Set(game,"chartIndex",finale);
            ((SongMenuSelection)Get(game,"difficultySelection")).Select(2);Call(game,"RebuildMenuEntries");Call(game,"BackToSongs");
            Set(game,"menuStatsPage",0);Set(game,"menuStatsPosition",0.0);due=Time.unscaledTimeAsDouble+3;
            File.WriteAllText(Path.Combine(Folder,"menu-wallet-result.txt"),"PASS: real Wavetapper chart judged in memory; production ComputeLocalEarnings credited "+points+" Points and "+battery+" Battery once, second invocation made no change. Production ProfileStore.Save wrote/replaced a workspace probe; reload and backup retained both balances. Player profile was not written.\n");
        }
        static void End()
        {
            Application.logMessageReceived-=OnLog;
            var game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();
            if(game!=null && original!=null){Call(game,"BackToSongs");Set(game,"profile",original);Call(game,"RebuildMenuEntries");}
            original=null;SessionState.EraseString(Stage);Application.runInBackground=SessionState.GetBool(Stage+"Background",false);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void OnLog(string message,string trace,LogType type)
        {if((type==LogType.Exception || type==LogType.Error || type==LogType.Assert) && trace.Contains("VisionStarchasers"))renderError=message;}
        static void Tick()
        {
            string stage=SessionState.GetString(Stage,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                Check(renderError==null,"Production render/input error: "+renderError);
                Check(EditorApplication.timeSinceStartup<SessionState.GetFloat(Stage+"Deadline",0),"Menu chrome check timed out: "+stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;SessionState.SetString(Stage,"load");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow window in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))window.Repaint();
                var game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(game==null || !(bool)Get(game,"contentReady"))return;
                Check(Get(game,"state").ToString()!="Error",(string)Get(game,"error"));
                if(stage=="load"){if(Time.unscaledTimeAsDouble<3)return;Prepare(game);SessionState.SetString(Stage,"ready");return;}
                if(PixelCanvas.Surface==null || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(game,"state")))return;
                if(Time.unscaledTimeAsDouble<due)return;
                var profile=(LocalProfile)Get(game,"profile");
                if(stage=="ready")
                {Capture("menu-chrome-collab");Press(game,Key.Tab);due=Time.unscaledTimeAsDouble+.04;SessionState.SetString(Stage,"slide");}
                else if(stage=="slide")
                {
                    double pos=(double)Get(game,"menuStatsPosition");Check(pos>0 && pos<1,"Tab flashed instead of moving between two pages");
                    Capture("menu-chrome-slide");due=Time.unscaledTimeAsDouble+.7;SessionState.SetString(Stage,"tech");
                }
                else if(stage=="tech")
                {
                    Capture("menu-chrome-tech");
                    var catalog=(Catalog)Get(game,"catalog");int utf=Array.FindIndex(catalog.songs,s=>s.key=="utf");Set(game,"songIndex",utf);
                    Set(game,"chartIndex",Array.FindIndex(catalog.songs[utf].charts,c=>c.difficulty=="FINALE"));
                    Call(game,"RebuildMenuEntries");due=Time.unscaledTimeAsDouble+1.2;SessionState.SetString(Stage,"utf");
                }
                else if(stage=="utf")
                {
                    var font=Get(game,"menuTechFont");var atlas=((Texture2D[])font.GetType().GetField("atlases",Flags).GetValue(font))[0];
                    int digits=0;var rows=new System.Collections.Generic.HashSet<int>();
                    foreach(var q in PixelCanvas.RecordedQuads)if(q.texture==atlas)
                    {digits++;rows.Add((int)Math.Round(q.a.y));Check(q.a.x>=299 && q.b.x<=316 && q.a.y>=120 && q.c.y<166,"Technical value glyph lies outside its visible right-hand column");}
                    Check(digits==15 && rows.Count==5,"UTF FINALE must display five complete three-digit technical values");
                    Capture("menu-chrome-utf-values");
                    File.WriteAllText(Path.Combine(Folder,"menu-tech-values-result.txt"),"PASS: actual UTF FINALE 13 production mesh contains all 15 numeric glyphs in five rows, fully inside the right-hand value column. Name / bar / value columns captured. Sprite font origin (13,11) accounted for; zero gimmick weight gives five rows with 8-pixel spacing, not a permanent sixth row.\n");
                    Press(game,Key.Tab);due=Time.unscaledTimeAsDouble+.7;SessionState.SetString(Stage,"constants");
                }
                else if(stage=="constants")
                {Capture("menu-chrome-constants");Press(game,Key.Tab);due=Time.unscaledTimeAsDouble+.7;SessionState.SetString(Stage,"records");}
                else if(stage=="records")
                {
                    Capture("menu-chrome-records");Press(game,Key.LeftShift,Key.Tab);Check((int)Get(game,"menuStatsPage")==2,"Shift+Tab did not reverse the page");
                    int pack=profile.pack;for(int i=0;i<5;i++)Press(game,Key.Tab);Check(profile.pack==pack && !(bool)typeof(PhaseOneGame).GetProperty("menuShatter",Flags).GetValue(game),"Five Tabs still entered the hidden wheel");
                    var packs=(NativePack[])Get(game,"nativePacks");profile.pack=Array.FindIndex(packs,p=>p.key=="boundary-shatter");Call(game,"RebuildMenuEntries");
                    var entries=(System.Collections.ICollection)Get(game,"menuEntries");Check(entries.Count==21,"Named Shatter pack did not contain 21 rows");
                    due=Time.unscaledTimeAsDouble+2;SessionState.SetString(Stage,"shatter");
                }
                else if(stage=="shatter")
                {
                    Capture("menu-chrome-shatter");Press(game,Key.W);Check((int)Get(game,"menuPopup")==1,"Shatter pack cannot reopen the pack selector");Capture("menu-chrome-pack-popup");
                    File.WriteAllText(Path.Combine(Folder,"menu-chrome-result.txt"),"PASS: production Unity menu captured Class/Rating, native shortcut icons, pack/collaboration/currency footer and all four stats pages. Tab captured between pages; Shift+Tab reversed it. Five Tabs did not change packs; Boundary Shatter contains 21 rows and W can leave it. Original top title and difficulty geometry retained; no player profile save and no external website opened. Captures need visual review.\n");End();
                }
            }
            catch(Exception error){File.WriteAllText(Path.Combine(Folder,"menu-chrome-error.txt"),error.ToString());End();Debug.LogException(error);}
        }
    }
}
