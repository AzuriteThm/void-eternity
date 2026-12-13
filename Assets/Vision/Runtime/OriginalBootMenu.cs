using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.Video;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        // Original 60-Hz o_2024intro / o_newmenu / o_newmainbutton presentation.
        // Append states so saved renderer probe tags retain their old values.
        static readonly string[] MainLabels={"Rhythm Play","Worldcross Play","Course Mode","Song Shop","Node Flowchart",
            "Soundscan","Profile","Rating List","Character Change","Credits","System Options"};
        static readonly string[] MainIcons={"rhythm_play","multiplayer","course_mode","song_shop","ch0story",
            "soundscan","profile","rating_list","character","credits","system_options"};
        readonly Dictionary<string,AudioClip> bootSounds=new Dictionary<string,AudioClip>();
        AudioSource bootAudio;
        VideoPlayer titleVideo;
        bool bootAudioReady,titleVideoFailed,mainTransition,mainTransitionSwitched;
        int bootPhase,mainSelection,mainHovered,mainInfo;
        double bootEpoch,bootCreditsEpoch,titleEpoch,mainEpoch,mainMotionEpoch,mainTransitionEpoch,mainNoticeUntil;
        string mainNotice="";
        ScreenState mainTransitionTarget;
        int mainTransitionGraphic=-1;
        readonly float[] mainFromX=new float[11],mainFromY=new float[11];
        Vector2 mainMouse;
        SongMenuBackdrop mainBackdrop;
        Texture2D mainBackdropTexture;
        readonly Texture2D[] mainRatingBackdrops=new Texture2D[12];
        readonly byte[] mainBackdropPixels=new byte[320*180*4];
        readonly Color32[] mainBackdropUpload=new Color32[320*180];
        long mainBackdropFrame=-1;
        readonly List<MainSquare> mainSquares=new List<MainSquare>();
        readonly System.Random mainRandom=new System.Random();
        double mainSquareDue;
        struct MainSquare {public float x,y,size;public double born;}
        double Now=>Time.unscaledTimeAsDouble;
        static float EaseOutExpo(double t)=>t>=1?1:1-Mathf.Pow(2,-10*Mathf.Clamp01((float)t));
        static float EaseOutQuint(double t)=>1-Mathf.Pow(1-Mathf.Clamp01((float)t),5);

        void LoadBootMenu()
        {
            bootAudio=gameObject.AddComponent<AudioSource>();bootAudio.playOnAwake=false;bootAudio.spatialBlend=0;
            titleVideo=gameObject.AddComponent<VideoPlayer>();titleVideo.playOnAwake=false;
            bool linux=Application.platform==RuntimePlatform.LinuxPlayer || Application.platform==RuntimePlatform.LinuxEditor;
            titleVideo.source=VideoSource.Url;titleVideo.url=Path.Combine(Root,"Video",linux?"200_TITLEBGLOOP.webm":"200_TITLEBGLOOP.mp4");
            titleVideo.renderMode=VideoRenderMode.APIOnly;titleVideo.audioOutputMode=VideoAudioOutputMode.None;
            titleVideo.isLooping=true;titleVideo.waitForFirstFrame=true;
            titleVideo.errorReceived+=TitleVideoError;titleVideo.Prepare();
            var gradient=art["sp_v3bg_mainmenu_0"];var noise=art["_filter_heathaze_noise_sprite_0"];var pattern=art["sp_v4bg_pattern_0"];
            mainBackdrop=new SongMenuBackdrop(MenuPixels(gradient),gradient.width,gradient.height,MenuPixels(noise),noise.width,noise.height,
                MenuPixels(pattern),pattern.width,pattern.height,.026,.024,53,51);
            mainBackdropTexture=new Texture2D(320,180,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            art["sp_cs_storytellerport_0"].filterMode=FilterMode.Bilinear;
            // The source enables texture filtering only for this stretched tint.
            // Separate copies keep unrelated pixel-art commands point-sampled.
            for(int i=0;i<mainRatingBackdrops.Length;i++)
            {
                var source=gameplayFrames["sp_rate1225_star"][i*6+5];
                var image=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                image.SetPixels32(source.GetPixels32());image.Apply();mainRatingBackdrops[i]=image;
            }
            bootEpoch=Now;
            StartCoroutine(new GuardedEnumerator(LoadBootSounds(),()=>true,e=>Fail(e)));
        }
        void TitleVideoError(VideoPlayer player,string message)
        {titleVideoFailed=true;Debug.LogWarning("Title video unavailable: "+message);}
        IEnumerator LoadBootSounds()
        {
            foreach(string name in new[]{"_2024intro_intro","_2024intro_loop","_2024mainmenu","cursor","select","buzzer","sfx_songsel_keys","sfx_songsel_beginsong","sysmusic_green_menu"})
            {
                using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.Combine(Root,"Audio",name+".ogg")).AbsoluteUri,AudioType.OGGVORBIS))
                {
                    request.timeout=30;yield return request.SendWebRequest();
                    if(request.result!=UnityWebRequest.Result.Success)throw new IOException("Startup audio "+name+": "+request.error);
                    bootSounds[name]=DownloadHandlerAudioClip.GetContent(request);startupCompleted++;
                }
            }
            bootAudioReady=true;
            // A renderer audit may have already navigated elsewhere during loading.
            if(state==ScreenState.Boot)BeginNativeBoot();
        }
        void PlayBootMusic(string name,bool loop=true,float seek=0)
        {
            bootAudio.Stop();
            if(!bootSounds.TryGetValue(name,out var clip))return;
            bootAudio.clip=clip;bootAudio.loop=loop;bootAudio.volume=profile.BgmVolume;bootAudio.time=seek;bootAudio.Play();
        }
        void BootSound(string name)
        {if(bootSounds.TryGetValue(name,out var clip))hitSound.PlayOneShot(clip,profile.SoundEffectVolume);}
        bool AnyBootKey()=>Keyboard.current!=null && Keyboard.current.anyKey.wasPressedThisFrame || Mouse.current!=null &&
            (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame);
        void BeginBootCredits()
        {bootPhase=2;bootCreditsEpoch=Now;PlayBootMusic("_2024intro_loop");}
        void OpenNativeTitle(bool resume=false)
        {
            state=ScreenState.Title;titleEpoch=Now;
            if(resume)PlayBootMusic("_2024intro_loop",true,9.749f);
            if(titleVideo!=null && !titleVideoFailed){if(titleVideo.isPrepared)titleVideo.Play();else titleVideo.prepareCompleted+=PlayPreparedTitle;}
        }
        void PlayPreparedTitle(VideoPlayer player)
        {player.prepareCompleted-=PlayPreparedTitle;if(state==ScreenState.Title)player.Play();}
        bool UpdateBootMenu()
        {
            if(bootAudio!=null)
            {
                bootAudio.volume=profile.BgmVolume;
                // Test probes and direct error recovery can navigate without a transition.
                bool ownsAudio=state==ScreenState.Boot || state==ScreenState.Title || state==ScreenState.MainMenu || state==ScreenState.MainInfo ||
                    state==ScreenState.Options && optionsReturn==ScreenState.MainMenu;
                if(!ownsAudio && bootAudio.isPlaying)bootAudio.Stop();
                if(state!=ScreenState.Title && titleVideo!=null && titleVideo.isPlaying)titleVideo.Pause();
            }
            if(mainTransition){UpdateMainTransition();return true;}
            if(state==ScreenState.Boot)
            {
                if(!bootAudioReady)return true;
                if(StartupSkipPressed()){SkipStartupToTitle();return true;}
                if(bootPhase==1)
                {if(AnyBootKey() || Now-bootEpoch>=bootSounds["_2024intro_intro"].length)BeginBootCredits();}
                else if(AnyBootKey())
                {PlayBootMusic("_2024intro_loop",true,9.749f);OpenNativeTitle();}
                else if(Now-bootCreditsEpoch>=9.75)OpenNativeTitle();
                else bootPhase=Now-bootCreditsEpoch>5.041?3:2;
                return true;
            }
            if(state==ScreenState.Title)
            {
                if(Now-titleEpoch<.3)return true;
                if(Down(Key.Escape))Application.Quit();
                else if(AnyBootKey()){BootSound("sfx_songsel_beginsong");StartMainTransition(ScreenState.MainMenu,-1);}
                return true;
            }
            if(state==ScreenState.MainInfo)
            {UpdateMainSquares();if(Down(Key.Escape) || Down(Key.Enter)){state=ScreenState.MainMenu;mainNotice="";}return true;}
            if(state!=ScreenState.MainMenu)return false;
            UpdateMainSquares();
            if(Now-mainEpoch<55.0/60)return true;
            if(Down(Key.Escape)){StartMainTransition(ScreenState.Title,-1);return true;}
            if(Down(Key.UpArrow))ChangeMainSelection(-1,true);
            if(Down(Key.DownArrow))ChangeMainSelection(1,true);
            if(Mouse.current!=null)
            {
                float wheel=Mouse.current.scroll.ReadValue().y;
                if(Math.Abs(wheel)>.01)ChangeMainSelection(wheel<0?1:-1,false);
                var pointer=MainMousePosition();
                if((pointer-mainMouse).sqrMagnitude>.001f)
                {
                    int hover=MainButtonAt(pointer);
                    if(hover>=0 && hover!=mainHovered){mainHovered=hover;BootSound("cursor");}
                    mainMouse=pointer;
                }
                if(Mouse.current.leftButton.wasPressedThisFrame)
                {int hover=MainButtonAt(pointer);if(hover>=0){mainHovered=hover;ActivateMainItem(hover);return true;}}
            }
            if(Down(Key.Enter) || Down(Key.Space))ActivateMainItem(mainSelection);
            return true;
        }
        Vector2 MainMousePosition()
        {
            Vector2 p=Mouse.current.position.ReadValue();p.y=UnityEngine.Screen.height-p.y;
            return GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height).inverse.MultiplyPoint3x4(p);
        }
        int MainButtonAt(Vector2 p)
        {
            if(p.y<35)return -1;
            for(int i=0;i<MainLabels.Length;i++){MainButtonPosition(i,out float x,out float y);if(new Rect(x,y,150,25).Contains(p))return i;}
            return -1;
        }
        void MainButtonPosition(int i,out float x,out float y)
        {
            float t=EaseOutExpo((Now-mainMotionEpoch)/.5);
            x=Mathf.Round(Mathf.Lerp(mainFromX[i],i==mainSelection?24:18,t));
            y=Mathf.Round(Mathf.Lerp(mainFromY[i],90+(i-mainSelection)*29,t));
        }
        void ChangeMainSelection(int delta,bool wrap)
        {
            int next=wrap?SongMenuLogic.Wrap(mainSelection+delta,MainLabels.Length):Mathf.Clamp(mainSelection+delta,0,MainLabels.Length-1);
            if(next==mainSelection)return;
            for(int i=0;i<MainLabels.Length;i++)MainButtonPosition(i,out mainFromX[i],out mainFromY[i]);
            mainSelection=mainHovered=next;mainMotionEpoch=Now;mainNotice="";BootSound("cursor");
        }
        void OpenMainMenu()
        {
            state=ScreenState.MainMenu;mainEpoch=mainMotionEpoch=Now;mainHovered=mainSelection;mainNotice="";
            mainBackdropFrame=-1;mainSquares.Clear();mainSquareDue=0;
            for(int i=0;i<MainLabels.Length;i++){mainFromX[i]=-150;mainFromY[i]=90+(i-mainSelection)*29;}
            mainMouse=Mouse.current==null?Vector2.zero:MainMousePosition();
            PlayBootMusic("_2024mainmenu");
        }
        void ActivateMainItem(int item)
        {
            if((item==0 || item==3 || item==5 || item==10) && item!=mainSelection)ChangeMainSelection(item-mainSelection,false);
            if(item==0){shopSongFlow=false;BootSound("select");StartMainTransition(ScreenState.Songs,0);return;}
            if(item==3){shopSongFlow=false;BootSound("select");StartMainTransition(ScreenState.Shop,3);return;}
            if(item==5){BootSound("select");StartMainTransition(ScreenState.Soundscan,5);return;}
            if(item==10){BootSound("select");optionsReturn=ScreenState.MainMenu;StartMainTransition(ScreenState.Options,8);return;}
            if(item==6 || item==7 || item==9){mainInfo=item;state=ScreenState.MainInfo;BootSound("select");return;}
            mainNotice="Coming soon";mainNoticeUntil=Now+2;BootSound("buzzer");
        }
        void StartMainTransition(ScreenState target,int graphic)
        {
            if(mainTransition)return;
            mainTransition=true;mainTransitionSwitched=false;mainTransitionTarget=target;mainTransitionGraphic=graphic;mainTransitionEpoch=Now;
            StopPreview();bootAudio?.Stop();menuAudio?.Stop();shopMusic?.Stop();scanAudio?.Stop();
        }
        void UpdateMainTransition()
        {
            double elapsed=Now-mainTransitionEpoch;
            if(!mainTransitionSwitched && elapsed>=1)
            {
                mainTransitionSwitched=true;
                if(mainTransitionTarget==ScreenState.MainMenu)OpenMainMenu();
                else if(mainTransitionTarget==ScreenState.Title)OpenNativeTitle(true);
                else if(mainTransitionTarget==ScreenState.Songs)BackToSongs();
                else if(mainTransitionTarget==ScreenState.Shop)OpenShop(false);
                else if(mainTransitionTarget==ScreenState.Soundscan)OpenSoundscan();
                else {state=mainTransitionTarget;if(state==ScreenState.Options)PlayBootMusic("sysmusic_green_menu");}
                BootSound("sfx_songsel_keys");
            }
            if(elapsed>=2)mainTransition=false;
        }
        void UpdateMainSquares()
        {
            // obj_songselectbgeffect emits once per native step. GUI squares grow
            // for 60 steps then shrink for 60; positions stay fixed throughout.
            double time=Now-mainEpoch;
            while(mainSquareDue<=time)
            {
                if(mainSquareDue>=time-2)mainSquares.Add(new MainSquare{x=mainRandom.Next(321),y=mainRandom.Next(181),size=mainRandom.Next(51),born=mainSquareDue});
                mainSquareDue+=1.0/60;
            }
            for(int i=mainSquares.Count-1;i>=0;i--)
            {if(time-mainSquares[i].born>=2)mainSquares.RemoveAt(i);}
        }
        void NativeBootDraw(Action draw)
        {
            var before=GUI.matrix;GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            PixelCanvas.BeginGroup(new Rect(0,0,320,180));
            try{draw();}finally{PixelCanvas.EndGroup();GUI.matrix=before;GUI.color=Color.white;}
        }
        void DrawBootMenu()=>NativeBootDraw(()=>
        {
            Rect(0,0,320,180,Color.black);
            if(bootPhase==1)
            {double t=Now-bootEpoch;NativeSprite("sp_2024intro_logos",t<.314?0:t<.628?1:2,0,0);}
            else if(bootPhase>=2)
            {
                string line=bootPhase==2?"HAJIMELI AND SKY HOUR WORKS PRESENTS":"A GAME BY TEAM VIVIDSTASIS";
                DrawBootCredit(line,bootPhase==2?73:99);
            }
        });
        void DrawBootCredit(string value,float y)
        {
            // TextDrawer's native one-pixel jitter changes at 60 Hz, not per Repaint.
            int frame=(int)((Now-bootCreditsEpoch)*60);float x=(320-MenuFont.Metrics.Measure(value))/2;
            for(int i=0;i<value.Length;i++)
            {
                int jitter=((frame*31+i*17)%13==0)?1:0;
                string glyph=value.Substring(i,1);MenuFont.Draw(glyph,Mathf.Floor(x),y+jitter,Color.white);
                x+=MenuFont.Metrics.Measure(glyph);
            }
        }
        void DrawNativeTitle()=>NativeBootDraw(()=>
        {
            Rect(0,0,320,180,Color.black);
            if(titleVideo!=null && titleVideo.texture!=null)PixelCanvas.DrawHighResolutionTexture(new Rect(0,0,320,180),titleVideo.texture);
            NativeSprite("sp_bootnew_logo",0,160,50);
            DrawResultOutlined(MenuFont,"Press any key to begin",160,114,Color.white,Color.black,1,1);
            DrawResultOutlined(MenuFont,"void/eternity  "+Application.version,4,172,Color.white,Color.black,1,0);
            if(titleVideoFailed)DrawResultOutlined(MenuFont,"Title video unavailable",160,151,Color.white,Color.black,1,1);
            float fade=1-EaseOutQuint((Now-titleEpoch-.25)/.5);if(fade>0)Rect(0,0,320,180,new Color(0,0,0,fade));
        });
        void DrawMainMenu()=>NativeBootDraw(DrawMainMenuNative);
        void DrawMainMenuNative()
        {
            double elapsed=Now-mainEpoch;long frame=(long)(elapsed*60);
            if(Event.current.type==EventType.Repaint && frame!=mainBackdropFrame)
            {
                mainBackdrop.Render(elapsed,mainBackdropPixels);
                for(int y=0;y<180;y++)for(int x=0;x<320;x++)
                {int s=(y*320+x)*4;mainBackdropUpload[(179-y)*320+x]=new Color32(mainBackdropPixels[s],mainBackdropPixels[s+1],mainBackdropPixels[s+2],255);}
                mainBackdropTexture.SetPixels32(mainBackdropUpload);mainBackdropTexture.Apply(false);mainBackdropFrame=frame;
            }
            PixelCanvas.DrawTexture(new Rect(0,0,320,180),mainBackdropTexture);
            foreach(var square in mainSquares)
            {
                float age=(float)(elapsed-square.born),t=age<1?age:2-age;
                float size=square.size*(t<.5f?2*t*t:1-Mathf.Pow(-2*t+2,2)/2);
                var info=gameplaySprites["sp_v4bg_rect"];
                NativeSprite("sp_v4bg_rect",0,square.x-size/2,square.y-size/2,size/info.width,size/info.height);
            }
            DrawMainDiamond(elapsed);
            PixelCanvas.BeginGroup(new Rect(0,35,320,145));
            try
            {
                for(int i=MainLabels.Length-1;i>=0;i--)
                {
                    MainButtonPosition(i,out float x,out float y);y-=35;
                    if(y+25<0 || y>145)continue;
                    float alpha=EaseOutQuint((elapsed-i*.05)/(.6666667));
                    NativeSprite(i==mainHovered?"sp_43button_sel":"sp_43button_unsel",0,x,y,1,1,alpha);
                    // draw_text_o applies its own -1 native-pixel Y offset.
                    MenuFont.Draw(MainLabels[i],x+75-Mathf.Floor(MenuFont.Metrics.Measure(MainLabels[i])/2),y+8,new Color(i==mainHovered?0:1,i==mainHovered?0:1,i==mainHovered?0:1,alpha));
                    NativeSprite("sp_icon_"+MainIcons[i],0,x+4,y+3,1,1,alpha);
                    NativeSprite("sp_icon_"+MainIcons[i],1,x+128,y+3,1,1,alpha);
                }
            }
            finally{PixelCanvas.EndGroup();}
            NativeSprite("sp_newmainBanner",0,0,0);
            var portrait=art["sp_cs_storytellerport_0"];
            GUI.color=new Color(1,1,1,EaseOutQuint((elapsed-40.0/60)/(25.0/60)));
            PixelCanvas.DrawHighResolutionTexture(new Rect(0,0,portrait.width*.166f,portrait.height*.166f),portrait);GUI.color=Color.white;
            float boxY=Mathf.Round(Mathf.Lerp(-26,7,EaseOutExpo(elapsed/(40.0/60))));
            DrawMainRating(7,boxY);
            if(mainNotice!="" && Now<mainNoticeUntil)
            {Rect(20,158,150,17,new Color(0,0,0,.88f));DrawMenuCentered(mainNotice,95,162,Color.white);}
        }
        void DrawMainRating(float x,float y)
        {
            NativeSprite("sp_ratingBoxClasses",0,x,y);
            NativeSprite("sp_classes",Mathf.Clamp(profile.highestClass,0,13),x+1,y+1);
            RatingStyle(profile.rating,out int font,out int stars);
            PixelCanvas.DrawTexture(new Rect(x+48,y+2,45,15),mainRatingBackdrops[font]);
            resultRatingFonts[font].Draw(profile.rating.ToString("F3",CultureInfo.InvariantCulture),x+93,y+6,Color.white,2);
            NativeSprite("sp_rate1225_star",font*6+stars,x+50,y+6);
        }
        void DrawMainDiamond(double elapsed)
        {
            var before=GUI.matrix;
            try
            {
                float size=60*EaseOutExpo(elapsed/(40.0/60));float angle=Mathf.Lerp(-45,45,EaseOutExpo(elapsed/(25.0/60)));
                GUI.matrix=before*Matrix4x4.TRS(new Vector3(290,150),Quaternion.Euler(0,0,-angle),Vector3.one);
                Rect(-size,-size,size*2,size*2,Color.black);
            }
            finally{GUI.matrix=before;}
        }
        void DrawMainInfo()=>NativeBootDraw(()=>
        {
            DrawMainMenuNative();Rect(8,36,304,136,new Color(0,0,0,.96f));BootOutline(8,36,304,136,Color.white);
            DrawMenuCentered(MainLabels[mainInfo],160,42,Color.white);
            if(mainInfo==9)
            {
                string[] lines={"void/eternity","Original game: Team Vividstasis","HAJIMELI / Sky Hour Works","Gameplay reference: Infinity Creating","Bingshuang412 (MIT)","Reconstruction code: MIT"};
                for(int i=0;i<lines.Length;i++)DrawMenuCentered(lines[i],160,61+i*13,Color.white);
            }
            else if(mainInfo==6)
            {
                DrawMenuCentered(profile.playerName,160,64,Color.white);
                DrawMenuCentered(profile.profileTitle,160,82,Color.white);
                DrawMenuCentered("Rating  "+profile.rating.ToString("F3",CultureInfo.InvariantCulture),160,100,Color.white);
                DrawMenuCentered("Points  "+profile.points+"    Battery  "+profile.battery,160,118,Color.white);
            }
            else
            {DrawMenuCentered("Rating  "+profile.rating.ToString("F3",CultureInfo.InvariantCulture),160,80,Color.white);DrawMenuCentered("Rating breakdown: coming soon",160,105,Color.white);}
            DrawMenuCentered("Enter / Esc: Return",160,157,Color.white);
        });
        void DrawMainTransition()
        {
            if(!mainTransition)return;
            NativeBootDraw(()=>
            {
                double time=Now-mainTransitionEpoch;
                if(mainTransitionGraphic<0)
                {
                    if(time<1)
                    {
                        float t=Mathf.Clamp01((float)time),s=1-(1-t)*(1-t);
                        var before=GUI.matrix;
                        GUI.matrix=before*Matrix4x4.TRS(new Vector3(160,90),Quaternion.Euler(0,0,Mathf.Lerp(-45,315,EaseOutExpo(t))),Vector3.one);
                        MainTransitionRect(-320*s,-180*s,640*s,360*s,EaseOutQuint(t));GUI.matrix=before;
                    }
                    else {float a=1-EaseOutExpo((time-1)/.5);if(a>0)MainTransitionRect(0,0,320,180,a);}
                    return;
                }
                float outTime=Mathf.Clamp01((float)((time-1)/.5));
                float ease=time<1?EaseOutExpo(time):1-Mathf.Pow(2,10*(outTime-1));
                float movement=time<1?100*(1-ease):100*(1-ease);
                float bg=time<1?Mathf.Clamp01((float)time*2):Mathf.Clamp01((1.5f-(float)time)*4);
                NativeSprite("sp_menutrans_bg",mainTransitionGraphic,0,0,1,1,bg,highResolution:true);
                NativeSprite("sp_menutrans_corners",0,-movement,-movement,highResolution:true);
                NativeSprite("sp_menutrans_corners",1,165+movement,-movement,highResolution:true);
                NativeSprite("sp_menutrans_corners",2,165+movement,95+movement,highResolution:true);
                NativeSprite("sp_menutrans_corners",3,-movement,95+movement,highResolution:true);
                var matrix=GUI.matrix;
                float rotation=time<1?Mathf.Lerp(-180,0,ease):180*(1-ease);
                GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(160,90),Quaternion.Euler(0,0,-rotation),Vector3.one);
                float scale=time<1?ease:2-ease;
                NativeSprite("sp_menutrans_diamonds",mainTransitionGraphic,0,0,scale,scale,time<1?1:1-outTime,highResolution:true);
                GUI.matrix=matrix;
            });
        }
        // GUI transitions animate at output resolution, while their original
        // point-sampled textures retain their source pixels and lettering.
        void MainTransitionRect(float x,float y,float width,float height,float alpha)
        {
            var before=GUI.color;GUI.color=new Color(1,1,1,alpha);
            PixelCanvas.DrawHighResolutionTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);GUI.color=before;
        }
        void DisposeBootMenu()
        {
            if(titleVideo!=null){titleVideo.errorReceived-=TitleVideoError;titleVideo.prepareCompleted-=PlayPreparedTitle;titleVideo.Stop();}
            if(bootAudio!=null)bootAudio.Stop();
            foreach(var clip in bootSounds.Values)if(clip!=null)Destroy(clip);bootSounds.Clear();
            foreach(var image in mainRatingBackdrops)if(image!=null)Destroy(image);
            if(mainBackdropTexture!=null)Destroy(mainBackdropTexture);
        }
        void BootOutline(float x,float y,float w,float h,Color color)
        {Rect(x,y,w,1,color);Rect(x,y+h-1,w,1,color);Rect(x,y,1,h,color);Rect(x+w-1,y,1,h,color);}
    }
}
