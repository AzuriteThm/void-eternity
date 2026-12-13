using System;
using UnityEngine;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        DecryptionGauge gauge;
        bool lifeFailed,resultsReady,resultDetails,resultAdvanced;
        int resultPreviousBest;
        readonly int[] earlyCounts=new int[5],lateCounts=new int[5];
        double timingSum,timingSquares;int timingCount;
        double resultOpened,resultLoopAt,resultLeadIn=1;
        double resultFlashAt=double.PositiveInfinity;
        bool resultExitActive,resultExitSwitched;
        double resultExitStarted;
        double failureOpened;
        long earnedPoints,earnedBattery;
        double basePoints,baseBattery;
        bool rewardsGranted;
        readonly HudBitmapFont[] resultRatingFonts=new HudBitmapFont[13];
        HudBitmapFont resultsFont,resultLabelFont;
        ResultBackdrop resultBackdrop;
        Texture2D resultBackdropTexture;
        Texture2D resultScoreTexture;
        Color32[] resultScoreArt,resultScoreUpload;
        readonly byte[] resultPixels=new byte[320*180*4];
        readonly Color32[] resultUpload=new Color32[320*180];
        long resultBackdropFrame=-1;
        void LoadResultsFonts()
        {
            resultsFont=new HudBitmapFont(System.IO.Path.Combine(Root,"Fonts"),"fnt_resultsscore");resultLabelFont=new HudBitmapFont(System.IO.Path.Combine(Root,"Fonts"),"fnt_2026results");
            for(int i=0;i<resultRatingFonts.Length;i++)resultRatingFonts[i]=new HudBitmapFont(System.IO.Path.Combine(Root,"Fonts"),"rate_"+i);
            var pattern=art["bg_eventline_0"];var noise=art["_filter_heathaze_noise_sprite_0"];
            resultBackdrop=new ResultBackdrop(MenuPixels(art["sp_v3bg_mainmenu_0"]),MenuPixels(pattern),pattern.width,pattern.height,MenuPixels(noise),noise.width,noise.height);
            resultBackdropTexture=new Texture2D(320,180,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var scoreArt=art["sp_2023res_scorewindow_0"];
            resultScoreArt=scoreArt.GetPixels32();resultScoreUpload=new Color32[resultScoreArt.Length];
            resultScoreTexture=new Texture2D(scoreArt.width,scoreArt.height,TextureFormat.RGBA32,false)
                {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        }
        void DrawResultsBackdrop()
        {
            double age=Time.unscaledTimeAsDouble-resultOpened;long frame=(long)Math.Floor(age*60);
            if(frame!=resultBackdropFrame && Event.current.type==EventType.Repaint)
            {
                resultBackdropFrame=frame;resultBackdrop.Render(age,resultPixels);
                for(int y=0;y<180;y++)for(int x=0;x<320;x++){int at=(y*320+x)*4;resultUpload[(179-y)*320+x]=new Color32(resultPixels[at],resultPixels[at+1],resultPixels[at+2],255);}
                resultBackdropTexture.SetPixels32(resultUpload);resultBackdropTexture.Apply(false);
                UpdateResultScoreBackdrop();
            }
            GUI.color=Color.white;PixelCanvas.DrawTexture(new Rect(0,0,320,180),resultBackdropTexture);
        }
        void UpdateResultScoreBackdrop()
        {
            // The native card is a 128/255-alpha black sprite. Composite its
            // bytes over the menu backdrop in the original gamma space; Unity
            // Linear alpha blending otherwise makes this card too light.
            int width=resultScoreTexture.width,height=resultScoreTexture.height;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                int at=(height-1-y)*width+x,bg=((128+y)*320+227+x)*4;
                var fg=resultScoreArt[at];int alpha=fg.a,remaining=255-alpha;
                resultScoreUpload[at]=new Color32(
                    (byte)((fg.r*alpha+resultPixels[bg]*remaining+127)/255),
                    (byte)((fg.g*alpha+resultPixels[bg+1]*remaining+127)/255),
                    (byte)((fg.b*alpha+resultPixels[bg+2]*remaining+127)/255),255);
            }
            resultScoreTexture.SetPixels32(resultScoreUpload);resultScoreTexture.Apply(false,false);
        }
        string NoteSoundName=>profile.noteSounds==4?"sfx_note_hit":"notesnd_"+profile.noteSounds;
        void PreviewNoteSound(){if(profile.noteSounds>0&&menuSounds.TryGetValue(NoteSoundName,out var clip))hitSound.PlayOneShot(clip,profile.NoteSoundVolume);}
        void RegisterResultJudgement(JudgementFeedback hit)
        {
            gauge?.Judge(hit.Judgement,(hit.Style&FeedbackStyle.Sustain)!=0);
            if(hit.Judgement!=Judgement.ACritical)(hit.Error<0?earlyCounts:lateCounts)[(int)hit.Judgement]++;
            if((hit.Kind==NoteKinds.Chip || hit.Kind==NoteKinds.TimingBumper) && hit.Judgement!=Judgement.Failed)
            {double ms=hit.Error*1000;timingCount++;timingSum+=ms;timingSquares+=ms*ms;}
        }
        void ResetResultStatistics()
        {Array.Clear(earlyCounts,0,5);Array.Clear(lateCounts,0,5);timingCount=0;timingSum=timingSquares=0;earnedPoints=earnedBattery=0;basePoints=baseBattery=0;rewardsGranted=false;}
        void ComputeLocalEarnings()
        {
            if(rewardsGranted)return;rewardsGranted=true;
            if(soundscanFlow){ApplySoundscanResult();return;}
            double length=menuMedia.TryGetValue(Song.key,out var entry)?entry.songLength:musicDuration;
            var reward=PlayRewards.Calculate(session.Score,Chart.constant,length,session.Counts,lifeFailed,profile.boostMode,autoplay && !developerPerfectRun || Chart.noteMechanicsOnly,profile.soundscan.currencyBoost);
            int multiplier=1<<Mathf.Clamp((int)profile.Option(33),0,3);
            reward=new PlayReward(reward.basePoints*multiplier,reward.baseBattery*multiplier,reward.points*multiplier,reward.battery*multiplier);
            basePoints=reward.basePoints;baseBattery=reward.baseBattery;earnedPoints=reward.points;earnedBattery=reward.battery;
            PlayRewards.Credit(profile,reward);
        }
        void OpenNativeResults()
        {
            if(resultsReady)return;resultsReady=true;resultDetails=false;resultAdvanced=false;resultOpened=Time.unscaledTimeAsDouble;resultLoopAt=double.PositiveInfinity;resultFlashAt=double.PositiveInfinity;
            if(menuSounds.TryGetValue("_2024resultsleadin",out var clip)){menuAudio.Stop();menuAudio.clip=clip;menuAudio.loop=false;menuAudio.volume=profile.BgmVolume;menuAudio.Play();resultLoopAt=resultOpened+clip.length;resultLeadIn=clip.length;}
        }
        void StartResultExit()
        {
            if(resultExitActive)return;
            resultExitActive=true;resultExitSwitched=false;resultExitStarted=Time.unscaledTimeAsDouble;
            resultLoopAt=double.PositiveInfinity;
            music.Stop();hitSound.Stop();transitionSound.Stop();menuAudio.Stop();menuAudio.loop=false;StopPreview();
            if(exitSoundClip!=null)transitionSound.PlayOneShot(exitSoundClip,profile.SoundEffectVolume);
        }
        void UpdateResultExit()
        {
            double age=Time.unscaledTimeAsDouble-resultExitStarted;
            if(!resultExitSwitched && age>=SongTransition.ResultExitSwitch)
            {resultExitSwitched=true;BackToSongs();}
            if(age>=SongTransition.ResultExitEnd)resultExitActive=false;
        }
        void DrawResultExit()
        {
            if(Event.current.type!=EventType.Repaint)return;
            double age=Time.unscaledTimeAsDouble-resultExitStarted;
            var matrix=GUI.matrix;var color=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            PixelCanvas.BeginGroup(new Rect(0,0,320,180));var groupMatrix=GUI.matrix;
            try
            {
                GUI.matrix=GuiViewport.RotateNative(groupMatrix,-45);
                float scale=(float)SongTransition.ResultExitScale(age);
                NativeSprite("sp_transition_diamond",0,160,90,scale,scale,(float)SongTransition.ResultExitAlpha(age),Color.white);
            }
            finally{GUI.matrix=groupMatrix;PixelCanvas.EndGroup();GUI.matrix=matrix;GUI.color=color;}
        }
        void UpdateNativeResults()
        {
            if(Time.unscaledTimeAsDouble>=resultLoopAt)
            {
                resultLoopAt=double.PositiveInfinity;resultFlashAt=Time.unscaledTimeAsDouble;
                if(menuSounds.TryGetValue("_2024results",out var clip)){menuAudio.clip=clip;menuAudio.loop=true;menuAudio.Play();}
                MenuSound("sfx_songsel_beginsong");
            }
            if(Down(UnityEngine.InputSystem.Key.LeftShift) || Down(UnityEngine.InputSystem.Key.RightShift))ToggleResultDetails();
            if(Down(UnityEngine.InputSystem.Key.Tab))ToggleResultAdvanced();
        }
        void ToggleResultDetails()=>resultDetails=!resultDetails;
        void ToggleResultAdvanced()=>resultAdvanced=!resultAdvanced;
        void DrawNativeResultFlash()
        {
            float alpha=(float)ResultMath.FlashAlpha(Time.unscaledTimeAsDouble-resultFlashAt);
            if(alpha<=0)return;
            var matrix=GUI.matrix;var color=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            try{Rect(0,0,320,180,new Color(1,1,1,alpha));}
            finally{GUI.matrix=matrix;GUI.color=color;}
        }
        void DrawNativeGauge()
        {
            if(gauge==null || gauge.Mode==0)return;
            NativeSprite("sp_challengegauge_outer",1,209,58);
            NativeSprite("sp_challengegauge_inner",1,211,160,1,(float)(gauge.Health/100));
            string health=Math.Ceiling(gauge.Health).ToString();
            hudFont.Draw(health,217-Mathf.Floor(hudFont.Metrics.Measure(health)/2),48,Color.white);
            NativeSprite("sp_challengegauge_types",DecryptionGauge.SourceIds[gauge.Mode],226,97);
        }
        void OpenNativeFailure()
        {
            lifeFailed=true;failureOpened=Time.unscaledTimeAsDouble;
            music.Pause();transitionSound.Pause();menuAudio.Stop();openingVisible=false;
            hitEffects.Prune(gameplayFrameTime);hudAnimation.Advance(gameplayFrameTime,session.Score,session.ExScore);
            state=ScreenState.GaugeFailed;MenuSound("sfx_failsong");
        }
        void DrawNativeFailure()
        {
            var matrix=GUI.matrix;var color=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            try
            {
                float scale=(float)SongTransition.FailureBadgeScale(Time.unscaledTimeAsDouble-failureOpened);
                NativeSprite("sp_lifedepleted",0,160,90,scale,scale);
                if(state==ScreenState.Finishing)DrawOriginalFinish(AudioSettings.dspTime-finishDsp);
                // Original Draw GUI End tints the whole frozen frame, badge included.
                GUI.color=Color.white;
                PixelCanvas.DrawSubtractiveTexture(new Rect(0,0,320,180),art["sp_lifedepleted_tint_0"]);
            }
            finally{GUI.matrix=matrix;GUI.color=color;}
        }
        void DrawNativeResults()
        {
            OpenNativeResults();var matrix=GUI.matrix;var tint=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            PixelCanvas.BeginGroup(new Rect(0,0,320,180));
            try
            {
                DrawResultsBackdrop();
                NativeSprite("sp_2023res_songwindow",ResultDifficultyFrame(),4,49);
                NativeSprite("sp_2023res_advancedwindow",0,112,128);
                NativeSprite("sp_2023res_earningwindow",soundscanFlow?2:0,227,49);
                PixelCanvas.DrawTexture(new Rect(227,128,resultScoreTexture.width,resultScoreTexture.height),resultScoreTexture);
                PixelCanvas.DrawHighResolutionTexture(new Rect(6,51,100,100),Artwork("song_"+JacketKey+"_0"));
                DrawResultProfile();
                MenuFont.Draw(SongTitle,161,22,Color.white,1);
                MenuFont.Draw(SongArtist,161,32,Color.white,1);
                DrawResultOutlined(resultLabelFont,Chart.difficulty,13,165,Color.white,Color.black,1);
                DrawResultOutlined(resultLabelFont,Chart.level,100,165,Color.white,Color.black,1,2);
                NativeSprite("sp_resultJudgementsNew",resultDetails?1:0,112,49);
                if(!resultDetails)
                {
                    int[] counts={session.Counts[0]+session.Counts[1],session.Counts[2],session.Counts[3],session.Counts[4]};
                    int[] color={8382975,9371519,16777087,8355839};
                    for(int i=0;i<4;i++)MenuFont.Draw(counts[i].ToString(),207,54+i*14,MenuColor(color[i]),1);
                    MenuFont.Draw((earlyCounts[1]+earlyCounts[2]+earlyCounts[3]).ToString(),147,110,MenuColor(15564799));
                    MenuFont.Draw((lateCounts[1]+lateCounts[2]+lateCounts[3]).ToString(),191,110,MenuColor(8368895),2);
                }
                else
                {
                    int[] counts={earlyCounts[3],earlyCounts[2],earlyCounts[1],session.Counts[0],lateCounts[1],lateCounts[2],lateCounts[3]};
                    int[] judgeColors={16777087,9371519,8382975,8372735,8382975,9371519,16777087};
                    for(int i=0;i<7;i++)MenuFont.Draw(counts[i].ToString(),209,52+i*10,MenuColor(judgeColors[i]),1);
                }
                string[] statLabels=resultAdvanced?new[]{"Rating","EX Rating","Mean","Std Dev"}:new[]{"EX Score","EX Grade","Max Combo",""};
                double mean=timingCount==0?0:timingSum/timingCount,dev=timingCount==0?0:Math.Sqrt(Math.Max(0,timingSquares/timingCount-mean*mean));
                string[] statValues=resultAdvanced?new[]{Math.Round(ResultMath.Rating(session.Score,Chart.constant,lifeFailed?0:session.AllCritical?2:session.FullCombo?1:0)*1000).ToString(),Math.Round(ResultMath.ExRating(session.TotalUnits==0?0:(double)session.ExScore/(session.TotalUnits*3),Chart.constant)*1000).ToString(),mean.ToString("F2")+"ms",dev.ToString("F2")+"ms"}:new[]{session.ExScore.ToString(),ExGrade(),session.MaxCombo.ToString(),"Extra"};
                for(int i=0;i<4;i++){MenuFont.Draw(statLabels[i],117,132+i*10,Color.white);MenuFont.Draw(statValues[i],219,132+i*10,Color.white,2);}
                if(!resultAdvanced)
                {float width=MenuFont.Metrics.Measure("TAB");Rect(115,162,width+3,11,Color.white);MenuFont.Draw("TAB",117,163,Color.black);}
                if(GUI.Button(new Rect(112,128,112,46),GUIContent.none,GUIStyle.none))ToggleResultAdvanced();
                int grade=Math.Min(12,ScoreGrade.Index(session.Score));
                int[] colors={16777215,7209215,11960319,14418175,15564799,16711858,16744406,16763263,9371519,8382975,8368895,8355839,8421504,16777215};
                int[] outlines={8421504,3604607,5980031,7209087,7749503,8323159,8339307,8348735,4685631,4158591,4151679,4145023,4802889,0};
                int[] shadows={4210752,1769535,3022655,3604543,3874623,4128811,4136757,4141599,2309919,2046271,2042943,2039615,2171169,0};
                var ink=MenuColor(colors[grade]);var outline=MenuColor(outlines[grade]);var shadow=MenuColor(shadows[grade]);
                double age=Time.unscaledTimeAsDouble-resultOpened;
                string shown=autoplay && !developerPerfectRun?"AUTO":((int)Math.Round(session.Score*(.5+.5*(1-Math.Pow(1-Math.Min(1,age/Math.Max(.01,resultLeadIn)),5))))).ToString("D6",System.Globalization.CultureInfo.InvariantCulture);
                DrawResultOutlined(resultsFont,shown,273,138,shadow,shadow,2,1);
                DrawResultOutlined(resultsFont,shown,272,137,ink,outline,2,1);
                string gradeName=session.Score==0?"E":ScoreGrade.Name(session.Score);
                DrawResultOutlined(resultsFont,gradeName,234,159,shadow,shadow,2);
                DrawResultOutlined(resultsFont,gradeName,233,158,ink,outline,2);
                DrawResultOutlined(MenuFont,"Record",312,159,shadow,shadow,1,2);DrawResultOutlined(MenuFont,"Record",311,158,ink,outline,1,2);
                DrawResultOutlined(MenuFont,resultPreviousBest.ToString(),312,168,shadow,shadow,1,2);DrawResultOutlined(MenuFont,resultPreviousBest.ToString(),311,167,ink,outline,1,2);
                if(soundscanFlow)DrawSoundscanEarnings();
                else
                {
                    NativeSprite("sp_2023res_boost",profile.boostMode==2?0:1,262,63);
                    NativeSprite("sp_2023res_boost",profile.boostMode==1?2:3,262,74);
                    MenuFont.Draw(earnedPoints.ToString(),313,63,MenuColor(7209215),2);MenuFont.Draw(earnedBattery.ToString(),313,74,MenuColor(16749568),2);
                    MenuFont.Draw(Math.Round(basePoints).ToString(),231,63,MenuColor(3604607));MenuFont.Draw(Math.Round(baseBattery).ToString(),231,74,MenuColor(8342016));
                }
                MenuFont.Draw(gauge==null?"BASIC":DecryptionGauge.Names[gauge.Mode],272,102,MenuColor(8355839),1);
                if(gauge?.Mode>0){NativeSprite("sp_2023res_earningbar",0,229,112,(float)(gauge.Health/100));MenuFont.Draw(Math.Round(gauge.Health).ToString(),306,113,MenuColor(255),1);}
            }
            finally{PixelCanvas.EndGroup();GUI.matrix=matrix;GUI.color=tint;}
        }
        static void DrawResultOutlined(HudBitmapFont font,string value,float x,float y,Color inner,Color outer,int width,int alignment=0)
        {
            // draw_text_outlined subtracts 4; draw_text_o subtracts another 1.
            y-=5;
            for(int dy=-width;dy<=width;dy+=width)for(int dx=-width;dx<=width;dx+=width)
                if(dx!=0 || dy!=0)font.Draw(value,x+dx,y+dy,outer,alignment);
            font.Draw(value,x,y,inner,alignment);
        }
        string ExGrade()
        {
            double ratio=session.TotalUnits==0?0:(double)session.ExScore/(session.TotalUnits*3);
            return ratio>=1?"MAX":ratio>=.99?"PLAT":ratio>=.98?"GOLD":ratio>=.96?"SILVER":ratio>=.93?"BRONZE":ratio>=.9?"GOOD":ratio>=.8?"OKAY":"N/A";
        }
    }
}
