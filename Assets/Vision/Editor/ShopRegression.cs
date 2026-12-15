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
    public static class ShopRegression
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Key="VoidEternity.ShopAudit";
        static LocalProfile original;
        static byte[] originalBytes;
        static string error;
        static double due;
        static long beforeDaily;
        static readonly List<string> checks=new List<string>();
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","Shop");
        static string Probe=>Path.Combine(Folder,"profile.json");
        static object Get(PhaseOneGame g,string n)=>typeof(PhaseOneGame).GetField(n,Flags).GetValue(g);
        static void Set(PhaseOneGame g,string n,object v)=>typeof(PhaseOneGame).GetField(n,Flags).SetValue(g,v);
        static void Call(PhaseOneGame g,string n,params object[] args)=>typeof(PhaseOneGame).GetMethod(n,Flags).Invoke(g,args);
        static string State(PhaseOneGame g)=>Get(g,"state").ToString();
        static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);checks.Add(message);}
        static ShopRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"result.txt"));checks.Clear();error=null;
            originalBytes=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            Application.logMessageReceived+=OnLog;SessionState.SetString(Key,"restart");
            SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+100);
            SessionState.SetBool(Key+"Background",Application.runInBackground);
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void OnLog(string message,string trace,LogType type)
        {if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)error=message;}
        static void InputUpdate()=>typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        static void Press(PhaseOneGame g,params UnityEngine.InputSystem.Key[] keys)
        {
            var old=Keyboard.current;var device=InputSystem.AddDevice<Keyboard>();
            try{InputSystem.EnableDevice(device);InputUpdate();InputState.Change(device,new KeyboardState(keys),InputUpdateType.Dynamic);device.MakeCurrent();Call(g,"Update");}
            finally{InputSystem.QueueStateEvent(device,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(device);if(old!=null)old.MakeCurrent();}
        }
        static void Next(string stage,double delay=0){SessionState.SetString(Key,stage);due=Time.unscaledTimeAsDouble+delay;}
        static void Capture(string name)
        {
            var target=PixelCanvas.Surface;var before=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=before;UnityEngine.Object.DestroyImmediate(image);}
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
            string stage=SessionState.GetString(Key,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(error!=null)throw new InvalidOperationException(error);
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+"Deadline",0))throw new TimeoutException(stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;Next("load");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow w in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))w.Repaint();
                var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null || !(bool)Get(g,"contentReady"))return;
                if(State(g)=="Error")throw new InvalidOperationException((string)Get(g,"error"));
                File.WriteAllText(Path.Combine(Folder,"progress.txt"),stage+" / "+State(g));
                if(stage=="load")
                {
                    original=(LocalProfile)Get(g,"profile");var packs=(NativePack[])Get(g,"nativePacks");
                    Set(g,"profile",new LocalProfile{pack=Array.FindIndex(packs,p=>p.key=="all")});Set(g,"profileSavePathOverride",Probe);Call(g,"RebuildMenuEntries");
                    Call(g,"OpenMainMenu");Next("main",1.2);return;
                }
                if(PixelCanvas.Surface==null || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(g,"state")) || Time.unscaledTimeAsDouble<due)return;
                var profile=(LocalProfile)Get(g,"profile");var shop=(ShopCatalog)Get(g,"shopCatalog");var first=shop.products[0];
                if(stage=="main")
                {Press(g,UnityEngine.InputSystem.Key.DownArrow);Press(g,UnityEngine.InputSystem.Key.DownArrow);Press(g,UnityEngine.InputSystem.Key.DownArrow);Press(g,UnityEngine.InputSystem.Key.Enter);Next("songs",3);}
                else if(stage=="songs")
                {
                    Check(State(g)=="Shop","Main menu Song Shop opens through the production transition");Capture("01-songs");
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.highResolution&&q.texture!=null&&q.a.x<150&&q.b.x<150),"Song Shop jacket uses the full-resolution drawing path while rotating");
                    var shadow=(Texture2D)((Dictionary<string,Texture2D>)Get(g,"art"))["sp_newstore_jacketbg_0"];
                    Check(shadow.filterMode==FilterMode.Bilinear&&PixelCanvas.RecordedQuads.Count(q=>q.texture==shadow&&q.highResolution&&Mathf.Abs(q.color.a-.3f)<.001f)==2,"Both rotating translucent Shop squares use bilinear sampling at output resolution");
                    Check(((AudioSource)Get(g,"previewAudio")).isPlaying,"Actual original song preview decodes and plays");
                    Press(g,UnityEngine.InputSystem.Key.Enter);Check(profile.points==0 && !profile.shopPurchases.Contains(first.key),"Insufficient funds leave wallet and ownership unchanged");Capture("02-insufficient");
                    profile.points=1000;Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(profile.points==1000-first.cost && profile.shopPurchases.Contains(first.key),"Purchase debits native price exactly once");
                    var saved=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Probe));Check(saved.points==profile.points && saved.shopPurchases.Contains(first.key),"Production ProfileStore writes and reloads purchased ownership with wallet");
                    Next("owned",.2);
                }
                else if(stage=="owned")
                {Capture("03-purchased");Press(g,UnityEngine.InputSystem.Key.Enter);Check(State(g)=="Confirm" && (bool)Get(g,"shopSongFlow"),"Already-purchased song opens actual play confirmation");Next("confirm",1);}
                else if(stage=="confirm")
                {Capture("04-confirm");Set(g,"autoplay",true);Press(g,UnityEngine.InputSystem.Key.Enter);Next("play",3);}
                else if(stage=="play")
                {
                    if(State(g)=="Loading")return;
                    Check(State(g)=="Intro" || State(g)=="Playing","Purchased song loads its actual chart and audio into the gameplay opening");Capture("09-purchased-song-play");
                    var session=(RhythmSession)Get(g,"session");session.Tick(session.EndTime+1,true);Call(g,"Finish");Next("results",2);
                }
                else if(stage=="results")
                {Check(State(g)=="Results","Purchased-song run reaches production Results");Capture("10-purchased-song-results");Press(g,UnityEngine.InputSystem.Key.Enter);Next("shop-return",2);}
                else if(stage=="shop-return")
                {
                    Check(State(g)=="Shop" && profile.points==1000-first.cost,"Production result exit returns to Shop and review autoplay grants no currency");
                    Set(g,"autoplay",false);Press(g,UnityEngine.InputSystem.Key.Enter);Press(g,UnityEngine.InputSystem.Key.Escape);
                    Check(State(g)=="Shop" && profile.points==1000-first.cost,"Cancelling play returns to the Shop without a second debit");
                    Press(g,UnityEngine.InputSystem.Key.DownArrow);Next("save-failure",.8);
                }
                else if(stage=="save-failure")
                {
                    string blocked=Path.Combine(Folder,"not-a-directory");File.WriteAllText(blocked,"probe");Set(g,"profileSavePathOverride",Path.Combine(blocked,"profile.json"));
                    long balance=profile.points;Press(g,UnityEngine.InputSystem.Key.Enter);Check(profile.points==balance && !profile.shopPurchases.Contains(shop.products[1].key) && ((string)Get(g,"shopNotice")).Contains("cancelled"),"Actual disk write failure rolls back the purchase");
                    Capture("05-save-failure");Set(g,"profileSavePathOverride",Probe);Press(g,UnityEngine.InputSystem.Key.RightArrow);Next("outfit",1);
                }
                else if(stage=="outfit")
                {
                    Capture("06-outfits");Check(((AudioSource)Get(g,"shopMusic")).isPlaying && !((AudioSource)Get(g,"previewAudio")).isPlaying,"Outfits plays Shop BGM and stops song preview");
                    profile.points=3000;Press(g,UnityEngine.InputSystem.Key.Enter);Check(profile.points==1000 && profile.shopPurchases.Contains("portrait/satport"),"Original 2000-Point outfit can be purchased");
                    Press(g,UnityEngine.InputSystem.Key.Enter);Check(profile.points==1000,"Owned outfit cannot charge twice");Press(g,UnityEngine.InputSystem.Key.DownArrow);Next("locked",.8);
                }
                else if(stage=="locked")
                {
                    Press(g,UnityEngine.InputSystem.Key.Enter);Check(profile.points==1000 && !profile.shopPurchases.Contains("portrait/satfuture"),"Chapter-locked outfit cannot bypass its condition");Capture("07-locked-outfit");
                    profile.points=2000;Press(g,UnityEngine.InputSystem.Key.RightArrow);Next("daily",1);
                }
                else if(stage=="daily")
                {
                    Capture("08-daily");var daily=(ShopProduct)Get(g,"shopDaily");int discount=(int)Get(g,"shopDiscount");beforeDaily=profile.points;
                    bool owned=ShopLogic.Owned(profile,daily);Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(profile.points==beforeDaily-(owned?0:ShopLogic.Price(daily,discount)),"Daily purchase uses displayed discounted price, including owned protection");
                    var saved=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Probe));Check(saved.shopPurchases.Contains("portrait/satport") && saved.shopPurchases.Contains(first.key),"Later purchases retain previous song and outfit ownership");
                    Press(g,UnityEngine.InputSystem.Key.Escape);Next("return",2.5);
                }
                else if(stage=="return")
                {
                    Check(State(g)=="MainMenu" && !((AudioSource)Get(g,"previewAudio")).isPlaying && !((AudioSource)Get(g,"shopMusic")).isPlaying,"Esc returns to MainMenu and stops Shop audio");
                    profile.points=17370;profile.storyProgress=35;
                    foreach(var p in shop.products)if(!profile.shopPurchases.Contains(p.key))profile.shopPurchases.Add(p.key);
                    Call(g,"OpenShop",false);Next("reference-songs",1);return;
                }
                else if(stage=="reference-songs")
                {
                    Capture("11-reference-songs");
                    Check(((System.Collections.ICollection)Get(g,"shopParticles")).Count>0,"Original depth-50 symbol particles emit behind Shop GUI");
                    Press(g,UnityEngine.InputSystem.Key.DownArrow);Press(g,UnityEngine.InputSystem.Key.DownArrow);Next("reference-above-header",.8);
                }
                else if(stage=="reference-above-header")
                {
                    Capture("14-reference-above-header");
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.highResolution&&q.color.r<.01f&&q.color.g<.01f&&q.color.b<.01f),"Unavailable or owned Shop jacket is a black silhouette");
                    Press(g,UnityEngine.InputSystem.Key.RightArrow);Next("reference-outfits",1);
                }
                else if(stage=="reference-outfits")
                {
                    Capture("12-reference-outfits");Press(g,UnityEngine.InputSystem.Key.RightArrow);
                    var songs=(SongData[])((Catalog)Get(g,"catalog")).songs;
                    var random=Array.Find(songs,s=>s.key=="random");
                    Set(g,"shopDaily",Array.Find(shop.products,p=>p.kind==0 && p.songId==random.id));Set(g,"shopDiscount",27);
                    Next("reference-daily",1);
                }
                else if(stage=="reference-daily")
                {
                    Capture("13-reference-daily");
                    Check(ShopLogic.Price((ShopProduct)Get(g,"shopDaily"),27)==277,"Reference Random Daily fixture shows 380 to 277 Points (27% Off)");
                    byte[] after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                    Check(originalBytes==null?after==null:after!=null && originalBytes.SequenceEqual(after),"Player profile file remains byte-for-byte unchanged");
                    File.WriteAllText(Path.Combine(Folder,"result.txt"),"PASS\n"+string.Join("\n",checks)+"\nAll writes targeted the workspace fixture.\n");End();
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"result.txt"),"FAIL "+stage+"\n"+e);End();}
        }
    }
}
