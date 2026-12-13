using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using InfinityCreating;
using InfinityCreating.Play;
using InfinityCreating.View;
using UnityEditor;
using UnityEngine;
namespace VisionStarchasers.Editor
{
    [InitializeOnLoad] public static class IcPlaybackRegression
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        const string Key="VoidEternity.IcPlaybackAudit";
        static readonly string[] Songs={"astellion","collab_time","n7","lastwish","shatter_16","shatter_12","pictured","unraveling","shatter_17","shatter_9","stopmotion","collab_7boss","tutorial","shatter_11","shatter_1","shatter_7","credits","marenol","self","stargazers","aleph","starcrashers","plaudite","eva","n6","n4"};
        static readonly string[] SkinSongs={"stargazers"};
        static readonly double[] SkinTimes={75.8,76.127,76.128,85,96.25,96.5,96.758,96.759,75,85};
        static bool skinOnly;
        static string[] Cases=>skinOnly?SkinSongs:Songs;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,skinOnly?"Validation/ICStargazersSkin":"Validation/ICPlayback");
        static string phase,error;static double due,deadline,time;static int index,sample,capturedFrames;static LocalProfile original;static byte[] saved;
        static readonly List<string> report=new List<string>();
        static object Get(object o,string n)=>o.GetType().GetField(n,Flags).GetValue(o);
        static void Set(object o,string n,object v)=>o.GetType().GetField(n,Flags).SetValue(o,v);
        static object Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,Flags).Invoke(o,a);
        static IcPlaybackRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {skinOnly=false;StartCore();}
        public static void StartStargazersSkin()
        {skinOnly=true;StartCore();}
        static void StartCore()
        {
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"result.txt"));report.Clear();original=null;error=null;index=sample=capturedFrames=0;
            saved=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;phase="restart";deadline=EditorApplication.timeSinceStartup+600;
            SessionState.SetBool(Key,true);Application.logMessageReceived+=Log;if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Log(string s,string stack,LogType type){if(type==LogType.Error || type==LogType.Exception)error=s+"\n"+stack;}
        static void Freeze(PhaseOneGame g)
        {
            var profile=(LocalProfile)Get(g,"profile");
            Set(g,"startDsp",AudioSettings.dspTime-time);Set(g,"icBaseTime",time);Set(g,"icClockPosition",time);Set(g,"icClockReady",true);Set(g,"gameplayFrameTime",time+(skinOnly?profile.offsetMs/1000:0));Set(g,"openingVisible",false);
            if(skinOnly)Set(g,"icPlayback",0.0);
            var f=g.GetType().GetField("state",Flags);f.SetValue(g,Enum.Parse(f.FieldType,"Playing"));
        }
        static void Select(PhaseOneGame g)
        {
            var catalog=(Catalog)Get(g,"catalog");int song=Array.FindIndex(catalog.songs,s=>s.key==Cases[index]);
            Set(g,"songIndex",song);Set(g,"chartIndex",catalog.songs[song].charts.Length-1);Set(g,"soundscanFlow",false);Set(g,"autoplay",true);Call(g,"Begin");phase="intro";
        }
        static void Schedule(PhaseOneGame g)
        {
            var session=(RhythmSession)Get(g,"session");time=skinOnly?SkinTimes[sample]:sample==0?Math.Max(3,session.Notes[0].Data.time+3):Math.Max(10,session.EndTime*(sample==1?.4:.7));
            if(skinOnly)
            {
                var profile=(LocalProfile)Get(g,"profile");profile.hitParticles=false;profile.visualOffsetMs=sample==SkinTimes.Length-1?250:0;profile.offsetMs=sample==SkinTimes.Length-1?125:0;
            }
            if(skinOnly)Call(g,"SeekIc",time*1000);else session.SeekForGimmick(0);
            Freeze(g);due=EditorApplication.timeSinceStartup+.25;phase="capture";
        }
        static void Capture(RenderTexture surface,string name)
        {
            var old=RenderTexture.active;var image=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=surface;image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static int Visible(RenderTexture target,bool lane=false)
        {
            var old=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();var colors=image.GetPixels32();int count=0;
                for(int y=0;y<target.height;y++)for(int x=0;x<target.width;x++)
                {if(lane && (x<113*target.width/320 || x>=208*target.width/320 || y<20*target.height/180 || y>=100*target.height/180))continue;var c=colors[y*target.width+x];if(Math.Max(c.r,Math.Max(c.g,c.b))>32)count++;}
                return count;
            }
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void End(PhaseOneGame g)
        {
            Application.logMessageReceived-=Log;SessionState.EraseBool(Key);if(g!=null && original!=null){Set(g,"profile",original);Set(g,"profileSavePathOverride",null);}if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false) || EditorApplication.isCompiling || EditorApplication.isUpdating)return;PhaseOneGame game=null;
            try
            {
                if(error!=null)throw new Exception(error);if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException(phase);
                if(phase=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;EditorApplication.EnterPlaymode();phase="ready";return;}
                if(!EditorApplication.isPlaying)return;Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();foreach(EditorWindow window in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))window.Repaint();
                game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(game==null)return;File.WriteAllText(Path.Combine(Folder,"progress.txt"),phase+" "+index+"/"+sample+" "+Get(game,"state"));
                if(phase=="ready")
                {
                    if(!(bool)Get(game,"contentReady"))return;original=(LocalProfile)Get(game,"profile");var profile=new LocalProfile{highestClass=13};Set(game,"profile",profile);Set(game,"profileSavePathOverride",Path.Combine(Folder,"fixture.json"));
                    Call(game,"LoadNativePacks");Call(game,"RebuildMenuEntries");foreach(var map in ((SoundscanCatalog)Get(game,"soundscanCatalog")).maps)profile.shopSoundscanProgress.Add(new ShopProgress{map=map.id,points=map.maxEp,gate=map.gates.Length,claimed=new List<int>()});
                    foreach(var product in ((ShopCatalog)Get(game,"shopCatalog")).products)profile.shopPurchases.Add(product.key);Select(game);return;
                }
                if(phase=="intro"){if(Get(game,"state").ToString()!="Intro")return;Schedule(game);return;}
                if(phase=="capture")
                {
                    Freeze(game);if(EditorApplication.timeSinceStartup<due || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(game,"state")))return;
                    var scene=Get(game,"icScene");var proxy=(ProxyCompositeView)scene.GetType().GetField("Proxy").GetValue(scene);var timeline=(VsmTimeline)Get(game,"icTimeline");var mods=(ModValueStore)Get(game,"icMods");
                    string name=Cases[index]+"-"+sample;Capture(PixelCanvas.Surface,name);if(proxy.CaptureTexture!=null)Capture(proxy.CaptureTexture,name+"-capture");
                    int visible=Visible(PixelCanvas.Surface);string line=name+" time="+time.ToString("F2")+" object="+timeline.ObjectName+" full="+visible+" lane="+Visible(PixelCanvas.Surface,true)+" capture="+(!proxy.Active || proxy.CaptureTexture==null?"none":Visible(proxy.CaptureTexture).ToString())+" output="+(proxy.OutputTexture==null?"none":Visible(proxy.OutputTexture).ToString())+" hom="+ModRead.At(mods,timeline,"hom",time*1000,0)+" proxies="+proxy.Count;
                    for(int p=0;p<proxy.Count;p++){var t=proxy.Transform(p);line+=" ["+p+" a="+t.Alpha+" s="+t.ScaleX+","+t.ScaleY+" xy="+t.OffsetX+","+t.OffsetY+" crop="+proxy.Crop(p)+"]";}
                    report.Add(line);File.WriteAllLines(Path.Combine(Folder,"frames.txt"),report);
                    capturedFrames++;
                    if(skinOnly)CheckSkin(game,timeline,mods);
                    if(visible<(skinOnly?10000:50000))throw new Exception("Playback is black or only has top-number/UI fragments: "+line);
                    if(Cases[index]=="shatter_16" && Visible(PixelCanvas.Surface,true)<5000)throw new Exception("RAM's restored lane strip disappeared: "+line);
                    if(++sample<(skinOnly?SkinTimes.Length:3)){Schedule(game);return;}sample=0;if(++index<Cases.Length){Select(game);return;}
                    var after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;if(saved==null?after!=null:after==null || !saved.SequenceEqual(after))throw new Exception("Player save changed");
                    File.WriteAllText(Path.Combine(Folder,"result.txt"),"PASS: "+capturedFrames+" real playback frames across "+Cases.Length+" stage types are visible; player save unchanged.\n"+string.Join("\n",report));End(game);
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"result.txt"),"FAIL "+phase+" "+e.GetBaseException());End(game);}
        }
        static void CheckSkin(PhaseOneGame game,VsmTimeline timeline,ModValueStore mods)
        {
            int expected=time>=76.128 && time<=96.758?3:0;var skin=(NoteSkinView)Get(game,"icNoteSkins");
            if(skin.Skin!=expected)throw new Exception("Wrong native skin at "+time+": "+skin.Skin);
            var frames=(Dictionary<string,Texture2D[]>)Get(game,"gameplayFrames");var quads=PixelCanvas.RecordedQuads;
            bool Has(string asset)=>quads.Any(q=>frames[asset].Contains(q.texture as Texture2D) && q.color.a>.9f && Math.Max(q.c.y,q.a.y)>0 && Math.Min(q.c.y,q.a.y)<180);
            if(time>75 && time<96.25 && !Has("sp_note_chip_stargazers"))throw new Exception("Incoming notes do not use their own Stargazers skin time at "+time);
            if(time>=96.758 && !Has("sp_note_chip_normal"))throw new Exception("Incoming old-skin notes are missing at "+time);
            if(time==96.25 || time==96.5)
            {
                if(!Has("sp_note_bumper_timing_stargazers") || !Has("sp_note_hold_normal"))throw new Exception("The transition must show native Stargazers timing bumpers and old-skin hold bodies together at "+time);
                if(Has("sp_note_hold_stargazers"))throw new Exception("Incoming old-skin holds were incorrectly switched with the whole screen");
                report.Add("Verified simultaneous new-skin timing bumpers and old-skin holds at "+time+"s");
            }
            bool hasLines=quads.Any(q=>q.texture==frames["sp_stargazers_lanelines"][0] && q.color.a>.9f && q.a.x==160);
            if(time>=75.8 && !hasLines)throw new Exception("Native Stargazers lane-line artwork is missing");
            if(time==75 && hasLines)throw new Exception("A rewind retained lane lines before their native reveal");
            if(!quads.Any(q=>q.texture==frames["sp_stargazers_judgeline"][0] && q.color.a>.9f))throw new Exception("Native Stargazers judgement-line artwork is missing");
            if(quads.Any(q=>q.texture==frames["sp_gameplayoverlay2024"][0] && q.color.a>.001f))throw new Exception("Native HUD did not fade out with uialpha");
            if(skin.Skin==3)
            {
                var scene=Get(game,"icScene");var provider=(SkinProvider)scene.GetType().GetProperty("Skin").GetValue(scene);
                if(skin.Select(provider,3,NoteSkinView.Part.Timing,0,null)?.texture.name!="sp_note_bumper_timing_stargazers_0")throw new Exception("Pending Stargazers timing bumpers must use their native artwork");
            }
            report.Add("Verified per-note skin/artwork/guide lines/HUD at "+time+"s; pressed-hold skin="+skin.Skin+(sample==SkinTimes.Length-1?"; visual/timing offsets do not shift skin timing":""));
        }
    }
}
