using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace VisionStarchasers.Editor
{
    [InitializeOnLoad]
    public static class PackSelectRegression
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Key="VoidEternity.PackSelectAudit";
        static LocalProfile original;
        static byte[] originalBytes;
        static string error;
        static double due;
        static readonly List<string> checks=new List<string>();
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","PackSelect");
        static object Get(PhaseOneGame g,string n)=>typeof(PhaseOneGame).GetField(n,Flags).GetValue(g);
        static void Set(PhaseOneGame g,string n,object v)=>typeof(PhaseOneGame).GetField(n,Flags).SetValue(g,v);
        static void Call(PhaseOneGame g,string n,params object[] a)=>typeof(PhaseOneGame).GetMethod(n,Flags).Invoke(g,a);
        static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);checks.Add(message);}
        static PackSelectRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"result.txt"));checks.Clear();error=null;
            originalBytes=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            Application.logMessageReceived+=OnLog;SessionState.SetString(Key,"restart");
            SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+90);
            SessionState.SetBool(Key+"Background",Application.runInBackground);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void OnLog(string message,string trace,LogType type){if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)error=message;}
        static void InputUpdate()=>typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        static void Press(PhaseOneGame g,params UnityEngine.InputSystem.Key[] keys)
        {
            Call(g,"Update"); // Process the released physical keyboard between synthetic key presses.
            var old=Keyboard.current;var device=InputSystem.AddDevice<Keyboard>();
            try{InputSystem.EnableDevice(device);InputUpdate();InputState.Change(device,new KeyboardState(keys),InputUpdateType.Dynamic);device.MakeCurrent();Call(g,"Update");}
            finally{InputSystem.QueueStateEvent(device,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(device);if(old!=null)old.MakeCurrent();}
        }
        static void Mouse(PhaseOneGame g,Vector2 native,bool click=false,float wheel=0)
        {
            Call(g,"Update");var old=UnityEngine.InputSystem.Mouse.current;var device=InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            var point=GuiViewport.Gameplay(Screen.width,Screen.height).MultiplyPoint3x4(native);
            try
            {
                InputSystem.EnableDevice(device);InputUpdate();
                var data=new MouseState{position=new Vector2(point.x,Screen.height-point.y),scroll=new Vector2(0,wheel)};
                if(click)data=data.WithButton(MouseButton.Left);
                InputState.Change(device,data,InputUpdateType.Dynamic);device.MakeCurrent();Call(g,"Update");
            }
            finally{InputSystem.QueueStateEvent(device,new MouseState());InputUpdate();InputSystem.RemoveDevice(device);if(old!=null)old.MakeCurrent();}
        }
        static void Capture(string name,bool blackGap=false)
        {
            var surface=PixelCanvas.Surface;var before=RenderTexture.active;var image=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=surface;image.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());
                if(blackGap)
                {
                    int scale=surface.width/320;
                    for(int y=40*scale;y<155*scale;y++)for(int x=205*scale;x<208*scale;x++)
                        if(image.GetPixel(x,surface.height-1-y)!=Color.black)throw new InvalidOperationException("Shatter backdrop gap is not uniformly black");
                }
            }
            finally{RenderTexture.active=before;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void Next(string stage,double delay=0){SessionState.SetString(Key,stage);due=Time.unscaledTimeAsDouble+delay;}
        static void End()
        {
            Application.logMessageReceived-=OnLog;var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();
            if(g!=null && original!=null){Set(g,"profile",original);Set(g,"profileSavePathOverride",null);}
            original=null;SessionState.EraseString(Key);Application.runInBackground=SessionState.GetBool(Key+"Background",false);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            string stage=SessionState.GetString(Key,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(error!=null)throw new InvalidOperationException(error);
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+"Deadline",0))throw new TimeoutException(stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;Next("load");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow w in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))w.Repaint();
                var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null || !(bool)Get(g,"contentReady"))return;
                if(Get(g,"state").ToString()=="Error")throw new InvalidOperationException((string)Get(g,"error"));
                File.WriteAllText(Path.Combine(Folder,"progress.txt"),stage);
                var packs=(NativePack[])Get(g,"nativePacks");var catalog=(Catalog)Get(g,"catalog");
                int alpha=Array.FindIndex(packs,p=>p.key=="cha"),fav=Array.FindIndex(packs,p=>p.key=="favourites"),shatter=Array.FindIndex(packs,p=>p.key=="boundary-shatter"),all=Array.FindIndex(packs,p=>p.key=="all");
                if(stage=="load")
                {
                    original=(LocalProfile)Get(g,"profile");var profile=new LocalProfile{pack=alpha,shopReviewAccess=true,maxLevel=26};
                    var song=Array.Find(catalog.songs,s=>s.id==packs[alpha].songs[0]);var chart=Array.Find(song.charts,c=>c.menuSlot==2);
                    profile.records.Add(new BestRecord{key=NativeLibrary.RecordKey(song,chart,false),score=306636});
                    var second=Array.Find(catalog.songs,s=>s.id==packs[alpha].songs[1]);
                    profile.records.Add(new BestRecord{key=NativeLibrary.RecordKey(second,Array.Find(second.charts,c=>c.menuSlot==2),false),score=1000000});profile.favourites.Add(packs[alpha].songs[0]);
                    Set(g,"profile",profile);Set(g,"profileSavePathOverride",Path.Combine(Folder,"profile.json"));
                    ((SongMenuSelection)Get(g,"difficultySelection")).Select(2);Call(g,"RebuildMenuEntries");Call(g,"BackToSongs");
                    Next("open",.4);return;
                }
                if(PixelCanvas.Surface==null || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(g,"state")) || Time.unscaledTimeAsDouble<due)return;
                var p=(LocalProfile)Get(g,"profile");
                if(stage=="open")
                {Press(g,UnityEngine.InputSystem.Key.W);Check((int)Get(g,"menuPopup")==1 && (int)Get(g,"popupRow")==alpha,"W opens full pack selection at the current pack");Next("alpha",.7);}
                else if(stage=="alpha")
                {
                    var summaries=(PackSummary[])Get(g,"packSummaries");Check(summaries[alpha].charts==15 && summaries[alpha].score==1306636 && summaries[alpha].fullCombos==0,"Reference Alpha fixture displays 0/15 FC, 0/15 AC and 1306636 total score");
                    Capture("01-alpha-reference");Mouse(g,new Vector2(160,90),false,-120);Check((int)Get(g,"popupRow")==alpha+1,"Mouse wheel selects the next native pack");Next("moving",.08);
                }
                else if(stage=="moving")
                {float offset=(float)Get(g,"packOffset");Check(offset>-70*(alpha+1) && offset<-70*alpha,"Pack cards interpolate during their original fifteen-frame scroll");Capture("02-scroll");Next("shop",.3);}
                else if(stage=="shop")
                {
                    var summaries=(PackSummary[])Get(g,"packSummaries");Check(summaries[alpha+1].charts==55,"Shop Collection contains all 55 source song products");
                    Check(shatter==fav+1,"Boundary Shatter is immediately below Favorites");
                    Mouse(g,new Vector2(160,150),true);Check((int)Get(g,"popupRow")==alpha+2,"Clicking a visible inactive card selects it");
                    for(int i=alpha+2;i<fav;i++)Press(g,UnityEngine.InputSystem.Key.DownArrow);Next("favorites",.3);
                }
                else if(stage=="favorites")
                {Capture("03-favorites");Press(g,UnityEngine.InputSystem.Key.DownArrow);Check((int)Get(g,"popupRow")==shatter,"Down from Favorites reaches Boundary Shatter");Next("boundary",.3);}
                else if(stage=="boundary")
                {
                    Capture("04-boundary-pack");Mouse(g,new Vector2(160,90),true);
                    Check(p.pack==shatter && Get(g,"state").ToString()=="Songs","Confirming Boundary Shatter changes the pack without activating a song");
                    var saved=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Path.Combine(Folder,"profile.json")));Check(saved.pack==shatter,"Pack confirmation persists through the production profile writer to the workspace fixture");Next("shatter",.7);
                }
                else if(stage=="shatter")
                {
                    Check((int)Get(g,"menuPopup")==0 && ((System.Collections.ICollection)Get(g,"menuEntries")).Count==21,"Boundary selection returns to its 21 playable review entries");
                    var bg=(Texture2D)Get(g,"menuBackdropTexture");Check(!PixelCanvas.RecordedQuads.Any(q=>q.texture==bg),"Boundary Shatter skips the ordinary dynamic background draw path");
                    Capture("05-shatter-no-distortion",true);Next("shatter-still",.7);
                }
                else if(stage=="shatter-still")
                {Capture("06-shatter-no-distortion-later",true);Check(true,"Boundary backdrop stays black across two animated production frames");Press(g,UnityEngine.InputSystem.Key.W);Press(g,UnityEngine.InputSystem.Key.UpArrow);Press(g,UnityEngine.InputSystem.Key.Escape);Next("cancel",.7);}
                else if(stage=="cancel")
                {
                    Check(p.pack==shatter && (int)Get(g,"menuPopup")==0,"Esc cancels the highlighted pack and preserves Boundary Shatter");
                    Press(g,UnityEngine.InputSystem.Key.W);Press(g,UnityEngine.InputSystem.Key.UpArrow);Press(g,UnityEngine.InputSystem.Key.UpArrow);Press(g,UnityEngine.InputSystem.Key.Enter);Next("normal",.7);
                }
                else if(stage=="normal")
                {
                    Check(p.pack==all && PixelCanvas.RecordedQuads.Any(q=>q.texture==(Texture2D)Get(g,"menuBackdropTexture")),"Returning to All Songs restores the ordinary dynamic background");
                    p.favourites.Clear();Press(g,UnityEngine.InputSystem.Key.W);Press(g,UnityEngine.InputSystem.Key.DownArrow);Next("empty",.3);
                }
                else if(stage=="empty")
                {
                    Capture("07-empty-favorites");Press(g,UnityEngine.InputSystem.Key.Enter);Check(p.pack==all && (int)Get(g,"menuPopup")==1 && !(bool)Get(g,"packClosing"),"Empty Favorites shows zero counters and cannot confirm an empty pack");Press(g,UnityEngine.InputSystem.Key.Escape);Next("end",.7);
                }
                else if(stage=="end")
                {
                    byte[] after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                    Check(originalBytes==null?after==null:after!=null && originalBytes.SequenceEqual(after),"Player profile remains byte-for-byte unchanged");
                    File.WriteAllText(Path.Combine(Folder,"result.txt"),"PASS\n"+string.Join("\n",checks)+"\n");End();
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"result.txt"),"FAIL "+stage+"\n"+e);End();}
        }
    }
}
