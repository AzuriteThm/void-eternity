using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace VisionStarchasers
{
    [Serializable] sealed class StartupTips {public string[] tips=Array.Empty<string>();}
    public sealed partial class PhaseOneGame
    {
        int startupCompleted,startupTotal;
        double startupWarningEpoch;
        string startupHint="";
        bool startupSkipRequested;
        static readonly string[] PhotoWarningLines={"A small percentage of players may experience",
            "photosensitive epilepsy when exposed to","quick flashing lights or colors.","",
            "If you experience this condition, it is heavily","advised to take caution before playing","vivid/stasis."};

        IEnumerator LoadStartupContent()
        {
            string[] paths=Array.FindAll(Directory.GetFiles(Path.Combine(Root,"Art"),"*.png"),path=>
                !Path.GetFileName(path).StartsWith("song_",StringComparison.Ordinal) &&
                (!Path.GetFileName(path).StartsWith("sp_cs_",StringComparison.Ordinal) || Path.GetFileName(path)=="sp_cs_storytellerport_0.png") &&
                Path.GetFileName(path)!="sp_tori_0.png");
            startupTotal=1+paths.Length+8+9;startupCompleted=0;
            var tips=JsonUtility.FromJson<StartupTips>(File.ReadAllText(Path.Combine(Root,"startup.json")));
            if(tips.tips.Length>0)startupHint=tips.tips[new System.Random().Next(tips.tips.Length)];
            yield return null;
            catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Root,"catalog.json")));
            if(catalog?.songs==null || catalog.songs.Length==0)throw new InvalidDataException("Empty catalog");
            profile=ProfileStore.Load(profileSavePathOverride);music.volume=profile.volume;mirror=profile.mirrorMode;
            var used=new System.Collections.Generic.HashSet<UnityEngine.InputSystem.Key>();
            for(int i=0;i<4;i++)
            {
                var key=laneKeys[i];
                if(!Enum.TryParse(profile.keys[i],out key) || !Enum.IsDefined(typeof(UnityEngine.InputSystem.Key),key) ||
                    key==UnityEngine.InputSystem.Key.None || key==UnityEngine.InputSystem.Key.Escape || key==UnityEngine.InputSystem.Key.Enter || key==UnityEngine.InputSystem.Key.F11 || used.Contains(key))
                    foreach(var fallback in new[]{UnityEngine.InputSystem.Key.E,UnityEngine.InputSystem.Key.F,UnityEngine.InputSystem.Key.J,UnityEngine.InputSystem.Key.I})
                        if(!used.Contains(fallback)){key=fallback;break;}
                laneKeys[i]=key;used.Add(key);profile.keys[i]=key.ToString();
            }
            startupCompleted++;
            var budget=Stopwatch.StartNew();
            foreach(string path in paths)
            {
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!texture.LoadImage(File.ReadAllBytes(path))){Destroy(texture);throw new InvalidDataException(path);}
                texture.filterMode=FilterMode.Point;texture.wrapMode=TextureWrapMode.Clamp;
                art[Path.GetFileNameWithoutExtension(path)]=texture;startupCompleted++;
                if(budget.Elapsed.TotalMilliseconds>=6){yield return null;budget.Restart();}
            }
            for(int i=0;i<squareParticleArt.Length;i++)squareParticleArt[i]=art["sp_noteparticle_"+i];
            for(int i=0;i<diamondParticleArt.Length;i++)diamondParticleArt[i]=art["pt_diamonddust_"+i];
            LoadGameplayArt();startupCompleted++;yield return null;
            LoadShop();startupCompleted++;yield return null;
            LoadSoundscan();startupCompleted++;yield return null;
            LoadSongMenu();startupCompleted++;yield return null;
            LoadResultsFonts();startupCompleted++;yield return null;
            nativeBackground=new NativeBackgroundRenderer(diamondParticleArt);startupCompleted++;yield return null;
            LoadBootMenu();startupCompleted++;
            LoadNativeOptions();startupCompleted++;contentReady=true;
            StartCoroutine(new GuardedEnumerator(LoadHitSound(),()=>true,e=>UnityEngine.Debug.LogWarning("Hit sound unavailable: "+e.Message)));
            StartCoroutine(new GuardedEnumerator(LoadTransitionSounds(),()=>true,e=>UnityEngine.Debug.LogWarning("Transition sound unavailable: "+e.Message)));
            while(!bootAudioReady)yield return null;
            yield return null; // Present completed real work before changing pages.
            if(state==ScreenState.Preload)
            {if(startupSkipRequested)SkipStartupToTitle();else{state=ScreenState.PhotoWarning;startupWarningEpoch=Now;}}
        }
        void BeginNativeBoot()
        {state=ScreenState.Boot;bootPhase=1;bootEpoch=Now;PlayBootMusic("_2024intro_intro",false);}
        void SkipStartupToTitle(){PlayBootMusic("_2024intro_loop",true,9.749f);OpenNativeTitle();titleEpoch=Now-.75;}
        bool StartupSkipPressed()=>RawDown(UnityEngine.InputSystem.Key.Enter) || RawDown(UnityEngine.InputSystem.Key.NumpadEnter) ||
            UnityEngine.InputSystem.Mouse.current!=null && (UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame || UnityEngine.InputSystem.Mouse.current.rightButton.wasPressedThisFrame);
        bool UpdateStartup()
        {
            if(state!=ScreenState.Preload && state!=ScreenState.PhotoWarning)return false;
            if(Down(UnityEngine.InputSystem.Key.F11))UnityEngine.Screen.fullScreen=!UnityEngine.Screen.fullScreen;
            if(StartupSkipPressed())
            {startupSkipRequested=true;if(state==ScreenState.PhotoWarning)SkipStartupToTitle();return true;}
            if(state==ScreenState.PhotoWarning && (Now-startupWarningEpoch>=6 || AnyBootKey()))BeginNativeBoot();
            return true;
        }
        void DrawStartupLoader()=>NativeBootDraw(()=>
        {
            Rect(0,0,320,180,Color.black);
            float progress=startupTotal<=0?0:Mathf.Clamp01((float)startupCompleted/startupTotal);
            DrawResultOutlined(MenuFont,"Loading TVO Client...",2,10,Color.white,Color.black,1);
            ShopWrap(startupHint,2,16,280,Color.white,3);
            MenuFont.Draw(Mathf.FloorToInt(progress*100+.5f)+"%",319,16,Color.white,2);
            // Original native line primitive includes its integer endpoints.
            Rect(0,1,Mathf.Floor(progress*320)+2,4,Color.HSVToRGB(progress,1,1));
        });
        void DrawPhotoWarning()=>NativeBootDraw(()=>
        {
            Rect(0,0,320,180,Color.black);
            double age=Now-startupWarningEpoch;float alpha=Mathf.Clamp01((float)(age<5?age:6-age));
            // This screen fades over black. Gamma-space grey matches the source
            // surface without a Linear alpha blend brightening the warning.
            var ink=new Color(alpha,alpha,alpha,1);
            for(int i=0;i<PhotoWarningLines.Length;i++)DrawMenuCentered(PhotoWarningLines[i],160,70+10*i,ink);
        });
    }
}
