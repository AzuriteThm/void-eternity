using System;
using System.Collections;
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
    // Exercises the production list, renderer, keyboard and Begin entry point.
    [InitializeOnLoad] public static class LockedSongRegression
    {
        const string Key="VoidEternity.LockedSongAudit";
        const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","LockedSongs");
        static readonly List<string> checks=new List<string>();
        static LocalProfile original;static byte[] playerBefore;static string error;static double due;static int encoreId,shopId;
        static string temporaryProgress;
        static object Get(PhaseOneGame g,string n)=>typeof(PhaseOneGame).GetField(n,Flags).GetValue(g);
        static void Set(PhaseOneGame g,string n,object v)=>typeof(PhaseOneGame).GetField(n,Flags).SetValue(g,v);
        static object Call(PhaseOneGame g,string n,params object[] a)=>typeof(PhaseOneGame).GetMethod(n,Flags).Invoke(g,a);
        static void State(PhaseOneGame g,string value){var f=typeof(PhaseOneGame).GetField("state",Flags);f.SetValue(g,Enum.Parse(f.FieldType,value));}
        static string State(PhaseOneGame g)=>Get(g,"state").ToString();
        static LocalProfile Profile(PhaseOneGame g)=>(LocalProfile)Get(g,"profile");
        static string ProgressSnapshot(LocalProfile p)=>p.storyProgress+"|"+p.highestClass+"|"+p.stargazersUnlocked+"|"+p.points+"|"+p.battery+"|"+p.pointsCapacity+"|"+p.batteryCapacity+"|"+p.shopPointsSpent+"|"+string.Join(",",p.shopPurchases)+"|"+JsonUtility.ToJson(p.soundscan)+"|"+string.Join(";",p.shopSoundscanProgress.Select(r=>JsonUtility.ToJson(r)))+"|"+string.Join(";",p.records.Select(r=>JsonUtility.ToJson(r)));
        static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);checks.Add(message);}
        static void Next(string stage,double delay=0){SessionState.SetString(Key,stage);due=EditorApplication.timeSinceStartup+delay;}
        static LockedSongRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"unity-result.txt"));checks.Clear();error=null;original=null;
            playerBefore=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            SessionState.SetBool(Key+"Background",Application.runInBackground);SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+120);
            Application.logMessageReceived+=OnLog;Next("restart");if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void OnLog(string message,string trace,LogType type){if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)error=message;}
        static void InputUpdate()=>typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        static void Press(PhaseOneGame g,params UnityEngine.InputSystem.Key[] keys)
        {
            Call(g,"Update");var old=Keyboard.current;var device=InputSystem.AddDevice<Keyboard>();
            try{InputSystem.EnableDevice(device);InputUpdate();InputState.Change(device,new KeyboardState(keys),InputUpdateType.Dynamic);device.MakeCurrent();Call(g,"Update");}
            finally{InputSystem.QueueStateEvent(device,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(device);if(old!=null)old.MakeCurrent();}
        }
        static IList Rows(PhaseOneGame g)=>(IList)Get(g,"menuEntries");
        static int SongIndex(object row)=>(int)row.GetType().GetField("song").GetValue(row);
        static void Select(PhaseOneGame g,int id,int slot)
        {
            ((SongMenuSelection)Get(g,"difficultySelection")).Select(slot);Call(g,"RebuildMenuEntries");
            var catalog=(Catalog)Get(g,"catalog");int chosen=-1;
            for(int i=0;i<Rows(g).Count;i++)if(catalog.songs[SongIndex(Rows(g)[i])].id==id){chosen=i;break;}
            Check(chosen>=0,"Locked or unlocked song "+id+" exists in the production list at difficulty "+slot);
            Call(g,"SelectMenuEntry",chosen);Set(g,"menuScroll",(double)chosen);
        }
        static PixelCanvas.Quad[] Masks(PhaseOneGame g)
        {
            var texture=((Dictionary<string,Texture2D>)Get(g,"art"))["sp_songselect_track_2"];
            return PixelCanvas.RecordedQuads.Where(q=>q.texture==texture).ToArray();
        }
        static void Capture(string file,bool maskPixels=false)
        {
            var rt=PixelCanvas.Surface;var previous=RenderTexture.active;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,file+".png"),image.EncodeToPNG());
                if(maskPixels)
                {
                    int scale=rt.width/320;Func<int,int,int> red=(x,y)=>((Color32)image.GetPixel(x*scale,rt.height-1-y*scale)).r;
                    Check(Math.Abs(red(104,91)-26)<=3,"Selected card rim is darkened to native 10% brightness");
                    Check(Math.Abs(red(104,117)-128)<=3,"Inactive locked card rim retains native 50% brightness");
                    Check(red(104,65)>=250,"Unlocked card rim stays white");
                }
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void End()
        {
            Application.logMessageReceived-=OnLog;var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();
            if(g!=null && original!=null){Set(g,"profile",original);Set(g,"profileSavePathOverride",null);}
            original=null;SessionState.EraseString(Key);Application.runInBackground=SessionState.GetBool(Key+"Background",false);if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            string stage=SessionState.GetString(Key,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(error!=null)throw new InvalidOperationException(error);
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+"Deadline",0))throw new TimeoutException(stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;Next("ready");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow w in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))w.Repaint();
                var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null || !(bool)Get(g,"contentReady"))return;
                if(State(g)=="Error")throw new InvalidOperationException((string)Get(g,"error"));
                File.WriteAllText(Path.Combine(Folder,"unity-progress.txt"),stage+" / "+State(g));if(EditorApplication.timeSinceStartup<due)return;
                var catalog=(Catalog)Get(g,"catalog");
                if(stage=="ready")
                {
                    original=Profile(g);Check(original.version==DefaultBindings.ProfileVersion && !original.shopReviewAccess,"Production profile load retires the legacy review flag without granting purchases");
                    var p=new LocalProfile{version=7,shopReviewAccess=true,points=2299};Set(g,"profile",p);Set(g,"profileSavePathOverride",Path.Combine(Folder,"fixture-profile.json"));Call(g,"LoadNativePacks");
                    var packs=(NativePack[])Get(g,"nativePacks");p.pack=Array.FindIndex(packs,t=>t.key=="favourites");
                    var encore=catalog.songs.First(s=>s.soundscanUnlocks.Any(r=>r.encore) && !s.soundscanUnlocks.Any(r=>!r.encore));encoreId=encore.id;
                    if(!string.IsNullOrEmpty(encore.shopKey))p.shopPurchases.Add(encore.shopKey);
                    var options=catalog.songs.Single(s=>s.key=="options");shopId=options.id;
                    p.records.Add(new BestRecord{key=NativeLibrary.RecordKey(options,options.charts.Single(c=>NativeLibrary.Slot(c)==2),false),score=1007508});
                    foreach(int id in new[]{130,183}){string key=catalog.songs.Single(s=>s.id==id).shopKey;if(!string.IsNullOrEmpty(key))p.shopPurchases.Add(key);}
                    p.favourites.AddRange(new[]{130,183,133,110,109,encoreId,shopId});
                    ((SystemOptionCatalog)Get(g,"systemOptionCatalog")).Initialize(p);
                    Call(g,"RebuildMenuEntries");Call(g,"BackToSongs");Set(g,"mainTransition",false);State(g,"Songs");Select(g,133,2);
                    temporaryProgress=ProgressSnapshot(p);Call(g,"SetOption",37,1d);Next("temporary-visible",1);
                }
                else if(stage=="temporary-visible")
                {
                    Capture("00-temporary-access");Check(!Masks(g).Any(q=>Math.Abs(q.a.y-90)<.01),"Unlock All Songs removes the selected Soundscan lock mask immediately");
                    Check(NativeLibrary.IsPlayable(Profile(g),catalog.songs.Single(s=>s.id==shopId),catalog.songs.Single(s=>s.id==shopId).charts[0]),"The same preference permits the unpurchased Shop song");
                    Check(JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Path.Combine(Folder,"fixture-profile.json"))).Option(37)==1,"The accessibility preference is persisted through the production save path");
                    Call(g,"OpenSongConfirm");Check(State(g)=="Confirm","Temporary Soundscan permission reaches the production confirmation guard");Call(g,"Begin");Next("temporary-playing");
                }
                else if(stage=="temporary-playing")
                {
                    if(State(g)!="Intro"&&State(g)!="Playing")return;
                    Check(catalog.songs[(int)Get(g,"songIndex")].id==133&&Get(g,"wholeIc")!=null,"Temporarily accessible song loads its real chart and full IC player");
                    Check(ProgressSnapshot(Profile(g))==temporaryProgress,"Temporary play does not complete story, award EP, grant purchases or replace scores");
                    Call(g,"BackToSongs");Call(g,"SetOption",37,0d);Next("masked",1);
                }
                else if(stage=="masked")
                {
                    var masks=Masks(g);Check(masks.Length>=3,"Both selected and inactive Soundscan cards receive complete-card masks");
                    Check(masks.All(q=>Math.Abs(q.b.x-q.a.x-199)<.01 && Math.Abs(q.d.y-q.a.y-23)<.01 && q.clip.xMax<=207),"Masks cover the card, including artwork and difficulty, without covering the right jacket");
                    Capture("01-soundscan-locked",true);
                    Check(((AudioSource)Get(g,"previewAudio")).isPlaying,"Locked songs still play their normal preview");
                    int preparation=(int)Get(g,"audioPreparationTicket");Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(State(g)=="Songs" && (int)Get(g,"audioPreparationTicket")==preparation,"Locked Soundscan song ignores Enter without opening options or preparing audio");Next("blocked",.6);
                }
                else if(stage=="blocked")
                {
                    int ticket=(int)Get(g,"loadTicket");Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(State(g)=="Songs" && (int)Get(g,"loadTicket")==ticket,"Repeated Enter leaves the locked chart in the song list without loading");
                    Call(g,"OpenSongConfirm");Check(State(g)=="Songs","The selected-card mouse action shares the locked confirmation guard");
                    Press(g,UnityEngine.InputSystem.Key.F8);Press(g,UnityEngine.InputSystem.Key.Enter);Call(g,"Begin");
                    Check(State(g)=="Songs" && (int)Get(g,"loadTicket")==ticket,"F8 autoplay and direct Begin cannot bypass ownership");
                    Set(g,"autoplay",false);Select(g,encoreId,0);Press(g,UnityEngine.InputSystem.Key.Enter);Press(g,UnityEngine.InputSystem.Key.Digit4);
                    Check(NativeLibrary.Slot(catalog.songs[(int)Get(g,"songIndex")].charts[(int)Get(g,"chartIndex")])==3,"Confirmation can focus a locked Encore");
                    Press(g,UnityEngine.InputSystem.Key.Enter);Check(State(g)=="Confirm" && (int)Get(g,"loadTicket")==ticket,"Switching from an unlocked base difficulty to locked Encore cannot start play");
                    Press(g,UnityEngine.InputSystem.Key.Digit1);var s=catalog.songs[(int)Get(g,"songIndex")];Check(NativeLibrary.IsPlayable(Profile(g),s,s.charts[(int)Get(g,"chartIndex")]),"Switching back to Opening is playable independently of its Encore lock");
                    Call(g,"CloseSongConfirm");Select(g,shopId,2);Next("shop",.6);
                }
                else if(stage=="shop")
                {
                    Capture("02-shop-locked");Check(Masks(g).Any(q=>Math.Abs(q.a.y-90)<.01),"Played but unpurchased Options is masked even with the old review flag still true");
                    var options=catalog.songs.Single(s=>s.id==shopId);Check(Profile(g).Find(NativeLibrary.RecordKey(options,options.charts.Single(c=>NativeLibrary.Slot(c)==2),false)).score==1007508,"Options' existing SS+ record is retained under the purchase mask");
                    Press(g,UnityEngine.InputSystem.Key.Enter);int ticket=(int)Get(g,"loadTicket");Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(State(g)=="Songs" && (int)Get(g,"loadTicket")==ticket,"Unpurchased Shop song ignores both Enter presses without opening options");
                    int songIndex=(int)Get(g,"songIndex"),chartIndex=(int)Get(g,"chartIndex");var shop=(ShopCatalog)Get(g,"shopCatalog");
                    foreach(var item in shop.products.Where(t=>t.kind==0 && !ShopLogic.Owned(Profile(g),t)))
                    {
                        int si=Array.FindIndex(catalog.songs,s=>s.id==item.songId);Set(g,"songIndex",si);
                        for(int c=0;c<catalog.songs[si].charts.Length;c++)
                        {
                            Set(g,"chartIndex",c);Call(g,"Begin");
                            Call(g,"OpenSongConfirm");
                            Check(State(g)=="Songs" && (int)Get(g,"loadTicket")==ticket,"All unpurchased Shop charts reject options and Begin despite legacy review access: "+item.title+"/"+catalog.songs[si].charts[c].difficulty);
                        }
                    }
                    Set(g,"songIndex",songIndex);Set(g,"chartIndex",chartIndex);Call(g,"OpenShop",false);
                    Set(g,"shopSongCursor",Array.FindIndex((ShopProduct[])Get(g,"shopSongs"),t=>t.songId==shopId));Next("options-shop",.6);
                }
                else if(stage=="options-shop")
                {
                    Capture("04-options-shop-unpurchased");var shop=(ShopCatalog)Get(g,"shopCatalog");var item=shop.products.Single(t=>t.kind==0 && t.songId==shopId);
                    Check(!ShopLogic.Owned(Profile(g),item),"The Shop also reports Options as unpurchased before payment");
                    long balance=Profile(g).points;Call(g,"ActivateShop");Check(ShopLogic.Owned(Profile(g),item) && Profile(g).points==balance-item.cost,"Buying Options in the real Shop debits 150 Points and grants ownership");
                    var loaded=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Path.Combine(Folder,"fixture-profile.json")));loaded.UpgradeDisplaySettings();loaded.version=DefaultBindings.ProfileVersion;Set(g,"profile",loaded);
                    Check(!loaded.shopReviewAccess && loaded.shopPurchases.Contains(item.key) && loaded.points==balance-item.cost && loaded.records.Any(r=>r.score==1007508),"Fixture reload clears the old bypass while retaining payment, Options ownership and its old score");
                    Call(g,"BackToSongs");Select(g,shopId,2);Next("options-purchased",.6);
                }
                else if(stage=="options-purchased")
                {
                    Capture("05-options-purchased");Check(!Masks(g).Any(q=>Math.Abs(q.a.y-90)<.01),"Options loses its mask after purchase and reload");
                    Select(g,133,2);int count=Rows(g).Count,cursor=(int)Get(g,"menuCursor");
                    var song=catalog.songs.Single(s=>s.id==133);foreach(var r in song.soundscanUnlocks)Profile(g).shopSoundscanProgress.Add(new ShopProgress{map=r.map,points=r.ep});
                    Call(g,"RebuildMenuEntries");Check(Rows(g).Count==count && (int)Get(g,"menuCursor")==cursor,"Actual unlock retains the selected row and full list membership");Next("unlocked",.6);
                }
                else if(stage=="unlocked")
                {
                    Capture("03-soundscan-unlocked");Check(!Masks(g).Any(q=>Math.Abs(q.a.y-90)<.01),"Earned EP removes the selected mask in the production renderer");
                    Select(g,shopId,2);Press(g,UnityEngine.InputSystem.Key.Enter);Press(g,UnityEngine.InputSystem.Key.Enter);Check(State(g)!="Confirm","Purchased Options starts normal loading after migration and reload");Next("playing");
                }
                else if(stage=="playing")
                {
                    if(State(g)!="Playing" && State(g)!="Intro")return;
                    Check(!(bool)Get(g,"soundscanFlow") && catalog.songs[(int)Get(g,"songIndex")].id==shopId,"Purchased Options loads its real chart and audio into ordinary gameplay");
                    byte[] after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                    Check(playerBefore==null?after==null:after!=null && playerBefore.SequenceEqual(after),"Real player save remains byte-for-byte unchanged");
                    File.WriteAllText(Path.Combine(Folder,"unity-result.txt"),"PASS: "+checks.Count+" actual Unity checks.\n"+string.Join("\n",checks)+"\n");End();
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"unity-result.txt"),"FAIL at "+stage+"\n"+e.GetBaseException()+"\n"+string.Join("\n",checks));End();}
        }
    }
}
