using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        enum ScanPage {Maps,Paths,Tickets,Medals,Confirm,Arcade,ArcadePaths,ArcadeReward,VoidSongs,VoidChallenges}
        SoundscanCatalog soundscanCatalog;
        ScanPage scanPage,scanConfirmReturn;
        int scanCursor,scanMap,scanDifficulty,scanPath,scanRow,scanBoost,scanArcadeDifficulty,scanVice,scanVoidCursor,scanVoidChart,scanVoidChallenge;
        int scanReturnSong,scanReturnChart;
        double scanEpoch,scanOffset,scanNoticeUntil;
        int scanMapSlide;
        double scanMapSlideOpened,scanRewardOpened,scanRewardCloseOpened;
        SoundscanReward scanRewardShown;
        bool scanRewardClosing;
        string scanNotice="",scanRunId="";
        bool soundscanFlow;
        bool scanRunBoostPaid;
        SoundscanPath scanSelected;
        SoundscanGate scanRunGate;
        double scanRunMultiplier;
        int scanRunChallenge,scanRunBoost;
        SoundscanEarnings scanEarnings;
        readonly Queue<SoundscanReward> scanRewards=new Queue<SoundscanReward>();
        readonly System.Random scanRandom=new System.Random();
        readonly System.Random scanRewardRandom=new System.Random();
        readonly HeldRepeat scanRepeat=new HeldRepeat();
        readonly Dictionary<string,AudioClip> scanMusic=new Dictionary<string,AudioClip>();
        AudioSource scanAudio;
        SoundscanBackdropRenderer scanBackdropRenderer;
        SoundscanCardRenderer scanCardRenderer;
        Texture scanBackdropTexture;
        double scanBackgroundEpoch;
        readonly List<int> scanMaps=new List<int>();
        readonly List<int> scanVoidSongs=new List<int>();
        SoundscanArcade ScanArcade=>profile.soundscan.arcade.Find(a=>a.difficulty==scanArcadeDifficulty);
        SoundscanMap ScanMap=>scanMap==9 && profile.soundscan.voidClears>0?new SoundscanMap{id=9,name="Void",maxEp=100000,rewards=new[]{new SoundscanReward{ep=50000,type=6,amount=50},new SoundscanReward{ep=100000,type=5,amount=100}},gates=Array.Empty<SoundscanGate>()}:soundscanCatalog.maps[scanMap];
        ShopProgress ScanProgress=>SoundscanLogic.MapProgress(profile,ScanMap);
        Color ScanColor=>scanPage==ScanPage.Arcade || scanPage==ScanPage.ArcadePaths || scanPage==ScanPage.ArcadeReward?MenuColor(5979027):scanMap==9 && scanPage!=ScanPage.Maps?new Color(.88f,.88f,.88f):MenuColor(11000872);
        void LoadSoundscan()
        {
            soundscanCatalog=JsonUtility.FromJson<SoundscanCatalog>(File.ReadAllText(Path.Combine(Root,"soundscan.json")));
            SoundscanLogic.ApplyCatalog(catalog,soundscanCatalog);
            scanAudio=gameObject.AddComponent<AudioSource>();scanAudio.playOnAwake=false;scanAudio.loop=true;
            scanBackdropRenderer=new SoundscanBackdropRenderer(MenuPixels(art["sp_soundscanbg_0"]));
            scanCardRenderer=new SoundscanCardRenderer();
            StartCoroutine(new GuardedEnumerator(LoadScanMusic(),()=>true,e=>Debug.LogWarning("Soundscan music: "+e.Message)));
        }
        IEnumerator LoadScanMusic()
        {
            foreach(string name in new[]{"sysmusic_cyberpunks_login","arcade_menu_loop","arcade_menu_muffled","arcade_reward_loop"})
                using(var r=UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.Combine(Root,"Audio",name+".ogg")).AbsoluteUri,AudioType.OGGVORBIS))
                {r.timeout=30;yield return r.SendWebRequest();if(r.result==UnityWebRequest.Result.Success)scanMusic[name]=DownloadHandlerAudioClip.GetContent(r);}
        }
        void OpenSoundscan(bool resume=false)
        {
            soundscanFlow=false;shopSongFlow=false;state=ScreenState.Soundscan;
            StopPreview();music.Stop();music.pitch=1;menuAudio.Stop();scanEpoch=Now;scanRepeat.Reset();
            if(!resume)
            {
                scanReturnSong=songIndex;scanReturnChart=chartIndex;
                scanBackgroundEpoch=Now;
                scanPage=ScanPage.Maps;scanDifficulty=Mathf.Clamp(profile.soundscan.lastDifficulty,0,3);scanPath=Mathf.Clamp(profile.soundscan.lastPath,0,2);
                RefreshScanMaps();scanCursor=Math.Max(0,scanMaps.IndexOf(profile.soundscan.lastMap));scanOffset=30*scanCursor;
                scanRewards.Clear();scanNotice="";scanMapSlide=0;scanRewardShown=null;scanRewardClosing=false;
            }
        }
        void RefreshScanMaps()
        {scanMaps.Clear();scanMaps.AddRange(soundscanCatalog.order);scanMaps.Add(99);scanMaps.Add(100);scanMaps.Add(102);if(SoundscanLogic.VoidOpen(profile,soundscanCatalog))scanMaps.Add(101);}
        void ScanMessage(string value,bool good=false)
        {scanNotice=value;scanNoticeUntil=Now+3;BootSound(good?"select":"buzzer");}
        bool ScanTransaction(Func<bool> change)
        {
            string before=JsonUtility.ToJson(profile);
            try
            {
                if(!change()){profile=JsonUtility.FromJson<LocalProfile>(before);return false;}
                ProfileStore.Save(profile,profileSavePathOverride??ProfileStore.FilePath);saveWarning="";return true;
            }
            catch(Exception e)
            {profile=JsonUtility.FromJson<LocalProfile>(before);saveWarning="Could not save profile: "+e.Message;ScanMessage("Save failed; transaction cancelled.");return false;}
        }
        void OpenScanMap(int id)
        {
            bool fromMaps=scanPage==ScanPage.Maps;scanMapSlide=0;
            scanMap=id;scanRow=0;scanBoost=0;scanRepeat.Reset();scanEpoch=Now;
            if(id==99){scanPage=ScanPage.Tickets;return;}
            if(id==100){scanPage=ScanPage.Medals;return;}
            if(id==102){scanPage=ScanPage.Arcade;scanRow=0;return;}
            if(id==101){scanMap=9;OpenVoidSongs();return;}
            var map=ScanMap;
            if(!ScanTransaction(()=>
            {
                var p=ScanProgress;if(p.points>=map.maxEp)return false;
                profile.soundscan.lastMap=id;
                if(p.paths==null || p.paths.Length!=12)SoundscanLogic.GeneratePaths(catalog,profile,map,p,scanRandom);
                return true;
            })){ScanMessage(ScanProgress.points>=map.maxEp?"Map complete!":"Could not open this map.");return;}
            scanPage=ScanPage.Paths;NormalizeScanGateDifficulty();
            if(fromMaps){scanMapSlide=1;scanMapSlideOpened=Now;}
        }
        void CloseSoundscan()
        {
            scanAudio.Stop();soundscanFlow=false;songIndex=scanReturnSong;chartIndex=scanReturnChart;RebuildMenuEntries();Save();
            StartMainTransition(ScreenState.MainMenu,-1);
        }
        void UpdateSoundscan()
        {
            if(scanMapSlide!=0 && Now-scanMapSlideOpened>=.75)scanMapSlide=0;
            if(scanPage==ScanPage.Paths)NormalizeScanGateDifficulty();
            string bgm=scanPage==ScanPage.ArcadeReward?"arcade_reward_loop":scanPage==ScanPage.ArcadePaths?"arcade_menu_loop":scanPage==ScanPage.Arcade?"arcade_menu_muffled":"sysmusic_cyberpunks_login";
            if(scanMusic.TryGetValue(bgm,out var clip) && (scanAudio.clip!=clip || !scanAudio.isPlaying)){scanAudio.clip=clip;scanAudio.Play();}scanAudio.volume=profile.BgmVolume;
            if(profile.developerOptions && Down(Key.Tab) && (scanPage==ScanPage.Maps || scanPage==ScanPage.Paths))
            {DeveloperScanStep();return;}
            SyncScanRewardPopup();
            if(scanRewards.Count>0)
            {
                if(scanRewardClosing)
                {if(Now-scanRewardCloseOpened>=65/60.0){scanRewards.Dequeue();scanRewardShown=null;scanRewardClosing=false;}return;}
                if(Down(Key.Enter) || Down(Key.Space))
                {
                    BootSound("select");
                    if(scanRewards.Count>1){scanRewards.Dequeue();scanRewardShown=scanRewards.Peek();}
                    else{scanRewardClosing=true;scanRewardCloseOpened=Now;}
                }
                return;
            }
            if(scanPage==ScanPage.Confirm)
            {
                UpdatePreparedSong();RequestMenuJacket();UpdateAnimatedJacket();
                if(Down(Key.Escape)){scanPage=scanConfirmReturn;ReleaseAnimatedJacket();return;}
                if(Down(Key.UpArrow)){scanRow=SongMenuLogic.Wrap(scanRow-1,ScanConfirmOptionCount);scanRepeat.Reset();}
                if(Down(Key.DownArrow)){scanRow=SongMenuLogic.Wrap(scanRow+1,ScanConfirmOptionCount);scanRepeat.Reset();}
                int step=scanRow==2?scanRepeat.Poll(KeyboardHeld(Key.RightArrow)?1:KeyboardHeld(Key.LeftArrow)?-1:0,Now):Down(Key.LeftArrow)?-1:Down(Key.RightArrow)?1:0;if(step!=0)AdjustScanConfirm(step);
                if(Down(Key.F8))autoplay=!autoplay;
                if(Down(Key.Enter))BeginScanPlay();return;
            }
            int held=KeyboardHeld(Key.DownArrow)?1:KeyboardHeld(Key.UpArrow)?-1:0;
            int move=scanRepeat.Poll(held,Now);
            if(Mouse.current!=null && Math.Abs(Mouse.current.scroll.ReadValue().y)>.01)move=Mouse.current.scroll.ReadValue().y<0?1:-1;
            int horizontal=Down(Key.RightArrow)?1:Down(Key.LeftArrow)?-1:0;
            if(scanPage==ScanPage.Maps)
            {
                if(move!=0){scanCursor=SongMenuLogic.Wrap(scanCursor+move,scanMaps.Count);scanEpoch=Now;MenuSound("sfx_songsel_cursor");}
                scanOffset=SoundscanLogic.MapScroll(scanOffset,30*scanCursor,Time.unscaledDeltaTime);
                if(Down(Key.Escape)){CloseSoundscan();return;}
                if(Down(Key.Enter))OpenScanMap(scanMaps[scanCursor]);
                if(Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    var pos=MainMousePosition();int row=Mathf.FloorToInt((pos.y-75+(float)scanOffset)/30);
                    if(pos.x>=5 && pos.x<167 && row>=0 && row<scanMaps.Count)
                    {if(row==scanCursor)OpenScanMap(scanMaps[row]);else{scanCursor=row;scanEpoch=Now;}}
                }
            }
            else if(scanPage==ScanPage.Paths)
            {
                var gate=SoundscanLogic.Gate(ScanMap,ScanProgress);
                if(move!=0 && (gate==null || gate.difficulty<0)){MoveScanDifficulty(move,gate);scanEpoch=Now;}
                if(horizontal!=0 && gate==null)scanPath=SongMenuLogic.Wrap(scanPath+horizontal,3);
                if(Down(Key.Escape)){scanPage=ScanPage.Maps;RefreshScanMaps();scanEpoch=Now;scanMapSlide=-1;scanMapSlideOpened=Now;return;}
                if(Down(Key.LeftShift) || Down(Key.RightShift))RerollOrBypassScan();
                if(Down(Key.Enter))ConfirmScanPath();
            }
            else if(scanPage==ScanPage.Tickets || scanPage==ScanPage.Medals)
            {
                if(move!=0)scanRow=SongMenuLogic.Wrap(scanRow+move,scanPage==ScanPage.Tickets?8:4);
                if(Down(Key.Enter))
                {
                    if(ScanTransaction(()=>scanPage==ScanPage.Tickets?SoundscanLogic.BuyTickets(profile,scanRow):SoundscanLogic.Upgrade(profile,scanRow)))ScanMessage("Saved!",true);
                    else if(string.IsNullOrEmpty(saveWarning))ScanMessage("Not enough currency or upgrade is at MAX.");
                }
                if(Down(Key.Escape)){scanPage=ScanPage.Maps;RefreshScanMaps();scanEpoch=Now;}
            }
            else UpdateExtraScan(move,horizontal);
        }
        void DeveloperScanStep()
        {
            int id=scanPage==ScanPage.Maps?scanMaps[scanCursor]:scanMap;if(id>=99)return;
            var map=scanPage==ScanPage.Maps?soundscanCatalog.maps[id]:ScanMap;
            int before=SoundscanLogic.Progress(profile,id);var earned=new List<SoundscanReward>();
            if(!ScanTransaction(()=>
            {
                earned=SoundscanLogic.DeveloperAdvance(profile,map);
                var progress=SoundscanLogic.MapProgress(profile,map);
                if(progress.points<map.maxEp)SoundscanLogic.GeneratePaths(catalog,profile,map,progress,scanRandom);
                return true;
            }))return;
            scanRewards.Clear();RefreshScanMaps();RebuildMenuEntries();scanEpoch=Now;
            ScanMessage("DEV +"+(SoundscanLogic.Progress(profile,id)-before)+" EP"+(earned.Count>0?" / "+earned.Count+" rewards":""),true);
        }
        void NormalizeScanGateDifficulty()
        {
            var gate=SoundscanLogic.Gate(ScanMap,ScanProgress);if(gate==null)return;
            var song=Array.Find(catalog.songs,s=>s.id==gate.song);
            scanDifficulty=NativeLibrary.Slot(song.charts[SoundscanLogic.GateChart(song,gate.difficulty<0?scanDifficulty:gate.difficulty)]);
        }
        void MoveScanDifficulty(int move,SoundscanGate gate)
        {
            if(gate==null){scanDifficulty=SongMenuLogic.Wrap(scanDifficulty+move,4);return;}
            var song=Array.Find(catalog.songs,s=>s.id==gate.song);var slots=Array.ConvertAll(song.charts,NativeLibrary.Slot);Array.Sort(slots);
            scanDifficulty=slots[SongMenuLogic.Wrap(Array.IndexOf(slots,scanDifficulty)+move,slots.Length)];
        }
        SoundscanPath CurrentScanPath()
        {
            var gate=SoundscanLogic.Gate(ScanMap,ScanProgress);
            if(gate==null)return ScanProgress.paths[scanDifficulty*3+scanPath];
            var song=Array.Find(catalog.songs,s=>s.id==gate.song);
            int slot=gate.difficulty<0?scanDifficulty:gate.difficulty;
            int chart=SoundscanLogic.GateChart(song,slot);
            return new SoundscanPath{song=gate.song,chart=chart};
        }
        void ConfirmScanPath()
        {
            NormalizeScanGateDifficulty();
            if(ScanProgress.points>=ScanMap.maxEp){ScanMessage("Map complete!");return;}
            scanSelected=CurrentScanPath();scanRunGate=SoundscanLogic.Gate(ScanMap,ScanProgress);
            scanRunMultiplier=SoundscanLogic.Multiplier(soundscanCatalog,scanDifficulty,scanRunGate==null?scanPath:0,scanSelected.challenge);
            OpenScanConfirm(ScanPage.Paths);
        }
        void OpenScanConfirm(ScanPage from)
        {
            scanMapSlide=0;
            songIndex=Array.FindIndex(catalog.songs,s=>s.id==scanSelected.song);chartIndex=scanSelected.chart;
            scanConfirmReturn=from;scanPage=ScanPage.Confirm;scanRow=0;scanBoost=0;mirror=profile.mirrorMode;
            RequestMenuJacket();StartSongPreparation();MenuSound("sfx_songsel_select");
        }
        void AdjustScanConfirm(int step)
        {
            if(scanRow==0){profile.noteSounds=SongMenuLogic.Wrap(profile.noteSounds+step,5);PreviewNoteSound();}
            if(scanRow==1)profile.topNumberMode=SongMenuLogic.Wrap(profile.topNumberMode+step,7);
            if(scanRow==2)profile.speed=Mathf.Clamp(profile.speed+step*(KeyboardHeld(Key.LeftShift)||KeyboardHeld(Key.RightShift)?.1f:1),1,20);
            if(scanRow==3){profile.mirrorMode=!profile.mirrorMode;mirror=profile.mirrorMode;}
            if(scanRow==4 && scanConfirmReturn!=ScanPage.ArcadePaths)scanBoost=SongMenuLogic.Wrap(scanBoost+step,Math.Min(3,profile.soundscan.boostTickets)+1);
        }
        int ScanConfirmOptionCount=>scanConfirmReturn==ScanPage.ArcadePaths?4:5;
        void BeginScanPlay(){soundscanFlow=true;scanAudio.Stop();Begin();}
        void RerollOrBypassScan()
        {
            var gate=SoundscanLogic.Gate(ScanMap,ScanProgress);var rewards=new List<SoundscanReward>();
            bool ok=ScanTransaction(()=>
            {
                var p=ScanProgress;
                if(gate!=null)
                {
                    if(gate.cost<0 || profile.points<gate.cost)return false;
                    profile.points-=gate.cost;rewards=SoundscanLogic.Advance(profile,ScanMap,p,0,true);
                }
                else
                {if(profile.soundscan.rerollTickets<1)return false;profile.soundscan.rerollTickets--;SoundscanLogic.GeneratePaths(catalog,profile,ScanMap,p,scanRandom);}
                return true;
            });
            if(ok){scanEpoch=Now;foreach(var r in rewards)scanRewards.Enqueue(r);ScanMessage(gate==null?"Paths rerolled.":"Gate bypassed.",true);}else if(string.IsNullOrEmpty(saveWarning))ScanMessage(gate?.cost<0?"This gate must be cleared.":"Not enough Points or Reroll Tickets.");
        }
        bool StartSoundscanRun()
        {
            if(!soundscanFlow)return true;
            if(!ScanTransaction(()=>
            {
                if(!autoplay && profile.soundscan.boostTickets<scanBoost)return false;
                if(!autoplay)profile.soundscan.boostTickets-=scanBoost;
                profile.soundscan.lastDifficulty=scanDifficulty;profile.soundscan.lastPath=scanPath;return true;
            }))
            {soundscanFlow=false;state=ScreenState.Soundscan;scanPage=ScanPage.Confirm;ScanMessage("Could not start; check tickets and save location.");return false;}
            scanRunId=Guid.NewGuid().ToString("N");scanRunChallenge=scanSelected.challenge;scanRunBoost=scanBoost;scanRunBoostPaid=!autoplay;
            return true;
        }
        void ApplySoundscanResult()
        {
            bool arcade=scanConfirmReturn==ScanPage.ArcadePaths;
            bool review=SoundscanLogic.ReviewRun(autoplay,developerPerfectRun,Chart.noteMechanicsOnly,scanRunGate);
            scanEarnings=SoundscanLogic.Earnings(session.Score,session.Counts,lifeFailed,review,scanRunMultiplier,scanRunBoost,profile.soundscan.progressBoost,scanRunGate,arcade);
            if(review || profile.soundscan.lastResult==scanRunId)return;
            var earned=new List<SoundscanReward>();
            if(ScanTransaction(()=>
            {
                profile.soundscan.lastResult=scanRunId;
                if(arcade){CompleteArcadeSong();return true;}
                var progress=ScanProgress;
                earned=SoundscanLogic.Advance(profile,ScanMap,progress,scanEarnings.total,scanRunGate!=null && !scanEarnings.gateFailed);
                if(scanMap==9)
                {
                    if(progress.points>=ScanMap.maxEp)
                    {profile.soundscan.voidClears++;progress.points=0;progress.claimed.Clear();}
                }
                else if((!lifeFailed || SoundscanLogic.Gate(ScanMap,progress)!=null) && progress.points<ScanMap.maxEp)
                    SoundscanLogic.GeneratePaths(catalog,profile,ScanMap,progress,scanRandom);
                return true;
            }))foreach(var r in earned)scanRewards.Enqueue(r);
        }
        void ReturnSoundscan()
        {
            StopWholeIcPlayback();
            state=ScreenState.Soundscan;soundscanFlow=false;music.pitch=1;music.Stop();transitionSound.Stop();openingVisible=false;clearEffect.Reset();loadTicket++;
            scanPage=scanConfirmReturn;scanEpoch=Now;scanMapSlide=0;scanRewardShown=null;scanRewardClosing=false;
            if(scanConfirmReturn==ScanPage.ArcadePaths && ScanArcade?.rewardPending==true){scanPage=ScanPage.ArcadeReward;scanRow=0;}
            else if(scanConfirmReturn==ScanPage.ArcadePaths && ScanArcade==null)scanPage=ScanPage.Arcade;
            if(scanConfirmReturn==ScanPage.Paths && ScanProgress.points>=ScanMap.maxEp){scanPage=ScanPage.Maps;RefreshScanMaps();}
            if(scanPage==ScanPage.Paths)NormalizeScanGateDifficulty();
        }
        void SyncScanRewardPopup()
        {
            if(scanRewards.Count==0){scanRewardShown=null;scanRewardClosing=false;return;}
            if(scanRewardShown==null){scanRewardShown=scanRewards.Peek();scanRewardOpened=Now;scanRewardClosing=false;}
        }
        void DisposeSoundscan()
        {scanAudio?.Stop();foreach(var clip in scanMusic.Values)Destroy(clip);scanMusic.Clear();scanBackdropRenderer?.Dispose();scanCardRenderer?.Dispose();}
    }
}
