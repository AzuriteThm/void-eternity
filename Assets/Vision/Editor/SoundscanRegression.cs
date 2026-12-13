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
    [InitializeOnLoad] public static class SoundscanRegression
    {
        const string Key="VoidEternity.SoundscanAudit";
        const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","Soundscan");
        static readonly List<string> checks=new List<string>();
        static LocalProfile original;static byte[] playerBefore;static string error,stage="";static double due;static uint titleHash,mapTitleHash,pathTitleHash;static string pathTitleBefore;
        static string developerRecords,gateRecords;static uint apocalypsePopupHash;static int gateCase;
        static object Get(PhaseOneGame g,string n)=>typeof(PhaseOneGame).GetField(n,Flags).GetValue(g);
        static void Set(PhaseOneGame g,string n,object v)=>typeof(PhaseOneGame).GetField(n,Flags).SetValue(g,v);
        static object Call(PhaseOneGame g,string n,params object[] a)=>typeof(PhaseOneGame).GetMethod(n,Flags).Invoke(g,a);
        static void EnumField(PhaseOneGame g,string name,string v){var f=typeof(PhaseOneGame).GetField(name,Flags);f.SetValue(g,Enum.Parse(f.FieldType,v));}
        static string State(PhaseOneGame g)=>Get(g,"state").ToString();
        static LocalProfile Profile(PhaseOneGame g)=>(LocalProfile)Get(g,"profile");
        static string Records(LocalProfile p)=>string.Join("\n",p.records.Select(r=>JsonUtility.ToJson(r)));
        static LocalProfile Disk()=>JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Path.Combine(Folder,"fixture-profile.json")));
        static void StartMvurbdGateTest(PhaseOneGame g)
        {
            bool developer=gateCase%2==1;int slot=gateCase<4?2+gateCase/2:3,index=gateCase<4?1:2;
            Set(g,"profile",new LocalProfile{developerOptions=developer});Call(g,"OpenSoundscan",false);Set(g,"scanDifficulty",slot);Call(g,"OpenScanMap",12);
            var map=((SoundscanCatalog)Get(g,"soundscanCatalog")).maps[12];var p=SoundscanLogic.MapProgress(Profile(g),map);
            p.points=map.gates[index].ep;p.gate=index;p.reserve=487;p.claimed=Enumerable.Range(0,map.rewards.Length).Where(i=>map.rewards[i].ep<=p.points).ToList();
            var song=Array.Find(((Catalog)Get(g,"catalog")).songs,s=>s.id==140);var chart=song.charts[SoundscanLogic.GateChart(song,slot)];
            Profile(g).records.Add(new BestRecord{key=NativeLibrary.RecordKey(song,chart,false),score=989315,maxCombo=527,exScore=4918});gateRecords=Records(Profile(g));
            Set(g,"autoplay",false);Set(g,"scanMapSlide",0);Call(g,"Save");Press(g,UnityEngine.InputSystem.Key.Enter);Press(g,UnityEngine.InputSystem.Key.Enter);Next("mvurbd-intro");
        }
        static void StartDeveloperClearTests(PhaseOneGame g)
        {
            Set(g,"profile",new LocalProfile{developerOptions=true});Call(g,"LoadNativePacks");Call(g,"RebuildMenuEntries");Call(g,"OpenSoundscan",false);Call(g,"OpenScanMap",0);
            var progress=Profile(g).shopSoundscanProgress.Find(m=>m.map==0);progress.points=7400;progress.claimed=new List<int>{0,1,2,3};Profile(g).soundscan.boostTickets=3;
            var path=progress.paths[0];var song=Array.Find(((Catalog)Get(g,"catalog")).songs,s=>s.id==path.song);
            Profile(g).records.Add(new BestRecord{key=NativeLibrary.RecordKey(song,song.charts[path.chart],false),score=900001,maxCombo=123,exScore=456});developerRecords=Records(Profile(g));Call(g,"Save");
            Press(g,UnityEngine.InputSystem.Key.Enter);Set(g,"scanBoost",1);Set(g,"autoplay",true);Press(g,UnityEngine.InputSystem.Key.Enter);Next("developer-scan-intro");
        }
        static void Check(bool yes,string message){if(!yes)throw new InvalidOperationException(message);checks.Add(message);}
        static SoundscanRegression(){EditorApplication.update+=Tick;}
        public static void Start()
        {
            Directory.CreateDirectory(Folder);File.Delete(Path.Combine(Folder,"unity-result.txt"));checks.Clear();error=null;original=null;
            playerBefore=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
            SessionState.SetBool(Key+"Background",Application.runInBackground);SessionState.SetFloat(Key+"Deadline",(float)EditorApplication.timeSinceStartup+150);
            Application.logMessageReceived+=OnLog;Next("restart");if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void OnLog(string message,string trace,LogType type){if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)error=message;}
        static void Next(string name,double delay=0){stage=name;SessionState.SetString(Key,name);due=EditorApplication.timeSinceStartup+delay;}
        static void InputUpdate()=>typeof(InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(InputUpdateType)},null).Invoke(null,new object[]{InputUpdateType.Dynamic});
        static void Press(PhaseOneGame g,UnityEngine.InputSystem.Key key)
        {
            Call(g,"Update");var old=Keyboard.current;var keyboard=InputSystem.AddDevice<Keyboard>();
            try{InputSystem.EnableDevice(keyboard);InputUpdate();InputState.Change(keyboard,new KeyboardState(key),InputUpdateType.Dynamic);keyboard.MakeCurrent();Call(g,"Update");}
            finally{InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputUpdate();InputSystem.RemoveDevice(keyboard);if(old!=null)old.MakeCurrent();}
        }
        static uint Pixels(string file,bool title=false)
        {
            var surface=PixelCanvas.Surface;int scale=surface.width/320;var previous=RenderTexture.active;
            var rect=title?new Rect(26*scale,(180-102)*scale,145*scale,10*scale):new Rect(0,0,surface.width,surface.height);
            var image=new Texture2D((int)rect.width,(int)rect.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=surface;image.ReadPixels(rect,0,0);image.Apply();if(file!=null)File.WriteAllBytes(Path.Combine(Folder,file+".png"),image.EncodeToPNG());uint hash=2166136261;foreach(var c in image.GetPixels32()){hash=(hash^c.r)*16777619;hash=(hash^c.g)*16777619;hash=(hash^c.b)*16777619;}return hash;}
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static uint RegionHash(Rect area)
        {
            var surface=PixelCanvas.Surface;int scale=surface.width/320;var previous=RenderTexture.active;
            var image=new Texture2D((int)area.width*scale,(int)area.height*scale,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=surface;image.ReadPixels(new Rect(area.x*scale,(180-area.y-area.height)*scale,area.width*scale,area.height*scale),0,0);image.Apply();
                uint hash=2166136261;foreach(var c in image.GetPixels32()){hash=(hash^c.r)*16777619;hash=(hash^c.g)*16777619;hash=(hash^c.b)*16777619;}return hash;
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void CardGamma(PhaseOneGame g)
        {
            var renderer=Get(g,"scanCardRenderer");var white=new Texture2D(1,1,TextureFormat.RGBA32,false);white.SetPixel(0,0,new Color32(40,80,180,255));white.Apply();
            RenderTexture rt=null;var previous=RenderTexture.active;var image=new Texture2D(1,1,TextureFormat.RGB24,false);
            try
            {
                rt=(RenderTexture)renderer.GetType().GetMethod("Render").Invoke(renderer,new object[]{9999,"gamma-control",1,1,new Func<Color32[]>(()=>new[]{new Color32(255,255,255,255)}),white,new Rect(0,0,1,1),(Color)new Color32(20,220,167,255),.5f});
                RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1,1),0,0);image.Apply();Color32 c=image.GetPixel(0,0);
                File.WriteAllText(Path.Combine(Folder,"card-gamma.txt"),c.r+","+c.g+","+c.b+" / "+QualitySettings.activeColorSpace);
                Check(Math.Abs(c.r-30)<=1 && Math.Abs(c.g-150)<=1 && Math.Abs(c.b-174)<=1,"Production GPU card compositor blends a complete 50%-opacity card in native gamma space");
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(white);UnityEngine.Object.DestroyImmediate(image);}
        }
        static void PathCrop(PhaseOneGame g)
        {
            var p=Profile(g).shopSoundscanProgress.Find(m=>m.map==0);var path=p.paths[0];var song=Array.Find(((Catalog)Get(g,"catalog")).songs,s=>s.id==path.song);var chart=song.charts[path.chart];
            var source=(Texture2D)Call(g,"Artwork","song_"+(string.IsNullOrEmpty(chart.jacketKey)?song.key:chart.jacketKey)+"_0");
            float scale=Math.Max(86f/source.width,86f/source.height);int sx=(int)((73-2+.5f-43)/scale+source.width/2f),sy=(int)((97-32+.5f-43)/scale+source.height/2f);
            Color32 c=source.GetPixel(sx,source.height-1-sy);var target=PixelCanvas.Surface;int display=target.width/320;var previous=RenderTexture.active;var image=new Texture2D(1,1,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=target;image.ReadPixels(new Rect(96*display,target.height-1-126*display,1,1),0,0);image.Apply();Color32 actual=image.GetPixel(0,0);
                Check(Math.Abs(actual.r-Mathf.RoundToInt(204+c.r*.2f))<=2 && Math.Abs(actual.g-Mathf.RoundToInt(204+c.g*.2f))<=2 && Math.Abs(actual.b-Mathf.RoundToInt(204+c.b*.2f))<=2,"Actual route pixels match an aspect-preserving centre crop at native 20% jacket opacity");
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static Color32 LogicalPixel(int x,int y)
        {
            var rt=PixelCanvas.Surface;int scale=rt.width/320;var previous=RenderTexture.active;var image=new Texture2D(1,1,TextureFormat.RGB24,false);
            try{RenderTexture.active=rt;image.ReadPixels(new Rect(x*scale,rt.height-1-y*scale,1,1),0,0);image.Apply();return image.GetPixel(0,0);}
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static bool IsInk(int x,int y,int expected){var c=LogicalPixel(x,y);return Math.Abs(c.r-expected)<=1 && Math.Abs(c.g-expected)<=1 && Math.Abs(c.b-expected)<=1;}
        static bool WhiteRegion(RectInt region)
        {
            var rt=PixelCanvas.Surface;int scale=rt.width/320;var previous=RenderTexture.active;var image=new Texture2D(region.width*scale,region.height*scale,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=rt;image.ReadPixels(new Rect(region.x*scale,(180-region.yMax)*scale,image.width,image.height),0,0);image.Apply();
                return image.GetPixels32().All(c=>c.r>=254 && c.g>=254 && c.b>=254);
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void PathLayout()
        {
            PathFrames();
            Check(IsInk(23,90,0) && IsInk(24,90,255) && IsInk(112,90,0) && IsInk(111,90,255),"Selected path restores the reference black outer and white inner rim");
            Check(IsInk(115,90,0) && IsInk(116,90,255),"Inactive and selected paths retain consistent nested frames");
            var badge=LogicalPixel(98,47);Check(badge.g>badge.r && badge.g>badge.b,"Opening level badge uses the green native gameplay difficulty gradient");
            Check(IsInk(27,46,0),"Song titles have their own opaque rail below the Path header");
        }
        static void PathFrames()
        {
            var rt=PixelCanvas.Surface;int scale=rt.width/320;var previous=RenderTexture.active;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();
                Func<int,int,int,bool> matches=(x,y,value)=>{Color32 c=image.GetPixel(x*scale,rt.height-1-y*scale);return Math.Abs(c.r-value)<=1 && Math.Abs(c.g-value)<=1 && Math.Abs(c.b-value)<=1;};
                for(int card=0;card<3;card++)
                {
                    int left=23+92*card;bool valid=true;
                    for(int y=0;y<120;y++)valid&=matches(left,29+y,0) && matches(left+89,29+y,0);
                    for(int x=0;x<90;x++)valid&=matches(left+x,29,0) && matches(left+x,148,0);
                    for(int y=1;y<119;y++)valid&=matches(left+1,29+y,255) && matches(left+88,29+y,255);
                    for(int x=1;x<89;x++)valid&=matches(left+x,30,255) && matches(left+x,147,255);
                    Check(valid,"All four sides of path "+card+" are opaque black then white, with no jacket pixels in either rim");
                }
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
        static void ConfirmFrames()
        {
            Check(IsInk(70,7,153),"Confirmation veil retains the reference 60% white gamma blend over black frames");
            Check(IsInk(2,60,0) && IsInk(3,60,255) && IsInk(4,60,0) && IsInk(208,60,0) && IsInk(209,60,255) && IsInk(210,60,0),"Song jacket cannot paint over either side of the nested confirmation rim");
            Check(IsInk(211,100,255) && IsInk(316,100,255) && IsInk(317,100,0),"Options keep both white margins and the complete black outer edge");
            Check(IsInk(2,150,0) && IsInk(3,150,255) && IsInk(210,150,0) && IsInk(50,161,255) && IsInk(50,162,0),"Difficulty sheet has an opaque black backing and an unbroken outer frame");
            Check(!IsInk(50,163,0) && IsInk(315,162,0) && !IsInk(315,163,0),"Left difficulty sheet and right options end on the same native pixel row");
            Check(WhiteRegion(new RectInt(212,129,104,33)),"Options move to the top and leave the entire lower area blank white");
        }
        static void BackdropParity(PhaseOneGame g)
        {
            var renderer=(SoundscanBackdropRenderer)Get(g,"scanBackdropRenderer");Check(renderer.GpuAvailable,"Full Soundscan background shader is supported by the actual Unity renderer");
            double[] times={0,.5,1,4,16.5,41.3};string folder=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","SoundscanBackdrop");
            var lines=new List<string>();
            for(int i=0;i<times.Length;i++)
            {
                var rt=(RenderTexture)renderer.Render(times[i]);var previous=RenderTexture.active;var image=new Texture2D(320,180,TextureFormat.RGBA32,false);
                try
                {
                    RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,320,180),0,0);image.Apply();
                    File.WriteAllBytes(Path.Combine(folder,"unity"+i+".png"),image.EncodeToPNG());
                    var pixels=image.GetPixels32();var reference=File.ReadAllBytes(Path.Combine(folder,"reference"+i+".rgba"));int max=0,count=0;long total=0;
                    for(int y=0;y<180;y++)for(int x=0;x<320;x++)
                    {var c=pixels[(179-y)*320+x];int at=(y*320+x)*4;int[] diff={Math.Abs(c.r-reference[at]),Math.Abs(c.g-reference[at+1]),Math.Abs(c.b-reference[at+2])};foreach(int d in diff){max=Math.Max(max,d);total+=d;count++;}}
                    lines.Add(times[i]+"s: max="+max+" mean="+((double)total/count).ToString("F5"));
                    File.WriteAllLines(Path.Combine(folder,"unity-parity.txt"),lines);
                    Check(max<=4 && (double)total/count<.15,"Unity background agrees with both native DXBC passes at "+times[i]+"s (max "+max+"/255)");
                }
                finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
            }
        }
        static void End()
        {
            Application.logMessageReceived-=OnLog;var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();
            if(g!=null && original!=null){Set(g,"profile",original);Set(g,"profileSavePathOverride",null);}
            SessionState.EraseString(Key);original=null;Application.runInBackground=SessionState.GetBool(Key+"Background",false);if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        static void Tick()
        {
            stage=SessionState.GetString(Key,"");if(stage=="" || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(error!=null)throw new InvalidOperationException(error);
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+"Deadline",0))throw new TimeoutException(stage);
                if(stage=="restart"){if(EditorApplication.isPlayingOrWillChangePlaymode)return;Next("ready");EditorApplication.EnterPlaymode();return;}
                if(!EditorApplication.isPlaying)return;Application.runInBackground=true;EditorApplication.QueuePlayerLoopUpdate();
                foreach(EditorWindow w in Resources.FindObjectsOfTypeAll(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")))w.Repaint();
                var g=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(g==null)return;
                if(State(g)=="Error")throw new InvalidOperationException((string)Get(g,"error"));
                File.WriteAllText(Path.Combine(Folder,"unity-progress.txt"),stage+" / "+State(g));
                if(EditorApplication.timeSinceStartup<due)return;
                if(stage=="ready")
                {
                    if(!(bool)Get(g,"contentReady"))return;
                    BackdropParity(g);
                    CardGamma(g);
                    original=Profile(g);Set(g,"profile",new LocalProfile());Set(g,"profileSavePathOverride",Path.Combine(Folder,"fixture-profile.json"));
                    Call(g,"LoadNativePacks");Call(g,"RebuildMenuEntries");
                    Profile(g).soundscan.boostTickets=3;Call(g,"OpenMainMenu");Call(g,"ActivateMainItem",5);
                    Check((int)Get(g,"mainTransitionGraphic")==5,"Soundscan uses original main-menu HD transition graphic 5");Next("maps",2.1);
                }
                else if(stage=="maps")
                {
                    if(State(g)!="Soundscan" || (bool)Get(g,"mainTransition"))return;
                    Check(Profile(g).storyProgress==0,"Soundscan opens independently without changing story progress");
                    Check(((SoundscanCatalog)Get(g,"soundscanCatalog")).order.Length==18,"All 18 source map selections loaded");
                    Pixels("01-maps-background");Press(g,UnityEngine.InputSystem.Key.DownArrow);
                    Check((int)Get(g,"scanCursor")==1 && (double)Get(g,"scanOffset")>0 && (double)Get(g,"scanOffset")<30,"Map selection scrolls toward the next row instead of snapping");Next("map-scroll",.12);
                }
                else if(stage=="map-scroll")
                {
                    Pixels("17-map-scrolling");Press(g,UnityEngine.InputSystem.Key.UpArrow);Set(g,"scanOffset",0.0);Press(g,UnityEngine.InputSystem.Key.Enter);Check(Get(g,"scanPage").ToString()=="Paths","Enter opens real Intro to Soundscan paths");
                    Check(Profile(g).shopSoundscanProgress[0].paths.Length==12,"Generated routes are persisted to the fixture save");
                    Check((int)Get(g,"scanMapSlide")==1,"Opening a map starts the route page below the screen");
                    Profile(g).shopSoundscanProgress[0].paths[2].challenge=30;Set(g,"scanMapSlideOpened",Time.unscaledTimeAsDouble-.3);Next("map-opening",.03);
                }
                else if(stage=="map-opening")
                {
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.texture!=null && q.texture.width==90 && q.texture.height==120 && q.a.y>29 && q.a.y<180),"Actual route cards move upward through an intermediate entry frame");
                    Pixels("18-map-opening");Set(g,"scanMapSlideOpened",Time.unscaledTimeAsDouble-1);Next("paths",.1);
                }
                else if(stage=="paths")
                {
                    Pixels("02-paths");PathCrop(g);PathLayout();Press(g,UnityEngine.InputSystem.Key.RightArrow);Next("paths-heavy",.2);
                }
                else if(stage=="paths-heavy")
                {
                    Check((int)Get(g,"scanPath")==1,"Right selects Heavy Path");PathFrames();Pixels("13-heavy-selected");
                    Press(g,UnityEngine.InputSystem.Key.RightArrow);Next("paths-challenge",.2);
                }
                else if(stage=="paths-challenge")
                {
                    Check((int)Get(g,"scanPath")==2,"Right selects Challenge Path");PathFrames();Pixels("14-challenge-selected");
                    Press(g,UnityEngine.InputSystem.Key.LeftArrow);Press(g,UnityEngine.InputSystem.Key.LeftArrow);var p=Profile(g).shopSoundscanProgress.Find(m=>m.map==0);
                    var path=p.paths[0];var song=Array.Find(((Catalog)Get(g,"catalog")).songs,s=>s.id==path.song);var chart=song.charts[path.chart];pathTitleBefore=chart.title;chart.title="A deliberately long Soundscan route title that scrolls";
                    Set(g,"scanEpoch",Time.unscaledTimeAsDouble);Next("path-title-start",.2);
                }
                else if(stage=="path-title-start")
                {
                    Pixels("11-path-title-start");pathTitleHash=RegionHash(new Rect(27,49,67,10));Set(g,"scanEpoch",Time.unscaledTimeAsDouble-4);Next("path-title-end",.2);
                }
                else if(stage=="path-title-end")
                {
                    Check(RegionHash(new Rect(27,49,67,10))!=pathTitleHash,"Path song title visibly scrolls inside its dedicated rail");Pixels("12-path-title-scrolled");
                    Check(IsInk(94,50,0) && IsInk(112,50,0),"Scrolling text stays clear of the level badge and card rim");
                    var p=Profile(g).shopSoundscanProgress.Find(m=>m.map==0);var path=p.paths[0];Array.Find(((Catalog)Get(g,"catalog")).songs,s=>s.id==path.song).charts[path.chart].title=pathTitleBefore;
                    p.points=7400;p.claimed=new List<int>{0,1,2,3};
                    Press(g,UnityEngine.InputSystem.Key.Enter);Check(Get(g,"scanPage").ToString()=="Confirm","Route enters Soundscan confirmation");
                    Set(g,"scanBoost",1);((SoundscanPath)Get(g,"scanSelected")).challenge=3;Next("confirm",.5);
                }
                else if(stage=="confirm")
                {
                    Pixels("03-confirm");ConfirmFrames();var art=(Dictionary<string,Texture2D>)Get(g,"art");
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.texture==art["sp_songselect_newconfirm_difficulties_0"]),"Soundscan confirmation uses the source difficulty/record sheet");
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.texture==art["sp_songconfirm_arrows_0"] && Math.Abs(q.a.x-213)<.01 && Math.Abs(q.a.y-31)<.01),"Initial selection starts on Note Sounds at the top of the options panel");
                    Press(g,UnityEngine.InputSystem.Key.UpArrow);Check((int)Get(g,"scanRow")==4,"Up wraps directly from Note Sounds to Boost, skipping both vacant areas");
                    Press(g,UnityEngine.InputSystem.Key.DownArrow);Press(g,UnityEngine.InputSystem.Key.RightArrow);Check(Profile(g).noteSounds==1,"Note Sounds is the first actionable setting");
                    Press(g,UnityEngine.InputSystem.Key.DownArrow);Press(g,UnityEngine.InputSystem.Key.DownArrow);float speed=Profile(g).speed;Press(g,UnityEngine.InputSystem.Key.RightArrow);
                    Check(Profile(g).speed==speed+1,"Scroll Speed still responds on its shifted navigation index");Press(g,UnityEngine.InputSystem.Key.LeftArrow);
                    Press(g,UnityEngine.InputSystem.Key.Enter);Next("intro-disabled");
                }
                else if(stage=="intro-disabled")
                {
                    if(State(g)!="Intro")return;
                    for(int i=0;i<3;i++)Press(g,UnityEngine.InputSystem.Key.Tab);
                    Check(State(g)=="Intro" && !(bool)Get(g,"developerPerfectRun"),"Three Tab presses cannot skip an opening with developer options disabled");Next("playing");
                }
                else if(stage=="playing")
                {
                    if(State(g)!="Playing")return;
                    Check(Profile(g).soundscan.boostTickets==2,"Actual start consumes exactly one ticket");
                    var disk=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Path.Combine(Folder,"fixture-profile.json")));
                    Check(disk.soundscan.boostTickets==2,"Ticket debit survives a reload");
                    Check(((DecryptionGauge)Get(g,"gauge")).Mode==4,"Actual play uses SOUNDSCAN gauge instead of the normal profile gauge");
                    Check(Math.Abs(((AudioSource)Get(g,"music")).pitch-1.1f)<.001,"110% song-speed challenge is applied to audio");
                    Pixels("04-play");var session=(RhythmSession)Get(g,"session");if(Get(g,"wholeIc")!=null)Call(g,"CompleteWholeIcTheory");else session.Tick(session.EndTime+1,true);Call(g,"Finish");
                    int ep=Profile(g).shopSoundscanProgress.Find(m=>m.map==0).points;
                    Check(ep>7500 && ep<9000,"Actual result adds EP and crosses the song reward threshold");
                    Check(Profile(g).points==0 && Profile(g).battery==0,"Soundscan result does not also credit ordinary-play currency");
                    Call(g,"Finish");Check(Profile(g).shopSoundscanProgress.Find(m=>m.map==0).points==ep,"Re-entering result calculation cannot award EP twice");
                    var catalog=(Catalog)Get(g,"catalog");var song=Array.Find(catalog.songs,s=>s.id==133);
                    Check(SoundscanLogic.SongUnlocked(Profile(g),song,song.charts[0]),"Song 133 unlocks from real Intro map progress");
                    Next("results",.5);
                }
                else if(stage=="results")
                {
                    if(State(g)!="Results" || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(g,"state")))return;
                    if(Time.unscaledTimeAsDouble-(double)Get(g,"resultOpened")<Math.Max(6.5,(double)Get(g,"resultLeadIn")+1.5))return;
                    Pixels("04b-soundscan-results");var art=(Dictionary<string,Texture2D>)Get(g,"art");
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.texture==art["sp_2023res_earningwindow_2"]),"Soundscan results use the original EP earnings frame instead of the ordinary currency frame");
                    Check(!PixelCanvas.RecordedQuads.Any(q=>q.texture==art["sp_2023res_boost_0"] || q.texture==art["sp_2023res_boost_1"] || q.texture==art["sp_2023res_boost_2"] || q.texture==art["sp_2023res_boost_3"]),"Ordinary Points/Battery boost glyphs do not leak into Soundscan earnings");
                    Call(g,"BackToSongs");Check(State(g)=="Soundscan" && Get(g,"scanPage").ToString()=="Paths","Results return to the same Soundscan map");
                    ((Queue<SoundscanReward>)Get(g,"scanRewards")).Clear();Next("transactions",.2);
                }
                else if(stage=="transactions")
                {
                    Profile(g).points=5000;int tickets=Profile(g).soundscan.boostTickets;Set(g,"profileSavePathOverride",Folder);
                    Call(g,"OpenScanMap",99);Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(Profile(g).points==5000 && Profile(g).soundscan.boostTickets==tickets,"Failed ticket save rolls back both currency and inventory");
                    Set(g,"profileSavePathOverride",Path.Combine(Folder,"fixture-profile.json"));Set(g,"saveWarning","");Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(Profile(g).points==4500 && Profile(g).soundscan.boostTickets==tickets+1,"Ticket exchange purchases with real points");
                    Profile(g).soundscan.medals=4;Call(g,"OpenScanMap",100);Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(Profile(g).soundscan.progressBoost==1 && SoundscanLogic.FreeMedals(Profile(g).soundscan)==3,"Medal allocation saves a real EP multiplier");
                    Profile(g).soundscan.arcadeTickets=1;Call(g,"OpenScanMap",102);Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(Profile(g).soundscan.arcadeTickets==0 && Profile(g).soundscan.arcade[0].paths.Length==3,"Arcade starts a persisted three-route run using one ticket");
                    Call(g,"OpenScanMap",102);Press(g,UnityEngine.InputSystem.Key.Enter);
                    Check(Profile(g).soundscan.arcadeTickets==0 && Profile(g).soundscan.arcade.Count==1,"Resuming an existing Arcade run does not consume another ticket");
                    Next("arcade",.4);
                }
                else if(stage=="arcade")
                {
                    Pixels("05-arcade");Press(g,UnityEngine.InputSystem.Key.Enter);Check(Get(g,"scanPage").ToString()=="Confirm","Arcade route opens its real confirmation page");Next("arcade-confirm",.5);
                }
                else if(stage=="arcade-confirm")
                {
                    Pixels("05b-arcade-confirm");
                    Check(WhiteRegion(new RectInt(212,118,104,32)),"Arcade also aligns its actual options to the top and reserves the bottom");
                    Press(g,UnityEngine.InputSystem.Key.UpArrow);Check((int)Get(g,"scanRow")==3,"Arcade navigation wraps over its four actual settings without a hidden Boost or start row");
                    Press(g,UnityEngine.InputSystem.Key.Escape);Check(Get(g,"scanPage").ToString()=="ArcadePaths","Escape from Arcade confirmation returns to its routes");
                    Set(g,"lifeFailed",false);Set(g,"scanEarnings",new SoundscanEarnings(100,0,0,100,false));Set(g,"gauge",new DecryptionGauge(7,0,0,82));
                    for(int i=0;i<10;i++)Call(g,"CompleteArcadeSong");
                    Check(Profile(g).soundscan.arcade[0].rewardPending && Profile(g).soundscan.arcade[0].stage==11,"Ten Arcade clears reach a single pending reward");
                    Set(g,"scanRow",3);long cap=Profile(g).pointsCapacity;Call(g,"ClaimArcadeReward");
                    Check(Profile(g).pointsCapacity>cap && Profile(g).soundscan.arcade.Count==0,"Arcade reward expands capacity and closes the run");
                    long after=Profile(g).pointsCapacity;Call(g,"ClaimArcadeReward");Check(Profile(g).pointsCapacity==after,"Arcade reward cannot be claimed twice");
                    Call(g,"CloseSoundscan");Set(g,"mainTransition",false);EnumField(g,"state","Songs");
                    var catalog=(Catalog)Get(g,"catalog");var packs=(NativePack[])Get(g,"nativePacks");Profile(g).pack=Array.FindIndex(packs,p=>p.key=="boundary-shatter");Call(g,"RebuildMenuEntries");
                    var entries=(System.Collections.IList)Get(g,"menuEntries");int chosen=0,length=0;
                    for(int i=0;i<entries.Count;i++){var row=entries[i];int song=(int)row.GetType().GetField("song").GetValue(row);if(catalog.songs[song].title.Length>length){chosen=i;length=catalog.songs[song].title.Length;}}
                    Call(g,"SelectMenuEntry",chosen);Set(g,"menuScroll",(double)chosen);Set(g,"menuTitleEpoch",Time.unscaledTimeAsDouble);Next("marquee-start",.2);
                }
                else if(stage=="marquee-start")
                {
                    titleHash=Pixels("06-shatter-title-start",true);
                    Check(PixelCanvas.RecordedQuads.Any(q=>Math.Abs(q.clip.xMin-26)<.01 && Math.Abs(q.clip.width-145)<.01 && Math.Abs(q.clip.yMin-92)<.01),"Long title glyphs use a bounded 145-pixel viewport");
                    Set(g,"menuTitleEpoch",Time.unscaledTimeAsDouble-4);Next("marquee-end",.2);
                }
                else if(stage=="marquee-end")
                {
                    Check(Pixels("07-shatter-title-scrolled",true)!=titleHash,"Production GPU title pixels move while the selection stays fixed");
                    Set(g,"profile",new LocalProfile());Call(g,"LoadNativePacks");Call(g,"RebuildMenuEntries");Set(g,"mainTransition",false);Call(g,"OpenSoundscan",false);Press(g,UnityEngine.InputSystem.Key.Tab);
                    Check(Profile(g).shopSoundscanProgress.Count==0 && !Profile(g).developerOptions,"Tab does nothing in a normal profile with developer options disabled");
                    var options=(SystemOptionCatalog)Get(g,"systemOptionCatalog");options.Initialize(Profile(g));
                    Set(g,"optionsTab",3);Set(g,"optionsCursor",options.categories[3].options.Length-1);Set(g,"optionsActive",false);
                    EnumField(g,"state","Options");Call(g,"ToggleDeveloperOptions");
                    var disk=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Path.Combine(Folder,"fixture-profile.json")));
                    Check(disk.developerOptions,"The settings action persists the developer option through the production save path");Next("developer-settings",.3);
                }
                else if(stage=="developer-settings")
                {
                    Pixels("08-developer-settings");Call(g,"OpenSoundscan",false);Press(g,UnityEngine.InputSystem.Key.Tab);
                    Check(SoundscanLogic.Progress(Profile(g),0)==500,"One Tab on the selected map adds exactly 500 EP");
                    var disk=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(Path.Combine(Folder,"fixture-profile.json")));
                    Check(SoundscanLogic.Progress(disk,0)==500,"Developer EP and rewards survive an actual fixture reload");
                    Set(g,"profileSavePathOverride",Folder);Press(g,UnityEngine.InputSystem.Key.Tab);
                    Check(SoundscanLogic.Progress(Profile(g),0)==500,"Failed developer EP save rolls back the full progress transaction");Set(g,"profileSavePathOverride",Path.Combine(Folder,"fixture-profile.json"));Set(g,"saveWarning","");
                    for(int i=0;i<14;i++)Press(g,UnityEngine.InputSystem.Key.Tab);
                    var song=Array.Find(((Catalog)Get(g,"catalog")).songs,s=>s.id==133);
                    Check(SoundscanLogic.Progress(Profile(g),0)==7500 && NativeLibrary.IsPlayable(Profile(g),song,song.charts[0]),"Fifteen actual Tab presses grant the real Intro song unlock");
                    Check(((Queue<SoundscanReward>)Get(g,"scanRewards")).Count==0,"Developer steps refresh the map directly without blocking reward popups");
                    Call(g,"OpenScanMap",0);Press(g,UnityEngine.InputSystem.Key.Tab);Check(SoundscanLogic.Progress(Profile(g),0)==8000,"Tab also advances and refreshes the active route page");
                    for(int i=0;i<8;i++)Press(g,UnityEngine.InputSystem.Key.Tab);
                    var p=Profile(g).shopSoundscanProgress.Find(m=>m.map==0);
                    Check(p.points==12000 && p.reserve==0 && p.gate>0,"Developer steps pass Gates and stop at the real map cap");
                    int claimed=p.claimed.Count;long battery=Profile(g).battery;Press(g,UnityEngine.InputSystem.Key.Tab);
                    Check(p.claimed.Count==claimed && Profile(g).battery==battery,"A completed developer map cannot duplicate its rewards");
                    EnumField(g,"scanPage","Maps");Set(g,"scanCursor",((List<int>)Get(g,"scanMaps")).IndexOf(8));Set(g,"scanOffset",30.0*(int)Get(g,"scanCursor"));Set(g,"scanEpoch",Time.unscaledTimeAsDouble);
                    Next("map-title-start",.2);
                }
                else if(stage=="map-title-start")
                {
                    Pixels("09-long-map-title-start");mapTitleHash=RegionHash(new Rect(9,79,154,11));Set(g,"scanEpoch",Time.unscaledTimeAsDouble-5);Next("map-title-end",.2);
                }
                else if(stage=="map-title-end")
                {
                    Check(RegionHash(new Rect(9,79,154,11))!=mapTitleHash,"Long map title visibly scrolls inside its selected card viewport");Pixels("10-long-map-title-scrolled");
                    Check(Profile(g).storyProgress==0 && Profile(g).records.Count==0 && Profile(g).shopPurchases.Count==0,"Developer EP cannot forge story flags, play scores or Shop ownership");
                    Call(g,"ToggleDeveloperOptions");int before=SoundscanLogic.Progress(Profile(g),8);Press(g,UnityEngine.InputSystem.Key.Tab);
                    Check(!Profile(g).developerOptions && SoundscanLogic.Progress(Profile(g),8)==before,"Turning developer options back off disables Tab immediately");
                    Set(g,"profile",new LocalProfile());Call(g,"LoadNativePacks");Call(g,"RebuildMenuEntries");Call(g,"OpenSoundscan",false);Call(g,"OpenScanMap",1);
                    var progress=Profile(g).shopSoundscanProgress.Find(m=>m.map==1);progress.points=9000;progress.gate=1;Set(g,"scanDifficulty",3);Call(g,"NormalizeScanGateDifficulty");
                    var path=(SoundscanPath)Call(g,"CurrentScanPath");var song=Array.Find(((Catalog)Get(g,"catalog")).songs,s=>s.id==path.song);
                    Check((int)Get(g,"scanDifficulty")==2 && NativeLibrary.Slot(song.charts[path.chart])==2,"An Encore selection arriving at a three-chart Gate becomes Finale in both state and chart");Next("gate-finale",.8);
                }
                else if(stage=="gate-finale")
                {
                    Pixels("19-gate-finale");var art=(Dictionary<string,Texture2D>)Get(g,"art");
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.texture==art["sp_pyro_difficultysel_2"]),"The visible Gate difficulty selector agrees with its Finale chart");
                    Press(g,UnityEngine.InputSystem.Key.DownArrow);Check((int)Get(g,"scanDifficulty")==0,"Gate navigation wraps across actual available difficulties");Set(g,"scanDifficulty",3);Call(g,"ConfirmScanPath");
                    Check((int)Get(g,"scanDifficulty")==2,"Gate confirmation also resolves the missing Encore before calculating its multiplier");Press(g,UnityEngine.InputSystem.Key.Escape);
                    var rewards=(Queue<SoundscanReward>)Get(g,"scanRewards");rewards.Clear();rewards.Enqueue(new SoundscanReward{type=0,amount=8});rewards.Enqueue(new SoundscanReward{type=1,amount=2});
                    var data=(SoundscanCatalog)Get(g,"soundscanCatalog");foreach(int type in new[]{2,3,4,5,6,7,10,12})rewards.Enqueue(data.maps.SelectMany(m=>m.rewards).First(r=>r.type==type));
                    Call(g,"SyncScanRewardPopup");Set(g,"scanRewardOpened",Time.unscaledTimeAsDouble-2);Next("reward-batteries",.1);
                }
                else if(stage=="reward-batteries")
                {
                    Pixels("20-reward-batteries");Check(IsInk(67,4,128),"Reward veil darkens a white frame to native half brightness");
                    var border=LogicalPixel(66,77);Check(Math.Abs(border.r-40)<=1 && Math.Abs(border.g-220)<=1 && Math.Abs(border.b-167)<=1,"Reward box retains its original green inner rim");
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.texture!=null && q.texture.width==190 && q.texture.height==29 && Math.Abs(q.a.x-65)<.01 && Math.Abs(q.a.y-76)<.01),"Reward title and detail are composed inside the source 190 by 29 box");
                    Press(g,UnityEngine.InputSystem.Key.Enter);Check(((Queue<SoundscanReward>)Get(g,"scanRewards")).Peek().type==1,"Confirm advances to the next already-granted reward");Next("reward-tickets",.1);
                }
                else if(stage=="reward-tickets")
                {
                    Pixels("21-reward-tickets");Press(g,UnityEngine.InputSystem.Key.Enter);Next("reward-other-types",.05);
                }
                else if(stage=="reward-other-types")
                {
                    var reward=((Queue<SoundscanReward>)Get(g,"scanRewards")).Peek();Pixels("reward-type-"+reward.type);
                    int width=reward.type==7?210:190;
                    Check(PixelCanvas.RecordedQuads.Any(q=>q.texture!=null && q.texture.width==width && q.texture.height==29 && Math.Abs(q.a.x-(160-width/2))<.01 && Math.Abs(q.a.y-76)<.01),"Actual popup renders both caption lines in its centred frame for reward type "+reward.type);
                    if(reward.type==7)
                    {
                        apocalypsePopupHash=RegionHash(new Rect(55,76,210,29));Set(g,"scanRewardOpened",Time.unscaledTimeAsDouble-10);Next("reward-apocalypse-still",.1);return;
                    }
                    Press(g,UnityEngine.InputSystem.Key.Enter);if(reward.type!=12){Next("reward-other-types",.05);return;}
                    Check((bool)Get(g,"scanRewardClosing"),"The final reward starts the source close animation");
                    Set(g,"scanRewardCloseOpened",Time.unscaledTimeAsDouble-1.1);Call(g,"UpdateSoundscan");Check(((Queue<SoundscanReward>)Get(g,"scanRewards")).Count==0,"Closing the reward releases route input after the animation");
                    Check(Profile(g).battery==0 && Profile(g).soundscan.boostTickets==0,"Dismissing visual reward messages cannot award their contents a second time");
                    Press(g,UnityEngine.InputSystem.Key.Escape);Check((int)Get(g,"scanMapSlide")==-1,"Returning to map selection starts the reverse route slide");Next("map-closing",.15);
                }
                else if(stage=="reward-apocalypse-still")
                {
                    Pixels("reward-apocalypse-still");Check(apocalypsePopupHash==RegionHash(new Rect(55,76,210,29)),"Apocalypse title and hint remain centred and stationary after ten seconds in the widened popup");
                    var font=JsonUtility.FromJson<BitmapFontData>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"Vivid/Fonts/fnt_monacovs.json")));
                    var metrics=new BitmapFontMetrics(font);Check(metrics.Measure("Unlocked Apocalypse Challenge!")<=204 && metrics.Measure("You may find it in Betweenspace.")<=204,"The widened popup fits both complete Apocalypse sentences within its text margins");
                    Press(g,UnityEngine.InputSystem.Key.Enter);Next("reward-other-types",.05);
                }
                else if(stage=="map-closing")
                {
                    Pixels("22-map-closing");Check(PixelCanvas.RecordedQuads.Any(q=>q.texture!=null && q.texture.width==274 && q.texture.height==120 && q.a.y>29),"Gate route slides below its settled position while maps reappear");
                    gateCase=0;StartMvurbdGateTest(g);
                }
                else if(stage=="mvurbd-intro")
                {
                    if(State(g)!="Intro")return;
                    var catalog=(Catalog)Get(g,"catalog");var song=catalog.songs[(int)Get(g,"songIndex")];var chart=song.charts[(int)Get(g,"chartIndex")];
                    Check(song.id==140 && chart.noteMechanicsOnly && !(bool)Get(g,"autoplay"),"MVURBD regression loads the real stage-preview chart outside review Autoplay, case "+gateCase);
                    var before=Profile(g).shopSoundscanProgress.Find(m=>m.map==12);int points=before.points,index=before.gate;
                    if(gateCase%2==1)for(int i=0;i<3;i++)Press(g,UnityEngine.InputSystem.Key.Tab);
                    else{var session=(RhythmSession)Get(g,"session");if(Get(g,"wholeIc")!=null)Call(g,"CompleteWholeIcTheory");else session.Tick(session.EndTime+1,true);Call(g,"Finish");}
                    var after=Profile(g).shopSoundscanProgress.Find(m=>m.map==12);var disk=Disk().shopSoundscanProgress.Find(m=>m.map==12);
                    Check(after.gate==index+1 && after.points>points && after.reserve==0,"Passing MVURBD advances its Gate and restores the reserved 487 EP, case "+gateCase);
                    Check(disk.gate==after.gate && disk.points==after.points && disk.reserve==0,"MVURBD Gate completion survives a fixture save/reload, case "+gateCase);
                    if(gateCase%2==1)Check((bool)Get(g,"developerPerfectRun") && Records(Profile(g))==gateRecords && Records(Disk())==gateRecords,"Three-Tab MVURBD completion advances progress without changing an existing score, case "+gateCase);
                    else Check(Profile(g).Find(NativeLibrary.RecordKey(song,chart,false)).score==1010000,"A non-review MVURBD result retains its normal separate preview score, case "+gateCase);
                    Call(g,"ApplySoundscanResult");Check(after.points==disk.points && after.gate==disk.gate && after.reserve==0,"Repeated MVURBD result cannot duplicate EP or Gate clearance, case "+gateCase);
                    Next("mvurbd-results",.2);
                }
                else if(stage=="mvurbd-results")
                {
                    if(State(g)!="Results" || PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Get(g,"state")))return;
                    Pixels("mvurbd-gate-"+gateCase);Call(g,"BackToSongs");Check(Get(g,"scanPage").ToString()=="Paths" && Call(g,"CurrentScanPath")!=null && SoundscanLogic.Gate(((SoundscanCatalog)Get(g,"soundscanCatalog")).maps[12],Profile(g).shopSoundscanProgress.Find(m=>m.map==12))==null,"MVURBD result returns to playable routes beyond the completed Gate, case "+gateCase);
                    ((Queue<SoundscanReward>)Get(g,"scanRewards")).Clear();if(++gateCase<6)StartMvurbdGateTest(g);else StartDeveloperClearTests(g);
                }
                else if(stage=="developer-scan-intro")
                {
                    if(State(g)!="Intro")return;
                    Check(Profile(g).soundscan.boostTickets==3,"F8 review entry has not yet paid the selected Boost ticket");
                    Press(g,UnityEngine.InputSystem.Key.Tab);Set(g,"developerIntroTabUntil",Time.unscaledTimeAsDouble-1);Press(g,UnityEngine.InputSystem.Key.Tab);Press(g,UnityEngine.InputSystem.Key.Tab);
                    Check(State(g)=="Intro" && (int)Get(g,"developerIntroTabs")==2,"Expired presses reset; two consecutive Tab presses cannot finish the song");
                    Press(g,UnityEngine.InputSystem.Key.Tab);Check(State(g)=="Results" && (bool)Get(g,"developerPerfectRun"),"The third consecutive Tab in the real opening goes directly to results");
                    var session=(RhythmSession)Get(g,"session");Check(session.Score==1010000 && session.Counts[0]==session.TotalUnits && session.ExScore==3*session.TotalUnits && session.MaxCombo==session.TotalUnits,"Developer result is a real all-A-CRIT theoretical session");
                    Check(Records(Profile(g))==developerRecords && Records(Disk())==developerRecords,"Developer Soundscan completion preserves every existing record in memory and on disk");
                    Check(Profile(g).soundscan.boostTickets==2 && Disk().soundscan.boostTickets==2,"Developer completion pays the selected Boost exactly once, including F8 review entry");
                    int ep=SoundscanLogic.Progress(Profile(g),0);Check(ep>7500 && SoundscanLogic.Progress(Disk(),0)==ep,"Developer perfect clear grants and persists normal EP");
                    var song=Array.Find(((Catalog)Get(g,"catalog")).songs,s=>s.id==133);Check(NativeLibrary.IsPlayable(Profile(g),song,song.charts[0]),"Developer earned EP grants the real song unlock");
                    for(int i=0;i<3;i++)Press(g,UnityEngine.InputSystem.Key.Tab);Call(g,"ApplySoundscanResult");
                    Check(SoundscanLogic.Progress(Profile(g),0)==ep && Profile(g).soundscan.boostTickets==2 && Records(Profile(g))==developerRecords,"Repeated Tab or reward calculation cannot duplicate EP, ticket charges or records");Next("developer-scan-results");
                }
                else if(stage=="developer-scan-results")
                {
                    if(State(g)!="Results" || Time.unscaledTimeAsDouble-(double)Get(g,"resultOpened")<Math.Max(6.5,(double)Get(g,"resultLeadIn")+1.5))return;
                    Pixels("15-developer-perfect-soundscan");((Queue<SoundscanReward>)Get(g,"scanRewards")).Clear();Call(g,"CloseSoundscan");Set(g,"mainTransition",false);EnumField(g,"state","Songs");Set(g,"autoplay",false);
                    var catalog=(Catalog)Get(g,"catalog");Profile(g).pack=Array.FindIndex((NativePack[])Get(g,"nativePacks"),p=>p.key=="all");((SongMenuSelection)Get(g,"difficultySelection")).Select(0);Call(g,"RebuildMenuEntries");
                    var rows=(System.Collections.IList)Get(g,"menuEntries");int at=-1;for(int i=0;i<rows.Count;i++){var row=rows[i];if(catalog.songs[(int)row.GetType().GetField("song").GetValue(row)].id==133){at=i;break;}}
                    Check(at>=0,"Ordinary developer test can select the newly unlocked song");Call(g,"SelectMenuEntry",at);Set(g,"menuScroll",(double)at);
                    var song=catalog.songs[(int)Get(g,"songIndex")];var chart=song.charts[(int)Get(g,"chartIndex")];Profile(g).records.Add(new BestRecord{key=NativeLibrary.RecordKey(song,chart,false),score=876543,maxCombo=12});
                    Profile(g).points=Profile(g).battery=0;developerRecords=Records(Profile(g));Call(g,"Save");Call(g,"OpenSongConfirm");Press(g,UnityEngine.InputSystem.Key.Enter);Next("developer-normal-intro");
                }
                else if(stage=="developer-normal-intro")
                {
                    if(State(g)!="Intro")return;
                    Check(!(bool)Get(g,"developerPerfectRun") && (int)Get(g,"developerIntroTabs")==0,"A new run clears the developer result marker and Tab count");
                    for(int i=0;i<3;i++)Press(g,UnityEngine.InputSystem.Key.Tab);
                    Check(State(g)=="Results" && ((RhythmSession)Get(g,"session")).Score==1010000,"Ordinary play supports the same three-Tab theoretical completion");
                    Check(Profile(g).points>0 && Profile(g).battery>0 && Disk().points==Profile(g).points && Disk().battery==Profile(g).battery,"Ordinary developer rewards reach both wallets and survive a reload");
                    Check(Records(Profile(g))==developerRecords && Records(Disk())==developerRecords,"Ordinary developer completion never creates or updates a record");
                    long points=Profile(g).points,battery=Profile(g).battery;Call(g,"ComputeLocalEarnings");Check(Profile(g).points==points && Profile(g).battery==battery,"Ordinary developer rewards are credited once");Next("developer-normal-results");
                }
                else if(stage=="developer-normal-results")
                {
                    if(State(g)!="Results" || Time.unscaledTimeAsDouble-(double)Get(g,"resultOpened")<Math.Max(6.5,(double)Get(g,"resultLeadIn")+1.5))return;
                    Pixels("16-developer-perfect-ordinary");Call(g,"BackToSongs");Profile(g).developerOptions=false;Call(g,"OpenSongConfirm");Press(g,UnityEngine.InputSystem.Key.Enter);Next("developer-next-run");
                }
                else if(stage=="developer-next-run")
                {
                    if(State(g)!="Intro")return;
                    Check(!(bool)Get(g,"developerPerfectRun"),"The no-record marker cannot leak into a later normal play");
                    var session=(RhythmSession)Get(g,"session");if(Get(g,"wholeIc")!=null)Call(g,"CompleteWholeIcTheory");else session.Tick(session.EndTime+1,true);Call(g,"Finish");
                    var catalog=(Catalog)Get(g,"catalog");var song=catalog.songs[(int)Get(g,"songIndex")];var chart=song.charts[(int)Get(g,"chartIndex")];
                    Check(Profile(g).Find(NativeLibrary.RecordKey(song,chart,false)).score==1010000 && Records(Disk())==Records(Profile(g)),"The next ordinary run still saves its genuine score normally");
                    byte[] after=File.Exists(ProfileStore.FilePath)?File.ReadAllBytes(ProfileStore.FilePath):null;
                    Check(playerBefore==null?after==null:after!=null && playerBefore.SequenceEqual(after),"Real player save remains byte-for-byte unchanged");
                    File.WriteAllText(Path.Combine(Folder,"unity-result.txt"),"PASS: "+checks.Count+" actual Unity checks.\n"+string.Join("\n",checks)+"\n");End();
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Folder,"unity-result.txt"),"FAIL at "+stage+"\n"+e.GetBaseException()+"\n"+string.Join("\n",checks));End();}
        }
    }
}
