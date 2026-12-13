using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    [Serializable] public sealed class MenuMediaCatalog {public MenuMedia[] previews;}
    [Serializable] public sealed class MenuMedia {public string key,file,sha256;public double previewLength,songLength;}

    public sealed partial class PhaseOneGame
    {
        readonly Dictionary<string,MenuMedia> menuMedia=new Dictionary<string,MenuMedia>();
        readonly Dictionary<string,AudioClip> menuSounds=new Dictionary<string,AudioClip>();
        AudioSource previewAudio,menuAudio;
        AudioClip previewClip;
        Texture2D vsGrade;
        HudBitmapFont difficultyFont,menuTechFont;
        SongMenuBackdrop menuBackdrop;
        Texture2D menuBackdropTexture;
        Texture2D difficultyStrip;
        readonly Texture2D[] difficultyNumbers=new Texture2D[4];
        readonly Color32[][] difficultyMasks=new Color32[4][];
        readonly SongMenuSelection difficultySelection=new SongMenuSelection();
        readonly List<MenuEntry> menuEntries=new List<MenuEntry>();
        sealed class MenuEntry {public int song,chart;public MenuEntry(int s,int c){song=s;chart=c;}}
        int menuCursor;
        double menuTitleEpoch;
        readonly byte[] menuBackdropPixels=new byte[320*180*4];
        readonly Color32[] menuBackdropUpload=new Color32[320*180];
        double menuBackdropEpoch;
        long menuBackdropFrame=-1;
        bool menuBackdropActive;
        int difficultyTexturesSong=-1;
        HudBitmapFont MenuFont=>profile?.Option(49)==1?transitionFont??hudFont:profile?.Option(49)==2?alternateMenuFont??hudFont:hudFont;
        UnityWebRequest previewRequest;
        string previewKey="";
        int previewTicket,confirmRow,menuStatsPage;
        bool previewAttempted;
        double previewDue,previewStarted,confirmOpened,menuScroll,menuRepeatAt;
        int menuHeldDirection;
        double menuHoldStarted;
        bool menuWasRapid;
        LocalProfile songMenuPositionProfile;
        bool songMenuPositionDirty;
        readonly Color32[] difficultyStripPixels=new Color32[55*12],difficultyTintPixels=new Color32[144];
        readonly Dictionary<string,string[]> wrappedMenuTitles=new Dictionary<string,string[]>();
        bool MenuRapidScrolling=>state==ScreenState.Songs && menuPopup==0 && menuHeldDirection!=0 &&
            (KeyboardHeld(Key.UpArrow)||KeyboardHeld(Key.DownArrow)) && Time.unscaledTimeAsDouble-menuHoldStarted>=.5;

        void LoadSongMenu()
        {
            var data=JsonUtility.FromJson<MenuMediaCatalog>(File.ReadAllText(Path.Combine(Root,"menu.json")));
            foreach(var item in data.previews)menuMedia[item.key]=item;
            Color first=MenuColor(ScoreGrade.VsStart),last=MenuColor(ScoreGrade.VsEnd),middle=Color.Lerp(first,last,.5f);
            vsGrade=MenuFont.GradientText("VS",first,middle,last,middle);
            difficultyFont=new HudBitmapFont(Path.Combine(Root,"Fonts"),"fnt_difficulty");
            menuTechFont=new HudBitmapFont(Path.Combine(Root,"Fonts"),"techstats");
            var gradient=art["sp_v3bg_mainmenu_0"];var noise=art["_filter_heathaze_noise_sprite_0"];
            var pattern=art["sp_v4bg_pattern_0"];
            menuBackdrop=new SongMenuBackdrop(MenuPixels(gradient),gradient.width,gradient.height,MenuPixels(noise),noise.width,noise.height,
                MenuPixels(pattern),pattern.width,pattern.height);
            menuBackdropTexture=new Texture2D(320,180,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            difficultyStrip=new Texture2D(55,12,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            LoadMenuCards();LoadNativePacks();RestoreSongMenuPosition();
            previewAudio=gameObject.AddComponent<AudioSource>();previewAudio.playOnAwake=false;previewAudio.loop=true;
            menuAudio=gameObject.AddComponent<AudioSource>();menuAudio.playOnAwake=false;
            StartCoroutine(new GuardedEnumerator(LoadMenuSounds(),()=>true,e=>Debug.LogWarning("Menu sound unavailable: "+e.Message)));
        }
        IEnumerator LoadMenuSounds()
        {
            foreach(string name in new[]{"sfx_songsel_cursor","sfx_songsel_diff","sfx_songsel_select","notesnd_1","notesnd_2","notesnd_3","sfx_note_hit","_2024resultsleadin","_2024results","sfx_failsong","bgm_store_350","sfx_songsel_sweep","sfx_songsel_cursorOLD","sfx_songsel_selectOLD","sound0","select"})
                using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.Combine(Root,"Audio",name+".ogg")).AbsoluteUri,AudioType.OGGVORBIS))
                {
                    request.timeout=30;yield return request.SendWebRequest();
                    if(request.result==UnityWebRequest.Result.Success)menuSounds[name]=DownloadHandlerAudioClip.GetContent(request);
                }
        }
        void MenuSound(string name)
        {if(hitSound!=null && menuSounds.TryGetValue(name,out var clip))hitSound.PlayOneShot(clip,profile.SoundEffectVolume);}
        void StopPreview()
        {
            if(previewKey=="" && previewClip==null && previewRequest==null)return;
            previewTicket++;previewRequest?.Abort();previewKey="";previewAttempted=false;
            if(previewAudio!=null){previewAudio.Stop();previewAudio.clip=null;}
            if(previewClip!=null){Destroy(previewClip);previewClip=null;}
        }
        void UpdateSongMenu()
        {
            if(!contentReady || previewAudio==null)return;
            if(state!=ScreenState.Shop)shopMusic?.Stop();
            if(mainTransition){StopPreview();return;}
            if(state==ScreenState.Shop){UpdateShopPreview();return;}
            if(state==ScreenState.Soundscan && scanPage==ScanPage.Confirm)
            {UpdatePreparedSong();RequestMenuJacket();UpdateAnimatedJacket();return;}
            // Process the held step before checking idle deadlines. A slow frame
            // must not start preparing the song that this same frame scrolls past.
            if(state==ScreenState.Songs && menuPopup==0)MenuStepHeld();
            if(state==ScreenState.Songs)RememberSongMenuPosition();
            if(state!=ScreenState.Songs)menuHeldDirection=0;
            if(state!=ScreenState.Songs && state!=ScreenState.Confirm && state!=ScreenState.Loading){ReleaseAnimatedJacket();menuBackdropActive=false;StopPreview();return;}
            if(!menuBackdropActive){menuBackdropActive=true;menuBackdropEpoch=Time.unscaledTimeAsDouble;menuBackdropFrame=-1;}
            menuScroll=SongMenuLogic.Smooth(menuScroll,menuCursor,Time.unscaledDeltaTime);
            UpdateMenuChrome();
            difficultySelection.Update(Time.unscaledDeltaTime,Array.Exists(Song.charts,c=>c.difficulty=="BACKSTAGE"));
            if(state==ScreenState.Confirm)
            {
                confirmCam=(float)MenuChromeLogic.PagePosition(confirmCam,Mathf.Clamp(22*(confirmRow-2),0,ConfirmOptionCount*22-102),Time.unscaledDeltaTime);
                if(confirmRow==3)confirmPreviewPosition+=Time.unscaledDeltaTime*100*(1+profile.speed/5);
                else confirmPreviewPosition=0;
            }
            if(state==ScreenState.Loading){StopPreview();return;}
            if(menuEntries.Count==0){StopPreview();return;}
            RequestMenuJacket();UpdateAnimatedJacket();
            if(MenuRapidScrolling)
            {
                if(!menuWasRapid){audioPreparationTicket++;preparationRequest?.Abort();wantedAudio="";}
                menuWasRapid=true;StopPreview();return;
            }
            if(menuWasRapid){menuWasRapid=false;stableSelection="";}
            UpdatePreparedSong();
            string key=AudioKey;
            if(previewKey!=key)
            {
                StopPreview();previewKey=key;previewDue=Time.unscaledTimeAsDouble+.1;previewAttempted=false;
            }
            if(!previewAttempted && Time.unscaledTimeAsDouble>=previewDue)
            {
                previewAttempted=true;int ticket=++previewTicket;
                StartCoroutine(new GuardedEnumerator(LoadPreview(key,ticket),()=>ticket==previewTicket,
                    e=>Debug.LogWarning("Preview unavailable: "+e.Message)));
            }
            previewAudio.volume=profile.BgmVolume*(float)Math.Sin(Math.PI*.5*SongTransition.Clamp((Time.unscaledTimeAsDouble-previewStarted)/.5));
        }
        IEnumerator LoadPreview(string key,int ticket)
        {
            if(!menuMedia.TryGetValue(key,out var entry))yield break;
            using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.Combine(Root,entry.file)).AbsoluteUri,AudioType.OGGVORBIS))
            {
                previewRequest=request;request.timeout=30;
                try
                {
                    yield return request.SendWebRequest();
                    if(ticket!=previewTicket)yield break;
                    if(request.result!=UnityWebRequest.Result.Success)throw new IOException(request.error);
                    previewClip=DownloadHandlerAudioClip.GetContent(request);previewAudio.clip=previewClip;
                    previewStarted=Time.unscaledTimeAsDouble;previewAudio.volume=0;previewAudio.Play();
                }
                finally{if(previewRequest==request)previewRequest=null;}
            }
        }
        void DisposeSongMenu()
        {
            if(sortNoticeTexture!=null)Destroy(sortNoticeTexture);
            DisposePackSelect();StopPreview();foreach(var clip in menuSounds.Values)if(clip!=null)Destroy(clip);if(vsGrade!=null)Destroy(vsGrade);
            difficultyFont?.Dispose();menuTechFont?.Dispose();if(menuBackdropTexture!=null)Destroy(menuBackdropTexture);
            if(difficultyStrip!=null)Destroy(difficultyStrip);
            ClearDifficultyTextures();
        }
        static byte[] MenuPixels(Texture2D texture)
        {
            var colors=texture.GetPixels32();var result=new byte[colors.Length*4];
            for(int y=0;y<texture.height;y++)for(int x=0;x<texture.width;x++)
            {
                var c=colors[(texture.height-1-y)*texture.width+x];int i=(y*texture.width+x)*4;
                result[i]=c.r;result[i+1]=c.g;result[i+2]=c.b;result[i+3]=c.a;
            }
            return result;
        }
        void DrawMenuBackdrop()
        {
            float brightness=PackBackdropBrightness;
            if(brightness<=0){Rect(0,0,320,180,Color.black);return;}
            double age=Math.Max(0,Time.unscaledTimeAsDouble-menuBackdropEpoch);long frame=(long)Math.Floor(age*60+1e-7);
            if(Event.current.type==EventType.Repaint && frame!=menuBackdropFrame)
            {
                menuBackdrop.Render(age,menuBackdropPixels);
                for(int y=0;y<180;y++)for(int x=0;x<320;x++)
                {
                    int i=(y*320+x)*4;
                    menuBackdropUpload[(179-y)*320+x]=new Color32(menuBackdropPixels[i],menuBackdropPixels[i+1],menuBackdropPixels[i+2],255);
                }
                menuBackdropTexture.SetPixels32(menuBackdropUpload);menuBackdropTexture.Apply(false,false);menuBackdropFrame=frame;
            }
            GUI.color=new Color(brightness,brightness,brightness);PixelCanvas.DrawTexture(new Rect(0,0,320,180),menuBackdropTexture);GUI.color=Color.white;
        }
        void ClearDifficultyTextures()
        {
            for(int i=0;i<4;i++)
            {
                if(difficultyNumbers[i]!=null)Destroy(difficultyNumbers[i]);
                difficultyNumbers[i]=null;difficultyMasks[i]=null;
            }
        }
        int ChartAtMenuSlot(int slot)
        {for(int i=0;i<Song.charts.Length;i++)if(MenuSlot(Song.charts[i])==slot)return i;return -1;}
        Texture2D BakeDifficultyNumber(string label)
        {
            var texture=difficultyFont.GradientText(SongMenuChrome.Digits(label),Color.white,Color.white,Color.white,Color.white,12,12,true);
            var pixels=texture.GetPixels32();
            if(SongMenuChrome.HasPlus(label))
            {
                var plus=art["sp_plus_0"];var src=plus.GetPixels32();
                for(int y=0;y<3;y++)for(int x=0;x<3;x++)
                {
                    var c=src[(2-y)*3+x];if(c.a>0)pixels[(10-y)*12+9+x]=c;
                }
            }
            texture.SetPixels32(pixels);texture.Apply(false,false);return texture;
        }
        void DrawMenuDifficulties(bool interactive)
        {
            bool backstage=Array.Exists(Song.charts,c=>c.difficulty=="BACKSTAGE");
            if(difficultyTexturesSong!=songIndex)
            {
                ClearDifficultyTextures();difficultyTexturesSong=songIndex;
                for(int slot=0;slot<4;slot++)
                {
                    int c=ChartAtMenuSlot(slot);
                    string level=c>=0?Song.charts[c].level:Song.levels!=null && slot<Song.levels.Length?Song.levels[slot].label:"0";
                    if(c<0 && level=="0")continue;
                    difficultyNumbers[slot]=BakeDifficultyNumber(level);
                    difficultyMasks[slot]=difficultyNumbers[slot].GetPixels32();
                }
            }
            if(Event.current.type==EventType.Repaint)
            {
                var pixels=difficultyStripPixels;
                for(int y=0;y<12;y++)for(int x=0;x<55;x++)
                    pixels[(11-y)*55+x]=new Color32((byte)difficultySelection.Background(x,y,0),
                        (byte)difficultySelection.Background(x,y,1),(byte)difficultySelection.Background(x,y,2),255);
                difficultyStrip.SetPixels32(pixels);difficultyStrip.Apply(false,false);
                for(int slot=0;slot<4;slot++)
                {
                    if(difficultyNumbers[slot]==null)continue;
                    var tinted=difficultyTintPixels;
                    for(int y=0;y<12;y++)for(int x=0;x<12;x++)
                    {
                        int at=(11-y)*12+x;var mask=difficultyMasks[slot][at];
                        tinted[at]=new Color32((byte)(difficultySelection.Number(slot,y,0,backstage)*mask.r/255),
                            (byte)(difficultySelection.Number(slot,y,1,backstage)*mask.g/255),
                            (byte)(difficultySelection.Number(slot,y,2,backstage)*mask.b/255),
                            (byte)(mask.a*difficultySelection.Alpha(slot)));
                    }
                    difficultyNumbers[slot].SetPixels32(tinted);difficultyNumbers[slot].Apply(false,false);
                }
            }
            float start=(float)difficultySelection.Start,end=(float)difficultySelection.End,width=end-start+1;
            GUI.color=Color.white;

            PixelCanvas.DrawTextureWithTexCoords(new Rect(start,17,width,12),difficultyStrip,new Rect((start-150)/55,0,width/55,1));
            MenuOutline(start-1,SongMenuChrome.SelectionFrameY,width+2,SongMenuChrome.SelectionFrameHeight);
            for(int slot=0;slot<4;slot++)
            {
                if(difficultyNumbers[slot]==null)continue;
                int c=ChartAtMenuSlot(slot);GUI.color=new Color(1,1,1,c>=0?1:.3f);
                PixelCanvas.DrawTexture(new Rect(SongMenuChrome.NumberX(slot),16,12,12),difficultyNumbers[slot]);
                GUI.color=Color.white;
                if(c>=0 && interactive && GUI.Button(new Rect(149+14*slot,14,14,19),GUIContent.none,GUIStyle.none))
                    SelectMenuDifficulty(slot);
            }
        }
        static int MenuSlot(ChartInfo chart)=>NativeLibrary.Slot(chart);
        void RestoreSongMenuPosition()
        {
            int selected=Array.FindIndex(catalog.songs,s=>s.key==profile.lastFreeplaySong);
            songIndex=Math.Max(0,selected);
            var charts=catalog.songs[songIndex].charts;
            var slots=new int[charts.Length];for(int i=0;i<slots.Length;i++)slots[i]=MenuSlot(charts[i]);
            chartIndex=SongMenuLogic.ChartForSlot(slots,profile.lastFreeplaySongDifficulty);
            difficultySelection.Reset(profile.lastFreeplayPrimary,Array.Exists(charts,c=>c.difficulty=="BACKSTAGE"));
            difficultySelection.SetRange(profile.lastFreeplayPrimary,profile.lastFreeplaySecondary);
            menuCursor=0;menuScroll=0;RebuildMenuEntries();
            if(selected<0 && menuEntries.Count>0)SelectMenuEntry(0);
            menuScroll=menuCursor;
        }
        void RememberSongMenuPosition()
        {
            if(!contentReady||profile==null||soundscanFlow||shopSongFlow||
                (state!=ScreenState.Songs&&state!=ScreenState.Confirm))return;
            if(songMenuPositionProfile!=profile){songMenuPositionProfile=profile;songMenuPositionDirty=false;}
            int primary=confirmFocusActive?confirmPrimary:difficultySelection.Primary;
            int secondary=confirmFocusActive?confirmSecondary:difficultySelection.Secondary;
            if(profile.lastFreeplayPrimary!=primary||profile.lastFreeplaySecondary!=secondary)songMenuPositionDirty=true;
            profile.lastFreeplayPrimary=primary;profile.lastFreeplaySecondary=secondary;
            if(menuEntries.Count==0)return;
            string key=Song.key;int slot=MenuSlot(Song.charts[confirmFocusActive?confirmOriginalChart:chartIndex]);
            if(profile.lastFreeplaySong!=key||profile.lastFreeplaySongDifficulty!=slot)songMenuPositionDirty=true;
            profile.lastFreeplaySong=key;profile.lastFreeplaySongDifficulty=slot;
        }
        void PersistPendingSongMenuPosition()
        {
            // A temporary test/preview profile must never flush into the profile
            // restored by its owner when the application (or Play mode) closes.
            if(songMenuPositionProfile!=profile)return;
            RememberSongMenuPosition();
            if(songMenuPositionDirty)Save();
        }
        void RebuildMenuEntries()
        {
            int oldSong=songIndex,oldChart=chartIndex,oldCursor=menuCursor;
            int target=MenuSlot(catalog.songs[oldSong].charts[oldChart]);
            target=Math.Max(difficultySelection.Low,Math.Min(difficultySelection.High,target));
            menuEntries.Clear();
            foreach(var row in NativeLibrary.Build(catalog,profile,nativePacks[profile.pack],difficultySelection.Primary,difficultySelection.Secondary,menuShatter))
                menuEntries.Add(new MenuEntry(row.song,row.chart));
            if(menuEntries.Count==0){menuCursor=0;return;}
            int selected=-1,distance=int.MaxValue;
            for(int i=0;i<menuEntries.Count;i++)if(menuEntries[i].song==oldSong)
            {
                int d=Math.Abs(MenuSlot(catalog.songs[oldSong].charts[menuEntries[i].chart])-target);
                if(d<distance){selected=i;distance=d;}
            }
            menuCursor=selected>=0?selected:SongMenuLogic.Wrap(oldCursor,menuEntries.Count);
            menuScroll+=menuCursor-oldCursor;
            SelectMenuEntry(menuCursor);
        }
        void SelectMenuEntry(int index)
        {CancelOriginLink();var row=menuEntries[index];if(songIndex!=row.song || chartIndex!=row.chart)menuTitleEpoch=Now;menuCursor=index;songIndex=row.song;chartIndex=row.chart;}
        void SelectMenuDifficulty(int slot)
        {
            if(state==ScreenState.Confirm){FocusConfirmDifficulty(slot);return;}
            difficultySelection.Select(slot);RebuildMenuEntries();MenuSound("sfx_songsel_diff");
        }
        void MenuOutline(float x,float y,float width,float height)
        {
            Rect(x,y,width,1,Color.white);Rect(x,y+height-1,width,1,Color.white);
            Rect(x,y,1,height,Color.white);Rect(x+width-1,y,1,height,Color.white);
        }
        BestRecord MenuRecord(SongData song,ChartInfo chart)=>profile.Find(NativeLibrary.RecordKey(song,chart,mirror));
        void OpenSongConfirm()
        {if(menuEntries.Count==0 || !NativeLibrary.IsPlayable(profile,Song,Chart))return;CancelOriginLink();confirmRow=0;confirmOpened=Time.unscaledTimeAsDouble;confirmCam=0;BeginConfirmFocus();state=ScreenState.Confirm;confirmRepeat.Reset();StartSongPreparation();MenuSound("sfx_songsel_select");}
        void CloseSongConfirm(){RestoreConfirmFocus();if(shopSongFlow){audioPreparationTicket++;preparationRequest?.Abort();wantedAudio="";OpenShop(true);}else state=ScreenState.Songs;MenuSound("sfx_songsel_cursor");}
        bool MenuStepHeld()
        {
            int direction=KeyboardHeld(Key.DownArrow)?1:KeyboardHeld(Key.UpArrow)?-1:0;
            if(direction==0){menuHeldDirection=0;return false;}
            double now=Time.unscaledTimeAsDouble;
            if(direction!=menuHeldDirection){menuHeldDirection=direction;menuHoldStarted=now;menuRepeatAt=now+.5;ChangeSong(direction);return true;}
            if(now>=menuRepeatAt){menuRepeatAt=now+4/60.0;ChangeSong(direction);return true;}
            return false;
        }
        bool KeyboardHeld(Key key)=>UnityEngine.InputSystem.Keyboard.current!=null && UnityEngine.InputSystem.Keyboard.current[key].isPressed;
        void AdjustConfirm(int step)
        {
            if(confirmRow==0)
            {
                if(menuShatter)return;
                for(int i=1;i<=4;i++)
                {
                    int slot=SongMenuLogic.Wrap(MenuSlot(Chart)+Math.Sign(step)*i,4);
                    if(ChartAtMenuSlot(slot)<0)continue;
                    FocusConfirmDifficulty(slot);return;
                }
            }
            else if(confirmRow==1){profile.noteSounds=SongMenuLogic.Wrap(profile.noteSounds+Math.Sign(step),5);PreviewNoteSound();}
            else if(confirmRow==2){profile.topNumberMode=SongMenuLogic.Wrap(profile.topNumberMode+Math.Sign(step),7);profile.showCombo=profile.topNumberMode!=0;}
            else if(confirmRow==3)profile.speed=Mathf.Clamp((float)Math.Round(profile.speed+step*(KeyboardHeld(Key.LeftShift)||KeyboardHeld(Key.RightShift)?.1f:1),1),1,20);
            else if(confirmRow==4){mirror=!mirror;profile.mirrorMode=mirror;StartSongPreparation();}
            else if(confirmRow==5)profile.boostMode=SongMenuLogic.Wrap(profile.boostMode+Math.Sign(step),3);
            else if(confirmRow==6)profile.gaugeMode=SongMenuLogic.Wrap(profile.gaugeMode+Math.Sign(step),4);
            MenuSound("sfx_songsel_diff");
        }
        void DrawNativeSongMenu(bool confirm)
        {
            var matrix=GUI.matrix;var color=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            PixelCanvas.BeginGroup(new Rect(0,0,320,180));
            bool interactive=(state==ScreenState.Songs || state==ScreenState.Confirm) && menuPopup==0;
            try
            {
                DrawMenuBackdrop();
                double age=Time.unscaledTimeAsDouble-confirmOpened;
                float fade=confirm?1-(float)Math.Sin(Math.PI*.5*SongTransition.Clamp(age/.5)):1;
                PixelCanvas.BeginGroup(new Rect(0,0,207,180));
                for(int i=0;i<menuEntries.Count;i++)
                {
                    float y=(float)(90+26*(i-menuScroll));
                    if(confirm && i==menuCursor)y=(float)SongMenuLogic.ConfirmCardY(age);
                    if(y<-23 || y>180)continue;
                    DrawMenuCard(i,4,y,i==menuCursor?1:fade);
                    if(!confirm && interactive && GUI.Button(new Rect(4,y,199,23),GUIContent.none,GUIStyle.none))
                    {
                        if(menuCursor==i)OpenSongConfirm();
                        else{SelectMenuEntry(i);MenuSound("sfx_songsel_cursor");}
                    }
                }
                PixelCanvas.EndGroup();
                Rect(209,14,111,152,new Color(0,0,0,.8f));
                Rect(208,14,1,152,Color.white);Rect(0,13,320,1,Color.white);Rect(0,166,320,1,Color.white);
                Rect(0,14,208,19,new Color(0,0,0,.8f));Rect(0,167,320,13,new Color(0,0,0,.8f));
                Rect(0,33,208,1,Color.white);Rect(0,0,320,13,new Color(0,0,0,.8f));
                Rect(96,13,1,20,Color.white);Rect(146,13,1,20,Color.white);
                Rect(0,14,1,19,Color.white);
                DrawMenuProfileAndTooltip();DrawMenuFooter();
                if(!menuShatter && menuEntries.Count>0)DrawMenuDifficulties(interactive);
                if(menuEntries.Count==0){MenuFont.Draw("NO MATCHING CHARTS",104,88,Color.white,1);DrawNativeMenuPopup();return;}
                // The source explicitly uses Phosphor for this top title strip,
                // independently of the configurable default card/menu font.
                transitionFont.Draw(SongArtist,318,2,new Color(.5f,.5f,.5f),2);
                float artistWidth=transitionFont.Metrics.Measure(SongArtist);
                transitionFont.Draw(SongTitle,316-artistWidth,2,Color.white,2);
                if(Song.isOriginal)NativeSprite("sp_originalgimmick",0,2,2);
                PixelCanvas.DrawHighResolutionTexture(new Rect(214,19,100,100),MenuJacket());
                // Native draw_rectangle(...,true) surrounds the 100px jacket.
                MenuOutline(213,18,102,102);
                DrawMenuStatistics();
                if(confirm)DrawNativeConfirmPanel(age,interactive);
                if(!confirm)DrawNativeMenuPopup();
                if(!confirm && interactive && GUI.Button(new Rect(209,120,111,46),GUIContent.none,GUIStyle.none))ChangeMenuStatsPage(1);
            }
            finally{PixelCanvas.EndGroup();GUI.matrix=matrix;GUI.color=color;}
        }
        void DrawMenuCard(int index,float x,float y,float alpha)
        {
            if(alpha<=0)return;
            var row=menuEntries[index];var song=catalog.songs[row.song];var chart=song.charts[row.chart];
            bool selected=index==menuCursor;
            PixelCanvas.BeginGroup(new Rect(x,y,199,23));
            NativeSprite(menuShatter?"sp_songselect_shatter_track":"sp_songselect_track",selected?1:0,0,0,1,1,alpha);
            string jacket=string.IsNullOrEmpty(chart.jacketKey)?song.key:chart.jacketKey;
            GUI.color=new Color(1,1,1,.3f*alpha);
            PixelCanvas.DrawTexture(new Rect(22,2,155,18.6f),cardArt["song_"+jacket+"_0"]);
            GUI.color=Color.white;
            if(menuShatter)
            {
                var specialRecord=MenuRecord(song,chart);var specialInk=selected?new Color(0,0,0,alpha):new Color(1,1,1,alpha);
                string specialTitle=string.IsNullOrEmpty(chart.title)?song.title:chart.title;
                float titleWidth=MenuFont.Metrics.Measure(specialTitle);
                if(titleWidth<=145)MenuFont.Draw(specialTitle,88,2,specialInk,1);
                else
                {
                    PixelCanvas.BeginGroup(new Rect(22,2,145,10));
                    MenuFont.Draw(specialTitle,selected?-(float)TitleMarquee.Offset(titleWidth,145,Now-menuTitleEpoch):0,0,specialInk);
                    PixelCanvas.EndGroup();
                }
                MenuFont.Draw(chart.difficulty+" "+chart.level,88,12,new Color(1,1,1,alpha),1);
                if(specialRecord!=null)
                {
                    NativeSprite("sp_songobject_lamp",specialRecord.allCritical?2:specialRecord.fullCombo?1:0,171,12,1,1,alpha);
                    if(ScoreGrade.Index(specialRecord.score)<13)MenuFont.Draw(ScoreGrade.Name(specialRecord.score),185,2,MenuColor(ScoreGrade.Color(ScoreGrade.Index(specialRecord.score))),1);
                }
                PixelCanvas.EndGroup();return;
            }
            string sprite="sp_sqdiffs2_"+(chart.difficulty=="OPENING"?"opn":chart.difficulty=="MIDDLE"?"mid":chart.difficulty=="FINALE"?"fin":chart.difficulty=="BACKSTAGE"?"bst":"enc");
            NativeSprite(sprite,SongMenuLogic.LevelFrame(chart.level),2,2,1,1,alpha);
            var record=MenuRecord(song,chart);
            if(record!=null)NativeSprite("sp_songobject_lamp",record.allCritical?2:record.fullCombo?1:0,178,12,1,1,alpha);
            if(record!=null && ScoreGrade.Index(record.score)<13)
            {
                int grade=ScoreGrade.Index(record.score);
                if(grade==0)
                {GUI.color=new Color(1,1,1,alpha);PixelCanvas.DrawTexture(new Rect(188-vsGrade.width/2f,2,vsGrade.width,vsGrade.height),vsGrade);GUI.color=Color.white;}
                else
                {var gradeColor=MenuColor(ScoreGrade.Color(grade));gradeColor.a=alpha;MenuFont.Draw(ScoreGrade.Name(record.score),188,2,gradeColor,1);}
            }
            if(profile.favourites.Contains(song.id))NativeSprite("sp_favourite",0,167,2,1,1,alpha);
            string title=string.IsNullOrEmpty(chart.title)?song.title:chart.title;
            var ink=selected?new Color(0,0,0,alpha):new Color(1,1,1,alpha);
            DrawMenuWrapped(title,99,14,153,ink,2);
            string lockHint=NativeLibrary.LockHint(profile,song,chart);
            if(lockHint.Length>0)
            {
                // Native frame 2 covers the complete card at 90% when selected,
                // 50% otherwise. Preserve that display-space darkening in Unity's
                // linear framebuffer; the hint is drawn after the mask.
                float remaining=selected?.1f:.5f;
                float opacity=QualitySettings.activeColorSpace==ColorSpace.Linear?1-Mathf.GammaToLinearSpace(remaining):1-remaining;
                NativeSprite("sp_songselect_track",2,0,0,1,1,opacity*alpha);
                DrawMenuWrapped(lockHint,99,14,149,new Color(1,1,1,alpha),2);
            }
            PixelCanvas.EndGroup();
        }
        void DrawMenuWrapped(string value,float x,float y,float width,Color color,int lines=2)
        {
            string cacheKey=width+"/"+value;
            if(!wrappedMenuTitles.TryGetValue(cacheKey,out var parts))
            {
                var wrapped=new List<string>();string line="";
                foreach(char c in value)
                {
                    if(line.Length>0 && MenuFont.Metrics.Measure(line+c)>width){wrapped.Add(line);line="";}
                    line+=c;
                }
                if(line.Length>0)wrapped.Add(line);
                parts=wrapped.ToArray();wrappedMenuTitles.Add(cacheKey,parts);
            }
            int count=Math.Min(lines,parts.Length);
            float totalHeight=MenuFont.Metrics.Data.lineHeight+(count-1)*10;
            for(int i=0;i<count;i++)DrawMenuCentered(parts[i],x,y-totalHeight/2+i*10,color);
        }
        // GameMaker rounds half a measured text width down on its text surface.
        // Keep even-width labels in place; odd widths must not start on .5px.
        void DrawMenuCentered(string value,float x,float y,Color color)
            =>MenuFont.Draw(value,x-Mathf.Floor(MenuFont.Metrics.Measure(value)/2),y,color);
        static Color MenuColor(int rgb)=>new Color32((byte)rgb,(byte)(rgb>>8),(byte)(rgb>>16),255);
        void DrawNativeConfirmPanel(double age,bool interactive)
        {
            float x=(float)SongMenuLogic.ConfirmPanelX(age);
            // Add one white row above and below the scrolling content while
            // keeping its viewport, text positions and scroll range unchanged.
            Rect(x,59,108,106,Color.black);
            Rect(x+1,60,106,104,Color.white);
            PixelCanvas.BeginGroup(new Rect(x+1,61,106,102));
            Rect(0,0,106,102,Color.white);
            string[] names={"Difficulty","Note Sounds","Top Display","Scroll Speed","Mirror Mode","Boost Type","Gauge Type"};
            string[] values={Chart.difficulty,new[]{"OFF","TYPE 1","TYPE 2","TYPE 3","TYPE 4"}[profile.noteSounds],
                TopNumberDisplay.Labels[profile.topNumberMode],profile.speed.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture),mirror?"ON":"OFF",
                new[]{"OFF","POINTS","BATTERY"}[profile.boostMode],DecryptionGauge.Names[profile.gaugeMode]};
            for(int i=0;i<ConfirmOptionCount;i++)
            {
                float y=i*22-(float)Math.Round(confirmCam);
                Rect(1,y+11,104,11,Color.black);
                DrawMenuCentered(names[i],53,y,Color.black);
                DrawMenuCentered(values[i],53,y+12,Color.white);
                if(confirmRow==i)NativeSprite("sp_songconfirm_arrows",0,2,y+12);
                if(interactive && GUI.Button(new Rect(0,y,106,22),GUIContent.none,GUIStyle.none))
                {confirmRow=i;confirmRepeat.Reset();AdjustConfirm(1);}
            }
            PixelCanvas.EndGroup();
            if(confirmRow==3)
            {
                NativeSprite("sp_heightpreview",0,x+110,32);
                NativeSprite("sp_small_boi",0,x+112,34+(float)Math.Floor(confirmPreviewPosition%121));
            }
        }
    }
}
