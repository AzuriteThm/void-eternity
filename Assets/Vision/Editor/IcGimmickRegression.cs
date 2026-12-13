using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using InfinityCreating;
using InfinityCreating.Play;
using UnityEditor;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    [InitializeOnLoad] public static class IcGimmickRegression
    {
        const string Key="VoidEternity.IcAudit";
        const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation/IC");
        static object Get(PhaseOneGame game,string name)=>typeof(PhaseOneGame).GetField(name,Flags).GetValue(game);
        static void Set(PhaseOneGame game,string name,object value)=>typeof(PhaseOneGame).GetField(name,Flags).SetValue(game,value);
        static object Call(PhaseOneGame game,string name,params object[] args)=>typeof(PhaseOneGame).GetMethod(name,Flags).Invoke(game,args);
        static void State(PhaseOneGame game,string state){var field=typeof(PhaseOneGame).GetField("state",Flags);field.SetValue(game,Enum.Parse(field.FieldType,state));}
        static readonly List<string> checks=new List<string>();
        static readonly string[] songs={"unraveling","stopmotion","rena"};
        static readonly double[] beats={560,700,690};
        static int fixture;static double due,deadline,customTime;static string phase,error;
        static byte[] before;static LocalProfile original;
        static IcGimmickRegression(){EditorApplication.update+=Tick;}
        static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);checks.Add(message);}
        static Color32[] Read(Texture source)
        {
            var target=(RenderTexture)source;var old=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
            try{RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();return image.GetPixels32();}
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void ProxyGpuChecks()
        {
            var previous=RenderTexture.active;var source=new Texture2D(320,180,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            var pixels=new Color32[320*180];for(int y=0;y<180;y++)for(int x=0;x<320;x++)pixels[y*320+x]=new Color32((byte)(x<160?255:0),(byte)(x>=160?255:0),(byte)(y<90?0:255),255);
            source.SetPixels32(pixels);source.Apply();var proxy=new InfinityCreating.View.ProxyCompositeView{PostProcessEnabled=false};
            try
            {
                var zeroChroma=new Material(Resources.Load<Shader>("IC/FxChromaDistort"));var identity=new RenderTexture(320,180,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);identity.Create();
                try
                {
                    zeroChroma.SetFloat("_ChromaAmount",0);Graphics.Blit(source,identity,zeroChroma);var actual=Read(identity);
                    Check(actual.Select((c,i)=>Math.Abs(c.r-pixels[i].r)<=1 && Math.Abs(c.g-pixels[i].g)<=1 && Math.Abs(c.b-pixels[i].b)<=1).All(x=>x),"The actual GPU zero-strength chroma pass preserves every source pixel");
                }
                finally{identity.Release();UnityEngine.Object.DestroyImmediate(identity);UnityEngine.Object.DestroyImmediate(zeroChroma);}
                foreach(int offset in new[]{0,20,40})
                {
                    string reset=offset==40?"\n0,0,linear,114,0.34999999403953552,prcl,0\n0,0,linear,138,0.34999999403953552,prcr,0\n0,0,linear,0.08,0.07999999821186066,prct,0":"";
                    var timeline=VsmTimeline.Parse("!obj:obj_custom_gimmick\n!proxies:1\n0,0,linear,1,1,pra,0\n0,0,linear,"+offset+","+offset+",prx,0"+reset,VscParser.Parse(""),120);
                    Check(proxy.BeginFrame(timeline,0,true,true),"Actual GPU proxy fixture activates: "+offset);Graphics.Blit(source,proxy.CaptureTexture);proxy.Draw();
                    var output=Read(proxy.OutputTexture);int width=proxy.OutputTexture.width,height=proxy.OutputTexture.height;
                    Func<int,int,Color32> at=(x,y)=>output[(height-1-y*height/180)*width+x*width/320];
                    var upper=at(140+offset,40);var lower=at(180+offset,120);
                    Check(upper.r>240 && upper.g<10 && upper.b>240 && lower.g>240 && lower.r<10 && lower.b<10,"Actual proxy preserves colour, orientation and affine translation: "+offset+" / "+upper+" / "+lower);
                    var margin=at(20,40);Check(margin.r>240 && margin.b>240,"Actual proxy restores the fixed HUD margins: "+offset);
                    if(offset!=0){var gap=at(120,40);Check(gap.r<10 && gap.g<10 && gap.b<10,"Translated proxy leaves its old lane position empty");}
                }
            }
            finally{proxy.Dispose();UnityEngine.Object.DestroyImmediate(source);RenderTexture.active=previous;}
        }
        static void WorldLayerGpuCheck(object scene,VsmTimeline timeline,ModValueStore mods)
        {
            var root=(GameObject)scene.GetType().GetField("root",Flags).GetValue(scene);var probe=new GameObject("IC layer GPU probe");probe.transform.SetParent(root.transform,false);
            var image=new Texture2D(2,2);image.SetPixels(new[]{Color.white,Color.white,Color.white,Color.white});image.Apply();
            var sprite=Sprite.Create(image,new Rect(0,0,2,2),new Vector2(.5f,.5f),1);var renderer=probe.AddComponent<SpriteRenderer>();renderer.sprite=sprite;renderer.color=Color.red;renderer.sortingOrder=1234;
            probe.transform.localPosition=new Vector3(40,100,0);probe.transform.localScale=new Vector3(10,10,1);
            try
            {
                scene.GetType().GetMethod("Sample").Invoke(scene,new object[]{10000.0,new NoteMotionSnapshot(),mods,false});
                var layer=(RenderTexture)scene.GetType().GetMethod("Layer").Invoke(scene,new object[]{1234,1235,false});Check(layer!=null,"World effect renderer enters its own priority band");
                var pixels=Read(layer);var color=pixels[(layer.height-1-80*4)*layer.width+40*4];
                var lit=Enumerable.Range(0,pixels.Length).Where(i=>pixels[i].a>128).ToArray();string extent=lit.Length==0?"empty":lit.Length+" pixels x="+lit.Min(i=>i%layer.width)+".."+lit.Max(i=>i%layer.width)+" y="+lit.Min(i=>i/layer.width)+".."+lit.Max(i=>i/layer.width)+" first="+pixels[lit[0]];
                Check(color.r>240 && color.g<10 && color.b<10,"Actual SpriteRenderer effect has the correct colour, position and orientation: "+color+" / "+extent+" / "+renderer.sharedMaterial.shader.name+" / "+renderer.sharedMaterial.color);
                Check(pixels.Count(c=>c.a>128)>3000 && pixels.Count(c=>c.a>128)<10000,"Actual world effect surface retains transparency outside the sprite");
            }
            finally{UnityEngine.Object.DestroyImmediate(probe);UnityEngine.Object.DestroyImmediate(sprite);UnityEngine.Object.DestroyImmediate(image);}
        }
        public static void Start()
        {
            Directory.CreateDirectory(Folder);checks.Clear();error=null;fixture=0;original=null;
            File.Delete(Path.Combine(Folder,"result.txt"));
            before=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            SessionState.SetBool(Key,true);phase="restart";deadline=EditorApplication.timeSinceStartup+180;
            Application.logMessageReceived+=Log;if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Log(string text,string stack,LogType type){if(type==LogType.Exception || type==LogType.Error)error=text+"\n"+stack;}
        static void Select(PhaseOneGame game)
        {
            var catalog=(Catalog)Get(game,"catalog");int index=Array.FindIndex(catalog.songs,s=>s.key==songs[fixture]);Check(index>=0,"Real chart exists: "+songs[fixture]);
            var song=catalog.songs[index];int chart=SoundscanLogic.GateChart(song,fixture==2?2:3);
            Set(game,"songIndex",index);Set(game,"chartIndex",chart);Set(game,"soundscanFlow",false);Set(game,"autoplay",true);Call(game,"Begin");phase="intro";
        }
        static void Freeze(PhaseOneGame game,double seconds)
        {
            Set(game,"startDsp",AudioSettings.dspTime-seconds);Set(game,"icBaseTime",seconds);Set(game,"icClockPosition",seconds);Set(game,"icClockReady",true);Set(game,"gameplayFrameTime",seconds);Set(game,"openingVisible",false);State(game,"Playing");
        }
        static void Capture(string name)
        {
            var surface=PixelCanvas.Surface;var old=RenderTexture.active;var image=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=surface;image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Folder,name+".png"),image.EncodeToPNG());}
            finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void End(PhaseOneGame game)
        {
            Application.logMessageReceived-=Log;if(game!=null && original!=null){Set(game,"profile",original);Set(game,"profileSavePathOverride",null);}
            SessionState.EraseBool(Key);if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false) || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            PhaseOneGame game=null;
            try
            {
                if(error!=null)throw new InvalidOperationException(error);
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException(phase);
                if(phase=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;EditorApplication.EnterPlaymode();phase="ready";return;}
                if(!EditorApplication.isPlaying)return;
                Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();foreach(EditorWindow window in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))window.Repaint();
                game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(game==null)return;
                File.WriteAllText(Path.Combine(Folder,"progress.txt"),phase+" / "+fixture+" / "+Get(game,"state"));
                if(phase=="ready")
                {
                    if(!(bool)Get(game,"contentReady"))return;
                    original=(LocalProfile)Get(game,"profile");var profile=new LocalProfile{highestClass=13};Set(game,"profile",profile);Set(game,"profileSavePathOverride",Path.Combine(Folder,"fixture-profile.json"));
                    Call(game,"LoadNativePacks");Call(game,"RebuildMenuEntries");
                    ProxyGpuChecks();
                    foreach(var map in ((SoundscanCatalog)Get(game,"soundscanCatalog")).maps)profile.shopSoundscanProgress.Add(new ShopProgress{map=map.id,points=map.maxEp,gate=map.gates.Length,claimed=new List<int>()});
                    foreach(string shader in new[]{"Surface","WorldSprite","ProxyMask","ProxyPostProcess","Unraveling","FxGlow","FxFilm","FxUnderwater","FxChromaDistort","RoomFilters","SlashInvert","VspSprite","BackgroundJacketMask","BackgroundHeatHaze","ParticleGlowComposite"})
                    {var resource=Resources.Load<Shader>("IC/"+shader);Check(resource!=null && resource.isSupported,"Actual Unity effect shader is supported: "+shader);}
                    Select(game);return;
                }
                if(phase=="intro")
                {
                    if(Get(game,"state").ToString()!="Intro")return;
                    var timeline=(VsmTimeline)Get(game,"icTimeline");Freeze(game,timeline.TimeAtBeat(beats[fixture])/1000);due=EditorApplication.timeSinceStartup+.35;phase="capture";return;
                }
                if(phase=="capture")
                {
                    var timeline=(VsmTimeline)Get(game,"icTimeline");double time=timeline.TimeAtBeat(beats[fixture])/1000;Freeze(game,time);
                    if(EditorApplication.timeSinceStartup<due || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(game,"state")))return;
                    var mods=(ModValueStore)Get(game,"icMods");var stage=(IcStageProfile)Get(game,"icStage");
                    var display=IcComboDisplay.Sample(timeline,mods,time*1000,"123",true);Capture(songs[fixture]);
                    var combo=Get(game,"comboFont");var atlas=((Texture2D[])combo.GetType().GetField("atlases",Flags).GetValue(combo))[0];
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.texture==atlas && q.color.a>.9f),"Actual GPU frame includes visible top-number glyphs: "+songs[fixture]);
                    if(fixture==0)
                    {
                        Check(!stage.comboInGui && !stage.judgementInGui && !stage.earlyLateInGui,"Unraveling captures combo, judgement and early/late before its whole-frame filter");
                        Check(ProxyPostProcessSettings.KindFor(timeline.ObjectName)==ProxyPostProcessKind.UnravelingMain,"Unraveling selects its native whole-surface shader");
                        var scene=Get(game,"icScene");var proxy=(InfinityCreating.View.ProxyCompositeView)scene.GetType().GetField("Proxy").GetValue(scene);Check(proxy.OutputTexture!=null,"Actual Unraveling frame reaches the effect output");
                        WorldLayerGpuCheck(scene,timeline,mods);
                        var chart=(VscChart)Get(game,"icChart");Set(game,"icTimeline",VsmTimeline.Parse("!obj:obj_unraveling_gimmick\n0,999,linear,1,1,gray,-1",chart,223));
                        Call(game,"InitializeIcGimmicks");Freeze(game,10);phase="gray";due=EditorApplication.timeSinceStartup+.3;return;
                    }
                    else Check(display.Label==(fixture==1?"CYCLE COUNT":"COUNTDOWN") && display.Text!="123","Native stage replaces the normal top number: "+songs[fixture]+" / "+display.Text+" / "+display.Label);
                    if(++fixture<songs.Length){Select(game);return;}
                    var after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;Check(before==null?after==null:after!=null && before.SequenceEqual(after),"Real player save remains byte-for-byte unchanged");
                    File.WriteAllText(Path.Combine(Folder,"result.txt"),"PASS: "+checks.Count+" actual Unity IC checks.\n"+string.Join("\n",checks));End(game);
                }
                if(phase=="gray")
                {
                    Freeze(game,10);if(EditorApplication.timeSinceStartup<due || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(game,"state")))return;
                    Capture("unraveling-whole-frame-gray");var source=PixelCanvas.Surface;var old=RenderTexture.active;var image=new Texture2D(source.width,source.height,TextureFormat.RGB24,false);
                    try
                    {
                        RenderTexture.active=source;image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();var colors=image.GetPixels32();
                        Check(colors.All(c=>Math.Abs(c.r-c.g)<=1 && Math.Abs(c.g-c.b)<=1),"Unraveling's actual GPU gray pass includes coloured combo, judgement, HUD, footer and stage labels");
                        Check(colors.Count(c=>c.r>128)>1000,"Whole-frame gray output retains real visible gameplay pixels");
                    }
                    finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);}
                    var chart=(VscChart)Get(game,"icChart");
                    Set(game,"icTimeline",VsmTimeline.Parse("!obj:obj_custom_gimmick\n!proxies:1\n0,999,linear,1,1,pra,0\n0,999,linear,0.001,0.001,prtrX,0\n0,999,linear,1,1,ditortedBG_alp,-1\n0,999,linear,2,2,BG_ditortScale,-1\n0,999,linear,3,3,BG_ditortAmount,-1\n0,999,linear,0.5,0.5,chorus_greenleft_overlay,-1\n0,999,linear,0.1,0.1,fx_zoom,-1",chart,223));
                    var session=(RhythmSession)Get(game,"session");session.SeekForGimmick(0);customTime=session.Notes.First(n=>n.Data.kind==0 && n.Data.lane<2 && n.Data.time>2).Data.time-.1;
                    Set(game,"gameplayFrameTime",0.0);Call(game,"InitializeIcGimmicks");Freeze(game,customTime);phase="custom";due=EditorApplication.timeSinceStartup+.5;return;
                }
                if(phase=="custom")
                {
                    Freeze(game,customTime);if(EditorApplication.timeSinceStartup<due || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(game,"state")))return;
                    Capture("custom-proxy-background-skin");var scene=Get(game,"icScene");
                    Check((bool)scene.GetType().GetProperty("BackgroundComposed").GetValue(scene),"Custom stage uses IC's ambient particles and background filter depths");
                    var surface=PixelCanvas.Surface;var pixels=Read(surface);Check(pixels.Count(c=>c.r>100 || c.g>100 || c.b>100)>1000,"Custom projective proxy, background haze/glow and note-skin blend produce visible real GPU pixels");
                    var skins=Get(game,"icNoteSkins");Check((float)skins.GetType().GetProperty("AllisonMix").GetValue(skins)>.4f,"Custom skin overlay is sampled independently of the skin-change config flag");
                    Check(((System.Collections.IDictionary)Get(game,"icSkinBakes")).Count>0,"Actual note renderer bakes the Allison skin blend");
                    fixture++;Select(game);
                }
            }
            catch(Exception exception){Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,"result.txt"),"FAIL at "+phase+"\n"+exception.GetBaseException()+"\n"+string.Join("\n",checks));End(game);}
        }
    }
}
