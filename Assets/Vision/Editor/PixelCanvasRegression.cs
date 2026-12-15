using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using System.Reflection;

namespace VisionStarchasers.Editor
{
    // Opt-in request file. Runs the PRODUCTION Unity renderer and reads its GPU
    // output; no replacement D3D vertex shader, layout or draw implementation.
    [InitializeOnLoad]
    public static class PixelCanvasRegression
    {
        static double next;
        static RhythmSession sessionBeforeResultProbe;
        static bool resultProbeActive;
        static string Folder=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","UnityRender");
        [Serializable] sealed class Result{public string revision,status,error,graphicsDevice,unityVersion;public int width,height,checks;public string[] failures;}
        static PixelCanvasRegression(){EditorApplication.update+=CheckRequest;}
        static void CheckRequest()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+1;
            string shopBuild=SessionState.GetString("VoidEternity.ShopBuildPending","");
            if(shopBuild!="")
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode)return;
                SessionState.EraseString("VoidEternity.ShopBuildPending");
                if(shopBuild=="linux")ReviewBuild.BuildShopLinux();else ReviewBuild.BuildShopWindows();return;
            }
            if(SessionState.GetBool("VoidEternity.LinuxBuildPending",false))
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode)return;
                SessionState.SetBool("VoidEternity.LinuxBuildPending",false);BuildLinux();return;
            }
            if(SessionState.GetBool("VoidEternity.RenderRefreshPending",false))
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode)return;
                SessionState.SetBool("VoidEternity.RenderRefreshPending",false);AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);return;
            }
            string refresh=Path.Combine(Folder,"refresh.txt");
            if(File.Exists(refresh))
            {
                File.Delete(refresh);
                if(EditorApplication.isPlaying)
                {
                    SessionState.SetBool("VoidEternity.RenderRefreshPending",true);
                    SessionState.SetBool("VoidEternity.RenderRefreshWasPlaying",true);EditorApplication.ExitPlaymode();return;
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);return;
            }
            if(SessionState.GetString("VoidEternity.RenderSmoke","")!=""){next=0;TickSmoke();return;}
            string request=Path.Combine(Folder,"request-v2.txt");if(!File.Exists(request))return;
            string revision=File.ReadAllText(request).Trim();
            if(revision=="release-features"){File.Delete(request);ReleaseFeatureRegression.Start();return;}
            if(revision=="startup-skip"){File.Delete(request);ReleaseFeatureRegression.StartStartupSkip();return;}
            if(revision=="native-options"){File.Delete(request);NativeOptionsRegression.Start();return;}
            if(revision=="marenol-shader"){File.Delete(request);MarenolShaderRegression.Run();return;}
            if(revision=="native-filter-shaders"){File.Delete(request);NativeFilterRegression.Compile();return;}
            if(revision=="song-menu-persistence"){File.Delete(request);SongMenuPersistenceRegression.Start();return;}
            if(revision=="soundscan"){File.Delete(request);SoundscanRegression.Start();return;}
            if(revision=="ic-gimmicks"){File.Delete(request);IcGimmickRegression.Start();return;}
            if(revision=="whole-ic"){File.Delete(request);WholeIcRegression.Start();return;}
            if(revision=="adopt-ic-gamma")
            {File.Delete(request);PlayerSettings.colorSpace=ColorSpace.Gamma;AssetDatabase.Refresh();return;}
            if(revision=="ic-playback"){File.Delete(request);IcPlaybackRegression.Start();return;}
            if(revision=="ic-stargazers-skin"){File.Delete(request);IcPlaybackRegression.StartStargazersSkin();return;}
            if(revision=="locked-songs"){File.Delete(request);LockedSongRegression.Start();return;}
            if(revision=="pack-select"){File.Delete(request);PackSelectRegression.Start();return;}
            if(revision=="boot-menu"){File.Delete(request);BootMenuRegression.Start();return;}
            if(revision=="shop"){File.Delete(request);ShopRegression.Start();return;}
            if(revision=="whole-ic-manual"){File.Delete(request);WholeIcRegression.StartManual();return;}
            if(revision=="whole-ic-video"){File.Delete(request);WholeIcRegression.StartVideo();return;}
            if(revision=="build-shop-linux" || revision=="build-shop-windows")
            {
                File.Delete(request);SessionState.SetString("VoidEternity.ShopBuildPending",revision.Substring(11));
                if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();return;
            }
            if(revision=="layout-audit"){File.Delete(request);LayoutAuditCapture.Start();return;}
            if(revision=="menu-chrome"){File.Delete(request);MenuChromeRegression.Start();return;}
            if(revision.StartsWith("menu-perf-",StringComparison.Ordinal)){File.Delete(request);MenuScrollRegression.Start(revision);return;}
            if(revision=="viewstate"){File.Delete(request);CaptureViewState();return;}
            if(revision=="failure"){File.Delete(request);FailureRegression.Validate();return;}
            if(revision=="smoke"){File.Delete(request);StartSmoke();return;}
            if(revision=="review"){File.Delete(request);StartSmoke();SessionState.SetBool("VoidEternity.RenderSmokeStartedPlay",false);return;}
            if(revision=="build-linux")
            {
                File.Delete(request);SessionState.SetBool("VoidEternity.LinuxBuildPending",true);
                if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();return;
            }
            if(revision!="legacy" && revision!="mesh")return;
            File.Delete(request);Run(revision);
        }
        [MenuItem("Void Eternity/Validate Actual Unity Renderer")]
        public static void RunMenu()=>Run("manual");
        public static void ValidateAndCapture(){Run("mesh");StartSmoke();}
        static PixelCanvas.Quad Quad(Texture texture,float x,float y,float width,float height,bool hd=false)
        =>new PixelCanvas.Quad{texture=texture,a=new Vector2(x,y),b=new Vector2(x+width,y),c=new Vector2(x+width,y+height),d=new Vector2(x,y+height),uv=new Rect(0,0,1,1),clip=new Rect(0,0,320,180),color=Color.white,highResolution=hd};
        public static void Run(string revision)
        {
            Directory.CreateDirectory(Folder);
            var result=new Result{revision=revision,graphicsDevice=SystemInfo.graphicsDeviceType+" / "+SystemInfo.graphicsDeviceName,unityVersion=Application.unityVersion,width=1280,height=720};
            var failures=new List<string>();var previous=RenderTexture.active;
            Texture2D pattern=null,read=null;RenderTexture target=null;
            try
            {
                if(PixelCanvas.Surface!=null)Save(PixelCanvas.Surface,Path.Combine(Folder,revision+"-game-canvas.png"));
                target=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){filterMode=FilterMode.Point};target.Create();
                pattern=new Texture2D(64,64,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[64*64];
                for(int y=0;y<64;y++)for(int x=0;x<64;x++)pixels[y*64+x]=new Color32((byte)(x<32?255:0),(byte)(x<32?0:255),(byte)(y<32?0:255),255);
                pattern.SetPixels32(pixels);pattern.Apply();
                var commands=new List<PixelCanvas.Quad>{Quad(pattern,10,10,20,20),Quad(pattern,60,20,100,100,true),Quad(Texture2D.whiteTexture,185,12,1,14)};
                var clip=Quad(pattern,200,40,40,40);clip.clip=new Rect(205,45,25,25);commands.Add(clip);
                // A later opaque pixel layer must cover high-resolution artwork.
                var cover=Quad(Texture2D.whiteTexture,100,50,10,20);cover.color=Color.yellow;commands.Add(cover);
                var translucent=Quad(Texture2D.whiteTexture,250,120,10,10);translucent.color=new Color(1,1,1,.5f);commands.Add(translucent);
                var deathBase=Quad(Texture2D.whiteTexture,240,140,20,20);deathBase.color=new Color(.8f,.6f,.4f);commands.Add(deathBase);
                var deathTint=Quad(Texture2D.whiteTexture,240,140,20,20);deathTint.color=Color.cyan;deathTint.subtractive=true;commands.Add(deathTint);
                commands.Add(Quad(Texture2D.whiteTexture,245,145,2,2));
                PixelCanvas.RenderQuads(commands,target);
                Save(target,Path.Combine(Folder,revision+"-production-probe.png"));
                RenderTexture.active=target;read=new Texture2D(1280,720,TextureFormat.RGBA32,false);read.ReadPixels(new Rect(0,0,1280,720),0,0);read.Apply();
                Action<int,int,Color,string> check=(x,y,expected,label)=>
                {result.checks++;var actual=read.GetPixel(x,719-y);if(Math.Abs(actual.r-expected.r)>.025 || Math.Abs(actual.g-expected.g)>.025 || Math.Abs(actual.b-expected.b)>.025)failures.Add(label+" actual="+actual+" expected="+expected);};
                check(12*4,12*4,Color.magenta,"Pixel texture top-left UV");check(28*4,12*4,Color.cyan,"Pixel texture top-right UV");
                check(12*4,28*4,Color.red,"Pixel texture bottom-left UV");check(28*4,28*4,Color.green,"Pixel texture bottom-right UV");
                check(70*4,30*4,Color.magenta,"HD jacket top-left UV");check(150*4,110*4,Color.green,"HD jacket bottom-right UV");
                check(185*4,15*4,Color.white,"One logical-pixel frame");check(184*4,15*4,Color.black,"No frame overflow");
                check(202*4,50*4,Color.black,"Group clipping outside");check(210*4,50*4,Color.magenta,"Group clipping inside");
                check(104*4,60*4,Color.yellow,"Later overlay covers HD jacket");
                float mixed=QualitySettings.activeColorSpace==ColorSpace.Linear?Mathf.LinearToGammaSpace(.5f):.5f;
                check(255*4,125*4,new Color(mixed,mixed,mixed),"Translucent layer color");
                result.checks++;if(read.GetPixel(255*4,719-125*4).a<.999f)failures.Add("An overlay reduced opaque canvas alpha and would be blended again at presentation");
                check(242*4,142*4,new Color(.8f,0,0),"Native death tint preserves red and removes cyan");
                check(245*4,145*4,Color.white,"Normal blending is restored after death tint, including for the same texture");
                result.checks++;if(read.GetPixel(242*4,719-142*4).a<.999f)failures.Add("Death tint reduced opaque canvas alpha");
                var left=read.GetPixel(109*4,719-30*4);var right=read.GetPixel(109*4+3,719-30*4);
                result.checks++;if(Math.Abs(left.r-right.r)<.05)failures.Add("HD artwork lost within-grid-pixel detail");
                var low=read.GetPixel(14*4,719-12*4);
                for(int dy=0;dy<4;dy++)for(int dx=0;dx<4;dx++)
                {result.checks++;var pixel=read.GetPixel(14*4+dx,719-(12*4+dy));if(pixel!=low)failures.Add("Pixel layer block varies within its 4x4 grid");}
                result.status=failures.Count==0?"PASS":"FAIL";
            }
            catch(Exception error){result.status="ERROR";result.error=error.ToString();}
            finally
            {
                result.failures=failures.ToArray();RenderTexture.active=previous;
                if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
                if(pattern!=null)UnityEngine.Object.DestroyImmediate(pattern);if(read!=null)UnityEngine.Object.DestroyImmediate(read);
                File.WriteAllText(Path.Combine(Folder,revision+"-result.json"),JsonUtility.ToJson(result,true));
                Debug.Log("PIXEL_CANVAS_UNITY_REGRESSION "+revision+" "+result.status+" ("+result.checks+" checks)");
            }
        }
        static void StartSmoke()
        {
            SessionState.SetBool("VoidEternity.RenderSmokeBackground",Application.runInBackground);Application.runInBackground=true;
            bool wasPlaying=EditorApplication.isPlaying || SessionState.GetBool("VoidEternity.RenderRefreshWasPlaying",false);
            SessionState.SetBool("VoidEternity.RenderRefreshWasPlaying",false);
            SessionState.SetBool("VoidEternity.RenderSmokeStartedPlay",!wasPlaying);
            SessionState.SetFloat("VoidEternity.RenderSmokeDeadline",(float)EditorApplication.timeSinceStartup+90);
            SessionState.SetString("VoidEternity.RenderSmoke","restart");
            if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        }
        [Serializable] sealed class ViewState{public int screenWidth,screenHeight,canvasWidth,canvasHeight;public float pixelsPerPoint;public bool playing,contentReady;public string gameState,error;public View[] views;}
        [Serializable] sealed class View{public string title;public Rect window,drawRect,targetInView;public Vector2 target,scale;public float backingScale;}
        static void CaptureViewState()
        {
            var state=new ViewState{screenWidth=Screen.width,screenHeight=Screen.height,pixelsPerPoint=EditorGUIUtility.pixelsPerPoint,playing=EditorApplication.isPlaying};
            var game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();
            if(game!=null)
            {
                const BindingFlags gameFlags=BindingFlags.Instance|BindingFlags.NonPublic;
                state.contentReady=(bool)typeof(PhaseOneGame).GetField("contentReady",gameFlags).GetValue(game);
                state.gameState=typeof(PhaseOneGame).GetField("state",gameFlags).GetValue(game).ToString();
                state.error=(string)typeof(PhaseOneGame).GetField("error",gameFlags).GetValue(game);
            }
            if(PixelCanvas.Surface!=null){state.canvasWidth=PixelCanvas.Surface.width;state.canvasHeight=PixelCanvas.Surface.height;}
            var views=new List<View>();Type type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            foreach(EditorWindow window in Resources.FindObjectsOfTypeAll(type))
            {
                var view=new View{title=window.titleContent.text,window=window.position};
                try
                {
                    view.target=(Vector2)type.GetProperty("targetRenderSize",flags).GetValue(window);
                    view.targetInView=(Rect)type.GetProperty("targetInView",flags).GetValue(window);
                    view.backingScale=(float)type.GetProperty("backingScale",flags).GetValue(window);
                    var zoom=type.GetField("m_ZoomArea",flags).GetValue(window);
                    view.scale=(Vector2)zoom.GetType().GetProperty("scale",flags).GetValue(zoom);
                    view.drawRect=(Rect)zoom.GetType().GetProperty("drawRect",flags).GetValue(zoom);
                }
                catch(Exception error){view.title+=" / "+error.GetBaseException().Message;}
                views.Add(view);
            }
            state.views=views.ToArray();Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,"view-state.json"),JsonUtility.ToJson(state,true));
            if(PixelCanvas.Surface!=null)Save(PixelCanvas.Surface,Path.Combine(Folder,"current-game-canvas.png"));
            if(EditorApplication.isPlaying)SaveGameView(Path.Combine(Folder,"current-gameview.png"));
        }
        static void TickSmoke()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat("VoidEternity.RenderSmokeDeadline",0))throw new TimeoutException("Actual menu capture timed out");
                string stage=SessionState.GetString("VoidEternity.RenderSmoke","");
                if(stage=="restart")
                {
                    if(EditorApplication.isPlayingOrWillChangePlaymode)return;
                    SessionState.SetString("VoidEternity.RenderSmoke","title");EditorApplication.EnterPlaymode();return;
                }
                if(!EditorApplication.isPlaying)return;
                EditorApplication.QueuePlayerLoopUpdate();
                var viewType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                foreach(EditorWindow window in Resources.FindObjectsOfTypeAll(viewType))window.Repaint();
                const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();if(game==null)return;
                if(!(bool)typeof(PhaseOneGame).GetField("contentReady",flags).GetValue(game) || PixelCanvas.Surface==null)return;
                string expected=stage.StartsWith("exit")?typeof(PhaseOneGame).GetField("state",flags).GetValue(game).ToString():stage=="title" || stage=="title-captured"?"Title":stage=="menu"?"Songs":stage.StartsWith("results")?"Results":"Confirm";
                var stateType=typeof(PhaseOneGame).GetField("state",flags).FieldType;
                if(PixelCanvas.LastCompletedFrameTag!=Convert.ToInt32(Enum.Parse(stateType,expected)))return;
                if(stage=="title")
                {
                    SaveGameView(Path.Combine(Folder,"mesh-title-gameview.png"));
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-title-canvas.png"));
                    SessionState.SetString("VoidEternity.RenderSmoke","title-captured");return;
                }
                if(stage=="title-captured" && File.Exists(Path.Combine(Folder,"mesh-title-gameview.png")))
                {
                    var catalog=(Catalog)typeof(PhaseOneGame).GetField("catalog",flags).GetValue(game);
                    int song=Array.FindIndex(catalog.songs,s=>s.key=="plaudite");
                    var packs=(NativePack[])typeof(PhaseOneGame).GetField("nativePacks",flags).GetValue(game);
                    ((LocalProfile)typeof(PhaseOneGame).GetField("profile",flags).GetValue(game)).pack=Array.FindIndex(packs,p=>p.key=="all");
                    int chart=Array.FindIndex(catalog.songs[song].charts,c=>c.menuSlot==3);
                    typeof(PhaseOneGame).GetField("songIndex",flags).SetValue(game,song);typeof(PhaseOneGame).GetField("chartIndex",flags).SetValue(game,chart);
                    ((SongMenuSelection)typeof(PhaseOneGame).GetField("difficultySelection",flags).GetValue(game)).Select(3);
                    typeof(PhaseOneGame).GetMethod("RebuildMenuEntries",flags).Invoke(game,null);
                    var state=typeof(PhaseOneGame).GetField("state",flags);state.SetValue(game,Enum.Parse(state.FieldType,"Songs"));
                    SessionState.SetFloat("VoidEternity.RenderSmokeCaptureAt",(float)EditorApplication.timeSinceStartup+4);
                    SessionState.SetString("VoidEternity.RenderSmoke","menu");
                }
                else if(stage=="menu" && EditorApplication.timeSinceStartup>=SessionState.GetFloat("VoidEternity.RenderSmokeCaptureAt",0))
                {
                    CaptureViewState();CaptureCommands();
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-aefp-canvas.png"));
                    SaveGameView(Path.Combine(Folder,"mesh-aefp-gameview.png"));
                    typeof(PhaseOneGame).GetMethod("OpenSongConfirm",flags).Invoke(game,null);
                    SessionState.SetFloat("VoidEternity.RenderSmokeCaptureAt",(float)EditorApplication.timeSinceStartup+2);
                    SessionState.SetString("VoidEternity.RenderSmoke","confirm");
                }
                else if(stage=="confirm" && EditorApplication.timeSinceStartup>=SessionState.GetFloat("VoidEternity.RenderSmokeCaptureAt",0))
                {
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-confirm-top.png"));
                    typeof(PhaseOneGame).GetField("confirmRow",flags).SetValue(game,6);
                    SessionState.SetFloat("VoidEternity.RenderSmokeCaptureAt",(float)EditorApplication.timeSinceStartup+1);
                    SessionState.SetString("VoidEternity.RenderSmoke","confirm-bottom");
                }
                else if(stage=="confirm-bottom" && EditorApplication.timeSinceStartup>=SessionState.GetFloat("VoidEternity.RenderSmokeCaptureAt",0))
                {
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-confirm-bottom.png"));
                    var catalog=(Catalog)typeof(PhaseOneGame).GetField("catalog",flags).GetValue(game);
                    int song=(int)typeof(PhaseOneGame).GetField("songIndex",flags).GetValue(game),chart=(int)typeof(PhaseOneGame).GetField("chartIndex",flags).GetValue(game);
                    int fourth=Array.FindIndex(catalog.songs[song].charts,c=>c.menuSlot==3);
                    if(fourth>=0){chart=fourth;typeof(PhaseOneGame).GetField("chartIndex",flags).SetValue(game,chart);}
                    var info=catalog.songs[song].charts[chart];
                    var data=PlayCache.Read(Path.Combine(Application.streamingAssetsPath,"Vivid",info.playCacheFile));
                    var session=new RhythmSession(data.notes);double first=double.PositiveInfinity;foreach(var n in data.notes)first=Math.Min(first,n.time);session.Tick(first+1.5);
                    var field=typeof(PhaseOneGame).GetField("session",flags);sessionBeforeResultProbe=(RhythmSession)field.GetValue(game);field.SetValue(game,session);resultProbeActive=true;
                    typeof(PhaseOneGame).GetField("autoplay",flags).SetValue(game,false);
                    var resultGauge=new DecryptionGauge(1);for(int i=0;i<10;i++)resultGauge.Judge(Judgement.Failed);
                    typeof(PhaseOneGame).GetField("gauge",flags).SetValue(game,resultGauge);
                    ((LocalProfile)typeof(PhaseOneGame).GetField("profile",flags).GetValue(game)).boostMode=1;
                    typeof(PhaseOneGame).GetField("resultsReady",flags).SetValue(game,false);
                    var state=typeof(PhaseOneGame).GetField("state",flags);state.SetValue(game,Enum.Parse(state.FieldType,"Results"));
                    SessionState.SetFloat("VoidEternity.RenderSmokeCaptureAt",(float)EditorApplication.timeSinceStartup+4);
                    SessionState.SetString("VoidEternity.RenderSmoke","results-flash-start");
                }
                else if(stage=="results-flash-start")
                {
                    var commands=PixelCanvas.RecordedQuads;
                    if(commands.Count==0)return;var last=commands[commands.Count-1];
                    if(last.texture!=Texture2D.whiteTexture || last.color.a<.5f || last.a.sqrMagnitude>.0001f || (last.c-new Vector2(320,180)).sqrMagnitude>.0001f)return;
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-flash-start.png"));
                    SessionState.SetFloat("VoidEternity.ResultFlashObservedAt",(float)(double)typeof(PhaseOneGame).GetField("resultFlashAt",flags).GetValue(game));
                    SessionState.SetString("VoidEternity.RenderSmoke","results-flash-fade");
                }
                else if(stage=="results-flash-fade")
                {
                    double elapsed=Time.unscaledTimeAsDouble-(double)typeof(PhaseOneGame).GetField("resultFlashAt",flags).GetValue(game);
                    if(elapsed<.25)return;
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-flash-fade.png"));
                    SessionState.SetString("VoidEternity.RenderSmoke","results-flash-clear");
                }
                else if(stage=="results-flash-clear")
                {
                    double started=(double)typeof(PhaseOneGame).GetField("resultFlashAt",flags).GetValue(game);
                    if(Time.unscaledTimeAsDouble-started<1.5)return;
                    if(Math.Abs(started-SessionState.GetFloat("VoidEternity.ResultFlashObservedAt",0))>.001)throw new InvalidOperationException("Result flash retriggered during the music loop");
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-flash-clear.png"));
                    File.WriteAllText(Path.Combine(Folder,"results-flash-result.txt"),"PASS: actual result lead-in completed, production music-loop callback triggered a white flash, fade and clear were captured, and the looping music did not retrigger it. Source easing: EaseOutQuint, 80/60 seconds.\n");
                    SessionState.SetString("VoidEternity.RenderSmoke","results");
                }
                else if(stage=="results" && EditorApplication.timeSinceStartup>=SessionState.GetFloat("VoidEternity.RenderSmokeCaptureAt",0))
                {
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-canvas.png"));SaveGameView(Path.Combine(Folder,"mesh-results-gameview.png"));
                    foreach(string name in new[]{"resultBackdropTexture","resultScoreTexture"})
                    {
                        var texture=(Texture2D)typeof(PhaseOneGame).GetField(name,flags).GetValue(game);
                        File.WriteAllBytes(Path.Combine(Folder,"mesh-results-"+name+".png"),texture.EncodeToPNG());
                    }
                    ResultKey(game,UnityEngine.InputSystem.Key.LeftShift);
                    if((bool)typeof(PhaseOneGame).GetField("resultAdvanced",flags).GetValue(game))throw new InvalidOperationException("Shift changed the lower statistics page");
                    SessionState.SetFloat("VoidEternity.RenderSmokeCaptureAt",(float)EditorApplication.timeSinceStartup+.25f);
                    SessionState.SetString("VoidEternity.RenderSmoke","results-shift");
                }
                else if(stage=="results-shift" && EditorApplication.timeSinceStartup>=SessionState.GetFloat("VoidEternity.RenderSmokeCaptureAt",0))
                {
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-shift.png"));
                    ResultKey(game,UnityEngine.InputSystem.Key.Tab);
                    if(!(bool)typeof(PhaseOneGame).GetField("resultDetails",flags).GetValue(game))throw new InvalidOperationException("Tab changed the upper judgement details");
                    SessionState.SetFloat("VoidEternity.RenderSmokeCaptureAt",(float)EditorApplication.timeSinceStartup+.25f);
                    SessionState.SetString("VoidEternity.RenderSmoke","results-both");
                }
                else if(stage=="results-both" && EditorApplication.timeSinceStartup>=SessionState.GetFloat("VoidEternity.RenderSmokeCaptureAt",0))
                {
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-shift-tab.png"));
                    ResultKey(game,UnityEngine.InputSystem.Key.RightShift);
                    if(!(bool)typeof(PhaseOneGame).GetField("resultAdvanced",flags).GetValue(game))throw new InvalidOperationException("Shift reset the advanced statistics page");
                    SessionState.SetFloat("VoidEternity.RenderSmokeCaptureAt",(float)EditorApplication.timeSinceStartup+.25f);
                    SessionState.SetString("VoidEternity.RenderSmoke","results-tab");
                }
                else if(stage=="results-tab" && EditorApplication.timeSinceStartup>=SessionState.GetFloat("VoidEternity.RenderSmokeCaptureAt",0))
                {
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-tab.png"));
                    File.WriteAllText(Path.Combine(Folder,"smoke-result.txt"),"Captured actual Unity title, aefp selection, confirmation and four independent result detail/stat combinations through production IMGUI/mesh. Real chart is judged in memory; no score submission or save. Detail and advanced-page controls preserve each other's state. Inspect saved images; capture completion alone is not visual acceptance.\n");
                    File.WriteAllText(Path.Combine(Folder,"results-ui-result.txt"),"INPUT/CAPTURE PASS: actual Unity result captures for summary, Shift details, Shift+Tab, and Tab-only. Left Shift, Tab and Right Shift were injected through a temporary Input System keyboard into the production result input handler; controls preserve each other's state. ENCORE frame, zero-score E palette, original fonts/profile chrome, boost markers and depleted Charge gauge exercised. No profile save or score submission. Layout remains pending user review; input/capture success is not visual acceptance.\n");
                    ResultKey(game,UnityEngine.InputSystem.Key.Enter,"Update");
                    if(!(bool)typeof(PhaseOneGame).GetField("resultExitActive",flags).GetValue(game))throw new InvalidOperationException("Enter did not start the result exit");
                    double started=(double)typeof(PhaseOneGame).GetField("resultExitStarted",flags).GetValue(game);
                    ResultKey(game,UnityEngine.InputSystem.Key.R,"Update");ResultKey(game,UnityEngine.InputSystem.Key.Tab,"Update");ResultKey(game,UnityEngine.InputSystem.Key.Enter,"Update");
                    if(expected!="Results" || typeof(PhaseOneGame).GetField("state",flags).GetValue(game).ToString()!="Results" || started!=(double)typeof(PhaseOneGame).GetField("resultExitStarted",flags).GetValue(game) || !(bool)typeof(PhaseOneGame).GetField("resultAdvanced",flags).GetValue(game))throw new InvalidOperationException("Result exit allowed retry, retoggle or restart");
                    SessionState.SetString("VoidEternity.RenderSmoke","exit-grow");
                }
                else if(stage=="exit-grow")
                {
                    double age=Time.unscaledTimeAsDouble-(double)typeof(PhaseOneGame).GetField("resultExitStarted",flags).GetValue(game);
                    if(age<.08)return;
                    if(expected!="Results" || age>=1)throw new InvalidOperationException("Exit handoff occurred before one second");
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-exit-grow.png"));
                    SessionState.SetString("VoidEternity.RenderSmoke","exit-covered");
                }
                else if(stage=="exit-covered")
                {
                    double age=Time.unscaledTimeAsDouble-(double)typeof(PhaseOneGame).GetField("resultExitStarted",flags).GetValue(game);
                    if(age<.8)return;
                    if(expected!="Results" || age>=1)throw new InvalidOperationException("Exit room switched outside its native timing");
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-exit-covered.png"));
                    SessionState.SetString("VoidEternity.RenderSmoke","exit-reveal");
                }
                else if(stage=="exit-reveal")
                {
                    double age=Time.unscaledTimeAsDouble-(double)typeof(PhaseOneGame).GetField("resultExitStarted",flags).GetValue(game);
                    if(age<1.12)return;
                    if(expected!="Songs")throw new InvalidOperationException("Exit did not switch to song selection behind the white overlay");
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-exit-reveal.png"));
                    SessionState.SetString("VoidEternity.RenderSmoke","exit-clear");
                }
                else if(stage=="exit-clear")
                {
                    double age=Time.unscaledTimeAsDouble-(double)typeof(PhaseOneGame).GetField("resultExitStarted",flags).GetValue(game);
                    if(age<1.5)return;
                    if(expected!="Songs" || (bool)typeof(PhaseOneGame).GetField("resultExitActive",flags).GetValue(game))throw new InvalidOperationException("Exit overlay/input lock did not clear");
                    Save(PixelCanvas.Surface,Path.Combine(Folder,"mesh-results-exit-clear.png"));
                    File.WriteAllText(Path.Combine(Folder,"results-exit-result.txt"),"PASS: Enter through production Update started the fixed 45-degree white diamond; R/Tab/repeated Enter could neither retry, retoggle nor restart it. Real-clock captures cover growth, opaque Results at .8 seconds, song selection reveal after one second, and clear/input unlock after 20 more native frames. No profile save.\n");
                    EndSmoke();
                }
            }
            catch(Exception error){File.WriteAllText(Path.Combine(Folder,"smoke-error.txt"),error.ToString());EndSmoke();}
        }
        static void ResultKey(PhaseOneGame game,UnityEngine.InputSystem.Key key,string handler="UpdateNativeResults")
        {
            var previous=UnityEngine.InputSystem.Keyboard.current;
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            try
            {
                UnityEngine.InputSystem.InputSystem.EnableDevice(keyboard);
                ResultInputUpdate();
                UnityEngine.InputSystem.LowLevel.InputState.Change(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(key),UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic);
                keyboard.MakeCurrent();
                if(!keyboard[key].wasPressedThisFrame)throw new InvalidOperationException("Synthetic keyboard edge was not processed: "+key+" enabled="+keyboard.enabled+" pressed="+keyboard[key].isPressed);
                typeof(PhaseOneGame).GetMethod(handler,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(game,null);
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                ResultInputUpdate();
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);if(previous!=null)previous.MakeCurrent();
            }
        }
        static void ResultInputUpdate()
        {
            // Editor update callbacks default to an Editor input update; the
            // game reads Dynamic button edges. This overload is internal in 1.x.
            typeof(UnityEngine.InputSystem.InputSystem).GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic,null,
                new[]{typeof(UnityEngine.InputSystem.LowLevel.InputUpdateType)},null).Invoke(null,new object[]{UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic});
        }
        [Serializable] sealed class Recorded{public Command[] commands;}
        [Serializable] sealed class Command{public int width,height;public Vector2 a,b,c,d;public Rect uv,clip;public bool highResolution;}
        static void CaptureCommands()
        {
            var commands=new List<Command>();
            foreach(var q in PixelCanvas.RecordedQuads)
            {
                commands.Add(new Command{width=q.texture.width,height=q.texture.height,a=q.a,b=q.b,c=q.c,d=q.d,uv=q.uv,clip=q.clip,highResolution=q.highResolution});
                if(commands.Count>=160)break;
            }
            File.WriteAllText(Path.Combine(Folder,"menu-commands.json"),JsonUtility.ToJson(new Recorded{commands=commands.ToArray()},true));
            int fullCards=0;
            foreach(var c in commands)
                if(c.width==199 && c.height==23 && Math.Abs(c.clip.height-23)<.01)
                {
                    if(Math.Abs(c.a.x-c.clip.x)>.01 || Math.Abs(c.a.y-c.clip.y)>.01)throw new InvalidOperationException("Actual card geometry and GUI group clipping do not share an origin");
                    fullCards++;
                }
            if(fullCards<3)throw new InvalidOperationException("Not enough visible cards for the actual GUI group regression");
            File.WriteAllText(Path.Combine(Folder,"menu-group-result.txt"),"PASS: "+fullCards+" actual full card backgrounds align with their nested GUI clipping rectangles.\n");
        }
        static void EndSmoke()
        {
            if(resultProbeActive)
            {
                var game=UnityEngine.Object.FindAnyObjectByType<PhaseOneGame>();
                if(game!=null)
                {
                    typeof(PhaseOneGame).GetMethod("BackToSongs",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(game,null);
                    typeof(PhaseOneGame).GetField("session",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(game,sessionBeforeResultProbe);
                }
                resultProbeActive=false;sessionBeforeResultProbe=null;
            }
            SessionState.EraseString("VoidEternity.RenderSmoke");
            Application.runInBackground=SessionState.GetBool("VoidEternity.RenderSmokeBackground",false);
            if(SessionState.GetBool("VoidEternity.RenderSmokeStartedPlay",false))EditorApplication.ExitPlaymode();
        }
        static void BuildLinux()
        {
            string output=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Builds","Phase02J-Linux");
            string result=Path.Combine(Folder,"linux-build-result.txt");
            try
            {
                Run("mesh");
                if(!File.ReadAllText(Path.Combine(Folder,"mesh-result.json")).Contains("\"status\": \"PASS\""))throw new InvalidOperationException("Actual Unity GPU checks did not pass");
                if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneLinux64))throw new InvalidOperationException("Linux Build Support is unavailable");
                ReviewBuild.BuildLinux();
                foreach(string path in new[]{"void-eternity.x86_64","UnityPlayer.so","void-eternity_Data/globalgamemanagers"})
                    if(!File.Exists(Path.Combine(output,path)))throw new FileNotFoundException("Linux build is incomplete",path);
                File.WriteAllText(result,"PASS: Unity Linux x86_64 build succeeded. "+output+"\n");
            }
            catch(Exception error){File.WriteAllText(result,"FAILED: "+error);Debug.LogException(error);}
        }
        static void SaveGameView(string path)
        {
            var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            var field=type.GetField("m_RenderTexture",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(EditorWindow view in Resources.FindObjectsOfTypeAll(type))
                if(field.GetValue(view) is RenderTexture target && target.IsCreated()){Save(target,path,SystemInfo.graphicsUVStartsAtTop);return;}
            throw new InvalidOperationException("Game view render target is unavailable");
        }
        static void Save(RenderTexture source,string path,bool flipY=false)
        {
            var previous=RenderTexture.active;var image=new Texture2D(source.width,source.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=source;image.ReadPixels(new Rect(0,0,source.width,source.height),0,0);image.Apply();
                if(flipY)
                {
                    var pixels=image.GetPixels32();var oriented=new Color32[pixels.Length];
                    for(int row=0;row<source.height;row++)Array.Copy(pixels,row*source.width,oriented,(source.height-1-row)*source.width,source.width);
                    image.SetPixels32(oriented);image.Apply();
                }
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
    }
}

