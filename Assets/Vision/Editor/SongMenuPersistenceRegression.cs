using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    [InitializeOnLoad] public static class SongMenuPersistenceRegression
    {
        const string Key="VE.SongMenuPersistence";
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation/SongMenuPersistence");
        static string Fixture=>Path.Combine(Folder,"fixture.json");
        static string stage,error,expectedSong;static int expectedSlot,allPack;static double deadline;
        static LocalProfile original;static byte[] playerBefore;
        static readonly List<string> checks=new List<string>();
        static object Get(object g,string name)=>g.GetType().GetField(name,Flags).GetValue(g);
        static void Set(object g,string name,object value)=>g.GetType().GetField(name,Flags).SetValue(g,value);
        static object Call(object g,string name,params object[] args)=>g.GetType().GetMethod(name,Flags).Invoke(g,args);
        static LocalProfile Profile(PhaseOneGame g)=>(LocalProfile)Get(g,"profile");
        static void State(PhaseOneGame g,string value){var f=g.GetType().GetField("state",Flags);f.SetValue(g,Enum.Parse(f.FieldType,value));}
        static string Selected(PhaseOneGame g)=>((Catalog)Get(g,"catalog")).songs[(int)Get(g,"songIndex")].key;
        static void Check(bool pass,string label){if(!pass)throw new Exception(label);checks.Add(label);}
        static SongMenuPersistenceRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"result.txt"));checks.Clear();error=null;original=null;
            playerBefore=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            SessionState.SetBool(Key,true);stage="restart";deadline=EditorApplication.timeSinceStartup+150;
            Application.logMessageReceived+=Log;if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Log(string msg,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)error=msg+"\n"+stack;}
        static void Reload(PhaseOneGame g,string next)
        {
            UnityEngine.Object.DestroyImmediate(g.gameObject);
            var root=new GameObject("Song menu persistence fixture");root.SetActive(false);
            var replacement=root.AddComponent<PhaseOneGame>();Set(replacement,"profileSavePathOverride",Fixture);
            stage=next;root.SetActive(true);
        }
        static void End(PhaseOneGame g)
        {
            Application.logMessageReceived-=Log;SessionState.EraseBool(Key);
            if(g!=null&&original!=null){Set(g,"profile",original);Set(g,"songMenuPositionProfile",null);Set(g,"profileSavePathOverride",null);}
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            PhaseOneGame g=null;
            try
            {
                if(error!=null)throw new Exception(error);if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException(stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;EditorApplication.EnterPlaymode();stage="seed";return;}
                if(!EditorApplication.isPlaying)return;
                EditorApplication.isPaused=false;Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null)return;
                File.WriteAllText(Path.Combine(Folder,"progress.txt"),stage+" / "+Get(g,"state"));
                if(Get(g,"state").ToString()=="Error")throw new Exception((string)Get(g,"error"));
                if(!(bool)Get(g,"contentReady"))return;
                if(stage=="seed")
                {
                    original=Profile(g);allPack=Array.FindIndex((NativePack[])Get(g,"nativePacks"),p=>p.key=="all");
                    ProfileStore.Save(new LocalProfile{pack=allPack,lastFreeplaySong="there",lastFreeplaySongDifficulty=3,lastFreeplayPrimary=1,lastFreeplaySecondary=3,sortType=1,sortReverse=true},Fixture);
                    Reload(g,"restored");return;
                }
                var p=Profile(g);var selection=(SongMenuSelection)Get(g,"difficultySelection");
                if(stage=="restored")
                {
                    Check(Selected(g)=="there"&&NativeLibrary.Slot(((Catalog)Get(g,"catalog")).songs[(int)Get(g,"songIndex")].charts[(int)Get(g,"chartIndex")])==3,"Startup loads the saved song and Encore row from the actual profile file");
                    Check(selection.Primary==1&&selection.Secondary==3&&p.pack==allPack,"Startup restores pack and both ends of the difficulty range");
                    Check(p.sortType==1&&p.sortReverse,"Startup restores title sorting and reverse direction");
                    Check((double)Get(g,"menuScroll")== (int)Get(g,"menuCursor"),"Startup positions the wheel on its restored row without scrolling from zero");
                    var rows=(IList)Get(g,"menuEntries");var catalog=(Catalog)Get(g,"catalog");string previous=null;bool sorted=true;
                    foreach(var row in rows){int i=(int)row.GetType().GetField("song").GetValue(row);string title=catalog.songs[i].sortTitle??catalog.songs[i].title.ToLowerInvariant();if(previous!=null&&StringComparer.Ordinal.Compare(previous,title)<0)sorted=false;previous=title;}
                    Check(sorted,"Restored rows follow descending title order");
                    State(g,"Songs");Call(g,"UpdateSongMenu");selection.SetRange(2,1);p.sortType=4;p.sortReverse=false;Call(g,"RebuildMenuEntries");Call(g,"ChangeSong",7,true);Call(g,"UpdateSongMenu");
                    expectedSong=Selected(g);expectedSlot=NativeLibrary.Slot(catalog.songs[(int)Get(g,"songIndex")].charts[(int)Get(g,"chartIndex")]);
                    Call(g,"OnApplicationQuit");var disk=ProfileStore.Load(Fixture);
                    Check(disk.lastFreeplaySong==expectedSong&&disk.lastFreeplaySongDifficulty==expectedSlot,"Closing after browsing saves the current song without requiring a play");
                    Check(disk.lastFreeplayPrimary==2&&disk.lastFreeplaySecondary==1&&disk.sortType==4&&!disk.sortReverse,"Closing saves a reverse-ended difficulty range and sorting together");
                    State(g,"Soundscan");Set(g,"soundscanFlow",true);Set(g,"songIndex",0);Set(g,"chartIndex",0);Call(g,"Save");
                    Check(ProfileStore.Load(Fixture).lastFreeplaySong==expectedSong,"Soundscan saves do not replace the previous freeplay song");
                    Set(g,"soundscanFlow",false);Set(g,"shopSongFlow",true);State(g,"Confirm");Call(g,"Save");
                    Check(ProfileStore.Load(Fixture).lastFreeplaySong==expectedSong,"Shop previews do not replace the previous freeplay song");
                    Reload(g,"roundtrip");return;
                }
                if(stage=="roundtrip")
                {
                    Check(Selected(g)==expectedSong&&NativeLibrary.Slot(((Catalog)Get(g,"catalog")).songs[(int)Get(g,"songIndex")].charts[(int)Get(g,"chartIndex")])==expectedSlot,"A fresh startup restores the newly saved browsing position");
                    Check(selection.Primary==2&&selection.Secondary==1&&p.sortType==4&&!p.sortReverse,"A fresh startup restores artist sort and the exact range endpoints");
                    Array.Reverse(((Catalog)Get(g,"catalog")).songs);Call(g,"RestoreSongMenuPosition");Check(Selected(g)==expectedSong,"Saved song identity survives catalogue reordering");
                    State(g,"Songs");Call(g,"OpenSongConfirm");Call(g,"FocusConfirmDifficulty",3);Call(g,"Save");
                    var disk=ProfileStore.Load(Fixture);Check(disk.lastFreeplayPrimary==2&&disk.lastFreeplaySecondary==1,"Confirming one chart does not erase the menu's difficulty range");
                    File.WriteAllText(Fixture,"{\"version\":8,\"records\":[],\"pack\":"+allPack+",\"sortType\":5,\"sortReverse\":true}");
                    Reload(g,"legacy");return;
                }
                if(stage=="legacy")
                {
                    Check(p.sortType==5&&p.sortReverse&&((IList)Get(g,"menuEntries")).Count>0,"An old save without position fields keeps its sorting and opens a valid row");
                    p.lastFreeplaySong="removed-song";p.lastFreeplayPrimary=99;p.lastFreeplaySecondary=-10;p.lastFreeplaySongDifficulty=40;ProfileStore.Save(p,Fixture);
                    Reload(g,"missing");return;
                }
                if(stage=="missing")
                {
                    var rows=(IList)Get(g,"menuEntries");Check(rows.Count>0&&(int)Get(g,"menuCursor")==0&&Selected(g)!="removed-song","Missing songs fall back to the first valid filtered row");
                    Check(selection.Primary==3&&selection.Secondary==0,"Invalid saved difficulty endpoints are clamped while loading");
                    p.pack=Array.FindIndex((NativePack[])Get(g,"nativePacks"),pack=>pack.key=="favourites");ProfileStore.Save(p,Fixture);Reload(g,"empty");return;
                }
                if(stage=="empty")
                {
                    Check(((IList)Get(g,"menuEntries")).Count==0,"An empty saved Favorites collection loads safely without inventing a song");
                    var after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                    Check(playerBefore==null?after==null:after!=null&&playerBefore.SequenceEqual(after),"Actual player's profile remains byte-for-byte unchanged");
                    File.WriteAllText(Path.Combine(Folder,"result.txt"),"PASS: "+checks.Count+" song menu persistence checks.\n"+string.Join("\n",checks));End(g);
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"result.txt"),"FAIL "+stage+"\n"+e.GetBaseException());End(g);}
        }
    }
}
