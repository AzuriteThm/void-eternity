using System;
using System.Collections.Generic;
using System.IO;
using InfinityCreating.Play;
using UnityEngine;

namespace VisionStarchasers
{
    sealed class HudBitmapFont : IDisposable
    {
        public readonly BitmapFontMetrics Metrics;
        readonly Texture2D[] atlases=new Texture2D[3];
        Color32[] rasterAtlas;
        public HudBitmapFont(string root,string name)
        {
            var data=JsonUtility.FromJson<BitmapFontData>(File.ReadAllText(Path.Combine(root,name+".json")));
            Metrics=new BitmapFontMetrics(data);
            string[] suffixes={"","_title","_artist"};
            for(int i=0;i<3;i++)
            {
                string path=Path.Combine(root,i==0?data.atlas:name+suffixes[i]+".png");
                if(i>0 && !File.Exists(path))continue;
                var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!image.LoadImage(File.ReadAllBytes(path)))throw new InvalidDataException(path);
                image.filterMode=FilterMode.Point;image.wrapMode=TextureWrapMode.Clamp;atlases[i]=image;
            }
        }
        public void Draw(string value,float x,float y,Color color,int align=0,int style=0,bool visibleBounds=false)
        {
            if(string.IsNullOrEmpty(value))return;
            x=Metrics.AlignedX(value,x,align,visibleBounds);
            var texture=atlases[style]??atlases[0];int previous=-1;GUI.color=color;
            foreach(char c in value)
            {
                var g=Metrics.Glyph(c);x+=Metrics.Kerning(g,previous)*Metrics.Data.scaleX;
                if(g.width>0 && g.height>0)
                    PixelCanvas.DrawTextureWithTexCoords(new Rect(x+g.offset*Metrics.Data.scaleX,Metrics.GlyphY(g,y),
                        g.width*Metrics.Data.scaleX,g.height*Metrics.Data.scaleY),texture,
                        new Rect((float)g.x/texture.width,1f-(float)(g.y+g.height)/texture.height,(float)g.width/texture.width,(float)g.height/texture.height));
                x+=g.advance*Metrics.Data.scaleX;previous=c;
            }
            GUI.color=Color.white;
        }
        public void RasterText(Color32[] pixels,int width,int height,string value,int x,int y,int align=0,Color32? tint=null,RectInt? clip=null)
        {
            if(string.IsNullOrEmpty(value))return;
            x-=align==1?(int)Math.Floor(Metrics.Measure(value)/2):align==2?(int)Metrics.Measure(value):0;
            if(rasterAtlas==null)rasterAtlas=atlases[0].GetPixels32();var atlas=atlases[0];int previous=-1;
            foreach(char ch in value)
            {
                var g=Metrics.Glyph(ch);x+=Metrics.Kerning(g,previous);
                for(int row=0;row<g.height;row++)for(int col=0;col<g.width;col++)
                {
                    int dx=x+g.offset+col,dy=(int)Metrics.GlyphY(g,y)+row;
                    if(dx<0 || dx>=width || dy<0 || dy>=height || clip.HasValue && !clip.Value.Contains(new Vector2Int(dx,dy)))continue;
                    var ink=rasterAtlas[(atlas.height-1-g.y-row)*atlas.width+g.x+col];if(ink.a==0)continue;
                    if(tint.HasValue){var t=tint.Value;ink=new Color32((byte)((ink.r*t.r+127)/255),(byte)((ink.g*t.g+127)/255),(byte)((ink.b*t.b+127)/255),ink.a);}
                    int at=dy*width+dx;var bg=pixels[at];float a=ink.a/255f;
                    pixels[at]=new Color32((byte)Mathf.RoundToInt(bg.r+(ink.r-bg.r)*a),(byte)Mathf.RoundToInt(bg.g+(ink.g-bg.g)*a),(byte)Mathf.RoundToInt(bg.b+(ink.b-bg.b)*a),255);
                }
                x+=g.advance;previous=ch;
            }
        }
        public void Dispose(){rasterAtlas=null;foreach(var t in atlases)if(t!=null)UnityEngine.Object.Destroy(t);}
        public Texture2D GradientText(string value,Color c1,Color c2,Color c3,Color c4,int surfaceWidth=0,int surfaceHeight=0,bool centered=false,bool paddedGlyphGradient=false)
        {
            int width=surfaceWidth>0?surfaceWidth:Math.Max(1,(int)Math.Ceiling(Metrics.Measure(value))),height=surfaceHeight>0?surfaceHeight:Metrics.Data.lineHeight;
            var source=atlases[0];var result=new Texture2D(width,height,TextureFormat.RGBA32,false);
            var pixels=new Color32[width*height];float pen=centered?(width-Metrics.Measure(value))/2:0;int previous=-1;
            foreach(char ch in value)
            {
                var g=Metrics.Glyph(ch);pen+=Metrics.Kerning(g,previous)*Metrics.Data.scaleX;
                for(int row=0;row<g.height;row++)for(int col=0;col<g.width;col++)
                {
                    int x=(int)(pen+g.offset+col),y=(int)Metrics.GlyphY(g,0)+row;
                    if(x<0 || y<0 || x>=width || y>=height)continue;
                    Color texel=source.GetPixel(g.x+col,source.height-1-g.y-row);
                    float u=(float)x/Math.Max(1,width-1),v=paddedGlyphGradient?(y+1.5f)/(Metrics.Data.lineHeight+2):(float)y/Math.Max(1,height-1);
                    Color tint=Color.Lerp(Color.Lerp(c1,c2,u),Color.Lerp(c4,c3,u),v);
                    pixels[(height-1-y)*width+x]=new Color(texel.r*tint.r,texel.g*tint.g,texel.b*tint.b,texel.a);
                }
                pen+=g.advance*Metrics.Data.scaleX;previous=ch;
            }
            result.SetPixels32(pixels);result.Apply();result.filterMode=FilterMode.Point;result.wrapMode=TextureWrapMode.Clamp;
            return result;
        }
    }

    public sealed partial class PhaseOneGame
    {
        readonly Dictionary<string,SpriteGeometry> gameplaySprites=new Dictionary<string,SpriteGeometry>();
        readonly Dictionary<string,Texture2D[]> gameplayFrames=new Dictionary<string,Texture2D[]>();
        HudBitmapFont hudFont,scoreFont,comboFont;
        LiveNote[] gameplayNotes;
        HudAnimationState hudAnimation;
        int pauseIndex;
        void LoadGameplayArt()
        {
            var data=JsonUtility.FromJson<SpriteGeometryCatalog>(File.ReadAllText(Path.Combine(Root,"Art","sprites.json")));
            foreach(var sprite in data.sprites)
            {
                if(sprite.name.StartsWith("song_",StringComparison.Ordinal))continue;
                gameplaySprites[sprite.name]=sprite;
                if(sprite.name.StartsWith("sp_cs_",StringComparison.Ordinal) || sprite.name=="sp_tori")continue;
                var frames=new Texture2D[sprite.frames];
                for(int i=0;i<frames.Length;i++)frames[i]=art[sprite.name+"_"+i];
                gameplayFrames[sprite.name]=frames;
            }
            string folder=Path.Combine(Root,"Fonts");
            if(hudFont==null)hudFont=new HudBitmapFont(folder,"fnt_monacovs");scoreFont=new HudBitmapFont(folder,"fnt_credits");comboFont=new HudBitmapFont(folder,"combo");
            transitionFont=new HudBitmapFont(folder,"fnt_phosphor");
        }
        void DisposeGameplayArt(){hudFont?.Dispose();scoreFont?.Dispose();comboFont?.Dispose();transitionFont?.Dispose();}
        void NativeSprite(string name,int frame,float x,float y,float sx=1,float sy=1,float alpha=1,Color? tint=null,bool highResolution=false)
        {
            if(alpha<=0 || sx<=0 || sy<=0)return;
            var info=gameplaySprites[name];var image=gameplayFrames[name][frame];
            var ink=tint??Color.white;GUI.color=new Color(ink.r,ink.g,ink.b,alpha*noteOpacity);
            var bounds=new Rect(x-info.originX*sx,y-info.originY*sy,info.width*sx,info.height*sy);
            if(highResolution)PixelCanvas.DrawHighResolutionTexture(bounds,image);
            else PixelCanvas.DrawTexture(bounds,image,ScaleMode.StretchToFill);
            GUI.color=Color.white;
        }
        void DrawOriginalGameplay()
        {
            if(Event.current.type!=EventType.Repaint)return;
            double time=gameplayFrameTime;
            double visualTime=GameplayLayout.VisualTime(time,profile.visualOffsetMs);
            if(icScene!=null){icScene.Density=profile.backgroundParticles;icScene.BackgroundGlow=profile.gameplayGlow;}
            SampleIcMotion(visualTime);
            // Complete offscreen work before entering the native GUI clip group.
            int ambientDensity=profile.backgroundParticles;
            if(icTimeline?.ObjectName=="obj_stargazers_gimmick" && ModRead.At(icMods,icTimeline,"uialpha",visualTime*1000,1)<=0)ambientDensity=0;
            var background=nativeBackground.Render(time,ambientDensity,profile.gameplayGlow);
            background=icScene?.Background(background,visualTime*1000,icMods,icDistortBackground,icJacketGlow)??background;
            var outer=GUI.matrix;var color=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            PixelCanvas.BeginGroup(new Rect(0,0,320,180));
            try
            {
                // The default stage and its lane mask retain original dimensions.
                Rect(0,0,320,180,Color.black);
                PixelCanvas.DrawTexture(new Rect(0,0,320,180),background,ScaleMode.StretchToFill);
                if(icScene==null || !icScene.BackgroundComposed)DrawIcLayer(int.MinValue,-200);
                NativeSprite("sp_laneOverlay",0,0,0,alpha:Mathf.Clamp01((float)ModRead.At(icMods,icTimeline,"bgalph",visualTime*1000,1)));
                // Original renderer traverses logical lanes 0..6; all Bumpers are
                // therefore drawn after every chip/hold lane, regardless of time.
                // Pressed ribbons are a separate original layer (depth 150),
                // below the hold mask (100) and all pending notes (-350).
                foreach(var n in gameplayNotes)
                    if(n.Data.kind==NoteKinds.Hold && n.State==NoteState.Holding)DrawNativeNote(n,visualTime);
                DrawIcLayer(-200,0);
                if(icTimeline?.ObjectName=="obj_stargazers_gimmick")NativeSprite("sp_holdnote_overlay_stargazers",0,0,0,alpha:Mathf.Clamp01((float)ModRead.At(icMods,icTimeline,"holdoverlayalpha",visualTime*1000,1)));
                NativeSprite("sp_holdnote_overlay",0,0,0,alpha:Mathf.Clamp01((float)ModRead.At(icMods,icTimeline,"holdoverlayalpha",visualTime*1000,1)));
                DrawNativeStageLines(visualTime*1000);
                DrawIcLayer(0,350);
                foreach(var n in gameplayNotes)
                    if(n.State!=NoteState.Complete && !(n.Data.kind==NoteKinds.Hold && n.State==NoteState.Holding))DrawNativeNote(n,visualTime);
                // Original note renderer depth -350, press indicator depth -360.
                // Keep the beam's native gradient, bottom anchor and left/right frames.
                for(int lane=0;lane<4;lane++)
                    NativeSprite("sp_pressindicator_iidxstyle",lane>=2?1:0,
                        GameplayLayout.X(NoteKinds.Chip,lane),GameplayLayout.JudgeY,
                        laneFeedback.Width(lane,time),laneFeedback.Height(lane,time),OriginalLaneFeedback.DrawAlpha(profile.laneBeamOpacity));
                DrawNativeHitFeedback(time);
                DrawIcLayer(350,1000);
                int hudStart=PixelCanvas.RecordedQuads.Count;
                NativeSprite("sp_gameplayoverlay2024",0,0,0);
                NativeSprite("sp_2024cc_score",0,259,2);
                NativeSprite("sp_2024cc_score",2,259,18);
                scoreFont.Draw(Math.Round(hudAnimation.Score).ToString(),290,1,Color.white,1);
                hudFont.Draw(Math.Round(hudAnimation.Ex).ToString(),295,19,Color.white,1);
                hudFont.Draw("ESC",38,4,Color.white);DrawNativeGauge();
                // This renderer uses cc's show_overlays layout: badges beside
                // the lanes, rather than the alternate row below the score box.
                int indicatorX=209;
                if(profile.showFcAcIndicator && session.Counts[4]==0)
                {
                    NativeSprite("sp_fc_indicator",0,209,2);indicatorX=227;
                    if(session.Counts[2]+session.Counts[3]==0)
                    {NativeSprite("sp_fc_indicator",1,218,2);}
                }
                DrawNativeTrackFooter();
                if(profile.showJudgementCounts)DrawJudgementCounts();
                if(icTimeline?.ObjectName=="obj_stargazers_gimmick")PixelCanvas.FadeRecordedRange(hudStart,(float)ModRead.At(icMods,icTimeline,"uialpha",visualTime*1000,1));
                if(mirror)hudFont.Draw("MIRROR",3,18,Pink);
                // The celebration is world drawing above cc's HUD. Combo,
                // judgement and early/late use Draw GUI in the original.
                DrawNativeClearEffect(time);
                DrawIcLayer(1000,int.MaxValue);
                if(autoplay)NativeSprite("sp_fc_indicator",2,indicatorX,2);
                if(!icStage.comboInGui)DrawIcCombo(visualTime);
                if(!icStage.judgementInGui)DrawNativeJudgement(time);
                if(!icStage.earlyLateInGui && profile.earlyLateMode>0)DrawEarlyLate(time);
                ComposeIcScene(background);
                if(icStage.comboInGui)DrawIcCombo(visualTime);
                if(icStage.judgementInGui)DrawNativeJudgement(time);
                if(icStage.earlyLateInGui && profile.earlyLateMode>0)DrawEarlyLate(time);
                DrawIcMessages(visualTime);
                DrawNativeClearFlash(time);
            }
            finally {PixelCanvas.EndGroup();GUI.matrix=outer;GUI.color=color;}
            icScene?.DrawFixed(GameplayLayout.VisualTime(time,profile.visualOffsetMs)*1000,icMods);
        }
        void DrawNativeJudgement(double time)
        {
            if(profile.judgementStyle<=0 || !hudAnimation.HasJudgement)return;
            if(ModRead.At(icMods,icTimeline,"hide_combo",time*1000,0)!=0
                || icTimeline?.ObjectName=="obj_stopmotion_gimmick" && ModRead.At(icMods,icTimeline,"sm_cyclecount",time*1000,0)!=0)return;
            float alpha=IcHudAlpha(time);
            if(profile.judgementStyle==1)
            {float scale=(float)hudAnimation.JudgementScale(time);NativeSprite("sp_judgements_2",(int)hudAnimation.Judgement+1,160,24,scale,scale,alpha);}
            else NativeSprite("sp_judgements",(int)hudAnimation.Judgement+1,160,(float)hudAnimation.JudgementY(time),alpha:alpha);
        }
        void DrawNativeTrackFooter()
        {
            hudFont.Draw(SongTitle,3,168,Color.white,0,1);
            float nameWidth=hudFont.Metrics.Measure(SongTitle+" ");hudFont.Draw("/",3+nameWidth,168,Color.white);
            hudFont.Draw(SongArtist,3+hudFont.Metrics.Measure(SongTitle+" / "),168,Color.white,0,2);
            int diff=Chart.difficulty=="OPENING"?0:Chart.difficulty=="MIDDLE"?1:Chart.difficulty=="FINALE"?2:Chart.difficulty=="BACKSTAGE"?5:3;
            NativeSprite("sp_newdifficultyindicator",diff,274,167);
            NativeSprite("sp_newdifficultylevel",0,278,171,1,1,.3f,Color.black);NativeSprite("sp_newdifficultylevel",0,277,170);
            int level;if(!int.TryParse(Chart.level.TrimEnd('+'),out level))level=0;
            if(Chart.level.EndsWith("+"))level=level>=9&&level<=17?19+level-9:level;
            level=Mathf.Clamp(level,0,27);
            NativeSprite("sp_newdifficultynumbers",level,301,170,1,1,.3f,Color.black);NativeSprite("sp_newdifficultynumbers",level,300,169);
        }
        void DrawNativeNote(LiveNote n,double visualTime)
        {
            int lane=GameplayLayout.LogicalLane(n.Data);var matrix=GUI.matrix;
            noteOpacity=Mathf.Clamp01((float)icMotion.Alpha(lane));
            try
            {
                float field=(float)icMotion.FieldRotationFor(lane,0);
                if(field!=0)GUIUtility.RotateAroundPivot(field,new Vector2(160,144));
                double distance=n.Data.time*1000-icMotion.ScrollTimeMs;
                if(icMotion.NoteRotation!=0)GUIUtility.RotateAroundPivot(-(float)icMotion.NoteRotation,
                    new Vector2(GameplayLayout.X(n.Data.kind,n.Data.lane)+(float)icMotion.X(distance,lane),(float)(icMotion.Y(distance,lane)-4)));
                DrawNativeNoteGeometry(n,visualTime);
            }
            finally{noteOpacity=1;GUI.matrix=matrix;}
        }
        void DrawNativeNoteGeometry(LiveNote n,double visualTime)
        {
            int lane=GameplayLayout.LogicalLane(n.Data);
            int noteSkin=icNoteSkins.SkinForNote(n.Data.time,n.State==NoteState.Holding);
            double distance=n.Data.time*1000-icMotion.ScrollTimeMs;
            float x=GameplayLayout.X(n.Data.kind,n.Data.lane)+(float)icMotion.X(distance,lane);
            float y=(float)(icMotion.Y(distance,lane)-4);
            int side=n.Data.lane>=2?1:0;
            if(n.Data.kind==NoteKinds.Hold)
            {
                float tail=(float)(icMotion.Y(n.Data.end*1000-icMotion.ScrollTimeMs,lane)+2);
                float head=n.State==NoteState.Holding?Mathf.Min(140,y):y;
                if(n.State==NoteState.Holding)tail=Mathf.Min(140,tail);
                if(tail>head){float swap=head;head=tail;tail=swap;}
                if(head<-50 || tail>230)return;
                float alpha=GameplayLayout.HoldAlpha(n);
                float bodyHeight=Mathf.Max(0,head-tail-(n.State==NoteState.Pending?7:0));
                DrawIcNote("sp_note_hold_normal",InfinityCreating.View.NoteSkinView.Part.Body,side,x,tail+4,1,bodyHeight,alpha,noteSkin);
                if(n.State==NoteState.Pending)DrawIcNote("sp_note_chip_normal",InfinityCreating.View.NoteSkinView.Part.Head,side,x,head,skinId:noteSkin);
                DrawIcNote("sp_note_chip_normal",InfinityCreating.View.NoteSkinView.Part.Tail,side,x,tail,1,1,alpha,noteSkin);
            }
            else if(y>=-50 && y<=230)
            {
                string name=n.Data.kind==NoteKinds.Bumper?"sp_note_bumper_normal"
                    :n.Data.kind==NoteKinds.TimingBumper?"sp_note_bumper_timing_normal"
                    :n.Data.kind==NoteKinds.BumperMine?"sp_note_bumper_mine_normal"
                    :n.Data.kind==NoteKinds.Mine?"sp_note_chip_mine_normal":"sp_note_chip_normal";
                var part=n.Data.kind==NoteKinds.Bumper?InfinityCreating.View.NoteSkinView.Part.Bumper
                    :n.Data.kind==NoteKinds.TimingBumper?InfinityCreating.View.NoteSkinView.Part.Timing
                    :n.Data.kind==NoteKinds.BumperMine?InfinityCreating.View.NoteSkinView.Part.BumperMine
                    :n.Data.kind==NoteKinds.Mine?InfinityCreating.View.NoteSkinView.Part.Mine:InfinityCreating.View.NoteSkinView.Part.Chip;
                DrawIcNote(name,part,NoteKinds.IsBumper(n.Data.kind)?n.Data.lane:side,x,y,skinId:noteSkin);
            }
        }

        void DrawNativeHitFeedback(double now)
        {
            foreach(var f in hitEffects.Indicators)
            {
                if(now<f.Born)continue;
                float alpha=(float)f.Alpha(now);if(alpha<=0)continue;
                float x=GameplayLayout.X(f.Kind,f.Lane),dx=(float)f.HalfWidth(now),dy=(float)f.HalfHeight(now);
                if(dx<1 || dy<1)continue;
                Color color=JudgementColor(f.Judgement,alpha);
                Rect(x-dx,144-dy,dx*2,1,color);Rect(x-dx,144+dy,dx*2,1,color);
                Rect(x-dx,145-dy,1,dy*2-1,color);Rect(x+dx-1,145-dy,1,dy*2-1,color);
            }
            var matrix=GUI.matrix;
            for(int pass=0;pass<2;pass++)foreach(var p in hitEffects.Particles)
            {
                if(p.Diamond!=(pass==1) || now<p.Born)continue;
                float alpha=(float)p.Alpha(now),size=(float)p.Scale(now);if(alpha<=0||size<=0)continue;
                float x=GameplayLayout.X(p.Kind,p.Lane)+(float)p.PositionX(now),y=144+(float)p.PositionY(now);
                var texture=(p.Diamond?diamondParticleArt:squareParticleArt)[p.Frame];
                if(!p.Diamond)
                {
                    GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,45),Vector3.one);
                    GUI.color=new Color(1,1,1,alpha);
                    PixelCanvas.DrawTexture(new Rect(-2*size,-2*size,4*size,4*size),texture);
                }
                else
                {
                    GUI.matrix=matrix;GUI.color=JudgementColor(p.Judgement,alpha);
                    PixelCanvas.DrawTexture(new Rect(x-4,y-4,9,9),texture);
                }
                GUI.matrix=matrix;GUI.color=Color.white;
            }
        }
        void DrawOriginalPause()
        {
            var outer=GUI.matrix;var color=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            try
            {
                double elapsed=Time.unscaledTimeAsDouble-(pauseClosing?pauseClosingTime:pauseOpenedTime);
                float bar=(float)HudAnimationState.PauseBar(elapsed,pauseClosing),menu=(float)HudAnimationState.PauseMenu(elapsed,pauseClosing);
                Rect(0,0,320,180,new Color(0,0,0,.65f*bar));
                NativeSprite("sp_2024pause_bar",0,160,89,bar);
                NativeSprite("sp_2024pause_menu",0,160,89,1,menu);
                NativeSprite("sp_2024pause_cursor",0,88+48*pauseIndex,89,1,menu);
                for(int i=0;i<3;i++)if(!pauseClosing && menu>.1f && GUI.Button(new Rect(88+48*i,77,47,25),GUIContent.none,GUIStyle.none))
                {pauseIndex=i;ActivatePauseSelection();}
            }
            finally {GUI.matrix=outer;GUI.color=color;}
        }
        void ActivatePauseSelection(){if(pauseClosing)return;if(pauseIndex==0)Resume();else if(pauseIndex==1){if(soundscanFlow && (scanRunBoost>0 || scanConfirmReturn==ScanPage.ArcadePaths))return;Begin();}else BackToSongs();}
        static Color FromBgr(uint bgr,float alpha=1) => new Color((bgr&255)/255f,((bgr>>8)&255)/255f,((bgr>>16)&255)/255f,alpha);
        void DrawEarlyLate(double now)
        {
            if(ModRead.At(icMods,icTimeline,"hide_combo",now*1000,0)!=0)return;
            float alpha=(float)hudAnimation.EarlyLateAlpha(now);if(alpha<=0)return;
            bool early=hudAnimation.EarlyLateError<0;
            string value=(early?"-":"+")+Math.Floor(Math.Abs(hudAnimation.EarlyLateError)*1000+1e-7).ToString()+" ms";
            Color shadow=FromBgr(early?4325529u:21657u,alpha),color=FromBgr(early?7209215u:36095u,alpha);
            hudFont.Draw(value,161,155,shadow,1);hudFont.Draw(value,160,156,shadow,1);hudFont.Draw(value,161,156,shadow,1);
            hudFont.Draw(value,160,155,color,1);
        }
        void DrawJudgementCounts()
        {
            Rect(0,115,100,48,new Color(0,0,0,.5f));
            string[] names={"A-CRIT","CRIT","GREAT","GOOD","FAILED"};
            uint[] colors={39423,65535,65280,16776960,255};
            for(int i=0;i<5;i++)
            {
                float y=118+i*9;hudFont.Draw(names[i],5,y,FromBgr(colors[i]));
                if(session.Counts[i]>0)hudFont.Draw(session.Counts[i].ToString(),88,y,Color.white,1);
            }
        }
        bool backgroundOptions;
        void DrawBackgroundOptions()
        {
            string[] names={"NONE","HIGH (DEFAULT)","MODERATE","MINIMAL"};
            if(Button(75,130,1100,58,"GAMEPLAY GLOW: "+(profile.gameplayGlow?"ON":"OFF")))profile.gameplayGlow=!profile.gameplayGlow;
            if(Button(75,220,1100,58,"BACKGROUND PARTICLES: "+names[profile.backgroundParticles]))profile.backgroundParticles=(profile.backgroundParticles+1)%4;
            Label(75,305,1100,70,"Glow adds soft light around the background particles.\nBackground particles are independent of judgement hit effects.",23,Color.gray);
            if(nativeBackground!=null && !nativeBackground.GlowAvailable)Label(75,400,1100,60,nativeBackground.Status,22,Pink);
            if(Button(75,610,300,50,"SAVE AND RETURN")){Save();bindLane=-1;state=optionsReturn;}
        }

        void DrawDisplayOptions()
        {
            if(Button(75,77,300,28,backgroundOptions?"< HUD DISPLAY":"BACKGROUND >"))backgroundOptions=!backgroundOptions;
            if(backgroundOptions){DrawBackgroundOptions();return;}
            string[] styles={"OFF","LARGE / SCALE PULSE","COMPACT / VERTICAL PULSE"};
            string[] early={"OFF","OUTSIDE A-CRITICAL (35 ms)","OUTSIDE CRITICAL (70 ms)"};
            if(Button(75,110,1100,48,"JUDGEMENT DISPLAY: "+styles[profile.judgementStyle]))profile.judgementStyle=(profile.judgementStyle+1)%3;
            if(Button(75,172,1100,48,"TOP NUMBER DISPLAY: "+TopNumberDisplay.Labels[profile.topNumberMode]))
            {profile.topNumberMode=(profile.topNumberMode+1)%7;profile.showCombo=profile.topNumberMode!=0;}
            if(Button(75,234,1100,48,"EARLY / LATE: "+early[profile.earlyLateMode]))profile.earlyLateMode=(profile.earlyLateMode+1)%3;
            if(Button(75,296,535,48,"JUDGEMENT COUNTS: "+(profile.showJudgementCounts?"ON":"OFF")))profile.showJudgementCounts=!profile.showJudgementCounts;
            if(Button(635,296,540,48,"FC / AC INDICATORS: "+(profile.showFcAcIndicator?"ON":"OFF")))profile.showFcAcIndicator=!profile.showFcAcIndicator;
            Label(75,355,1100,35,"LANE BEAM OPACITY  "+Mathf.RoundToInt(profile.laneBeamOpacity*100)+"%",22,Color.white);
            profile.laneBeamOpacity=PixelCanvas.HorizontalSlider(new Rect(75,402,1100,24),profile.laneBeamOpacity,0,1);
            Label(75,440,1100,35,"VISUAL OFFSET  "+profile.visualOffsetMs.ToString("F0")+" ms",22,Color.white);
            profile.visualOffsetMs=Mathf.Round(PixelCanvas.HorizontalSlider(new Rect(75,487,1100,24),profile.visualOffsetMs,-300,300));
            Label(75,530,1100,42,"Positive visual offset moves notes upward. Judgement timing and hit feedback stay fixed.",18,Color.gray);
            if(Button(75,610,300,50,"SAVE AND RETURN")){Save();bindLane=-1;state=optionsReturn;}
        }
    }
}
