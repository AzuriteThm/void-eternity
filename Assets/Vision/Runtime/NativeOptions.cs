using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        SystemOptionCatalog systemOptionCatalog;
        OptionsBackdropRenderer optionsBackdrop;
        HudBitmapFont alternateMenuFont;
        bool optionsActive;
        int optionsTab,optionsCursor;
        double optionsEpoch,optionsMoveEpoch,optionsFromY=38,optionsBaseY=38;
        string optionsPanel="",optionsNotice="";
        readonly HeldRepeat optionsRepeat=new HeldRepeat();
        static readonly Vector2Int[] NativeResolutions={new Vector2Int(320,180),new Vector2Int(640,360),new Vector2Int(960,540),new Vector2Int(1280,720),new Vector2Int(1600,900),new Vector2Int(1920,1080),new Vector2Int(2560,1440),new Vector2Int(3840,2160)};
        static readonly int[] NativeFrameRates={30,60,75,90,120,144,165,240,500,1000};
        int[] OptionRows=>systemOptionCatalog.categories[optionsTab].options;
        SystemOptionDefinition SelectedOption=>systemOptionCatalog.options[OptionRows[optionsCursor]];
        void LoadNativeOptions()
        {
            systemOptionCatalog=JsonUtility.FromJson<SystemOptionCatalog>(File.ReadAllText(Path.Combine(Root,"options.json")));
            bool migrated=systemOptionCatalog.Initialize(profile);
            alternateMenuFont=new HudBitmapFont(Path.Combine(Root,"Fonts"),"fnt_phosphor_2a");
            optionsBackdrop=new OptionsBackdropRenderer(art["bg_eventline_0"],art["_filter_underwater_noise_sprite_0"]);
            if(!migrated)ApplyDisplayOptions();
            ApplyNativeOptions();
        }
        void ApplyDisplayOptions()
        {
            if(Application.isEditor)return;
            var resolution=NativeResolutions[Mathf.Clamp((int)profile.Option(0,3),0,NativeResolutions.Length-1)];
            Screen.SetResolution(resolution.x,resolution.y,profile.Option(1)!=0?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
        }
        void ApplyNativeOptions()
        {
            QualitySettings.vSyncCount=(int)profile.Option(52);
            Application.targetFrameRate=NativeFrameRates[Mathf.Clamp((int)profile.Option(2,4),0,NativeFrameRates.Length-1)];
            mirror=profile.mirrorMode;autoplay=profile.Option(31)!=0;music.volume=profile.volume;
            Cursor.visible=!(profile.Option(56,1)!=0&&(state==ScreenState.Playing||state==ScreenState.Intro));
        }
        void SetOption(int id,double value)
        {
            SystemOptionCatalog.Write(profile,id,value);
            if(id==0||id==1)ApplyDisplayOptions();
            ApplyNativeOptions();
            if(id==18||id==19)PreviewNoteSound();
            Save();
        }
        void MoveOption(int delta,bool wrap=true)
        {
            optionsFromY=optionsBaseY;
            optionsCursor=wrap?SongMenuLogic.Wrap(optionsCursor+delta,OptionRows.Length):Mathf.Clamp(optionsCursor+delta,0,OptionRows.Length-1);
            optionsMoveEpoch=Now;optionsNotice="";MenuSound("sfx_songsel_cursorOLD");
        }
        void ChangeOptionTab(int delta)
        {optionsTab=SongMenuLogic.Wrap(optionsTab+delta,systemOptionCatalog.categories.Length);optionsCursor=0;optionsFromY=optionsBaseY;optionsMoveEpoch=Now;optionsNotice="";MenuSound("sfx_songsel_selectOLD");}
        void AdjustOption(int direction)
        {
            var option=SelectedOption;double value=SystemOptionCatalog.Read(profile,option.id);
            if(option.type==0)value=SongMenuLogic.Wrap((int)value+direction,option.values.Length);
            else if(option.type==1)
            {
                bool fine=KeyboardHeld(Key.LeftShift)||KeyboardHeld(Key.RightShift);
                value+=direction*(option.id==54&&value<35?1:option.increments[fine?0:1]);
                value=Math.Round(value,option.decimals,MidpointRounding.AwayFromZero);
                if(option.range!=null)value=Math.Max(option.range[0],Math.Min(option.range[1],value));
            }
            else return;
            if(option.id==28){optionsNotice="Discord Rich Presence requires a Discord integration; it is unavailable in this build.";return;}
            if(option.id==57&&value==1){optionsNotice="The GameMaker audio engine is unavailable in this Unity build. Custom audio remains active.";return;}
            SetOption(option.id,value);MenuSound("notesnd_3");
        }
        bool UpdateNativeOptions()
        {
            if(state!=ScreenState.Options){optionsActive=false;return false;}
            if(mainTransition)return false;
            if(!optionsActive)
            {
                optionsActive=true;optionsEpoch=Now;optionsPanel="";optionsNotice="";bindLane=-1;
                profile.systemOptions[31]=autoplay?1:0;
                optionsFromY=optionsBaseY=38-optionsCursor*23;optionsMoveEpoch=Now;
                StopPreview();PlayBootMusic("sysmusic_green_menu");
            }
            ApplyNativeOptions();
            if(RawDown(Key.F11)){SetOption(1,profile.Option(1)==0?1:0);return true;}
            double progress=Math.Min(1,(Now-optionsMoveEpoch)/(40.0/60));
            optionsBaseY=Mathf.Lerp((float)optionsFromY,38-optionsCursor*23,EaseOutQuint(progress));
            if(optionsPanel.Length>0){UpdateOptionsPanel();return true;}
            if(Down(Key.Escape)){CloseNativeOptions();return true;}
            if(RawDown(Key.W)||RawDown(Key.PageUp)){ChangeOptionTab(-1);return true;}
            if(RawDown(Key.E)||RawDown(Key.PageDown)||RawDown(Key.Tab)){ChangeOptionTab(KeyboardHeld(Key.LeftShift)?-1:1);return true;}
            if(Down(Key.UpArrow))MoveOption(-1);
            if(Down(Key.DownArrow))MoveOption(1);
            int step=optionsRepeat.Poll(KeyboardHeld(Key.RightArrow)?1:KeyboardHeld(Key.LeftArrow)?-1:0,Now);
            if(step!=0)AdjustOption(step);
            if(Down(Key.Enter)){if(SelectedOption.type>=2)OpenOptionAction(SelectedOption.id);else AdjustOption(1);return true;}
            var mouse=Mouse.current;
            if(mouse!=null)
            {
                Vector2 p=MainMousePosition();float wheel=mouse.scroll.ReadValue().y;
                if(Math.Abs(wheel)>.1f)MoveOption(wheel>0?-1:1,false);
                bool click=mouse.leftButton.wasPressedThisFrame,right=mouse.rightButton.wasPressedThisFrame;
                if(click&&new Rect(48,20,12,13).Contains(p)){ChangeOptionTab(-1);return true;}
                if(click&&new Rect(259,20,12,13).Contains(p)){ChangeOptionTab(1);return true;}
                if((click||right)&&new Rect(62,40,195,99).Contains(p))
                {
                    if(new Rect(62,78,195,23).Contains(p))
                    {if(SelectedOption.type>=2)OpenOptionAction(SelectedOption.id);else AdjustOption(right||p.x<94?-1:1);}
                    else
                    {int row=Mathf.Clamp(Mathf.FloorToInt((p.y-40-(float)optionsBaseY)/23),0,OptionRows.Length-1);MoveOption(row-optionsCursor);}
                }
            }
            return true;
        }
        void CloseNativeOptions()
        {Save();optionsActive=false;optionsPanel="";bindLane=-1;if(optionsReturn==ScreenState.MainMenu)OpenMainMenu();else{bootAudio.Stop();state=optionsReturn;}}
        string OptionValue(SystemOptionDefinition option)
        {
            double value=SystemOptionCatalog.Read(profile,option.id);
            if(option.id==28)return "Unavailable";
            if(option.type>=2)return "Press "+KeyLabel(profile.menuConfirm);
            if(option.id==54&&value<35)return "Off";
            if(option.type==0)return option.values[Mathf.Clamp((int)value,0,option.values.Length-1)];
            return value.ToString("F"+option.decimals,CultureInfo.InvariantCulture);
        }
        static string KeyLabel(string key)=>key=="LeftShift"?"LShift":key=="RightShift"?"RShift":key=="Escape"?"Esc":key=="NumpadEnter"?"Num Enter":key;
        string OptionDescription()
        {
            if(optionsNotice.Length>0)return optionsNotice;
            string description=SelectedOption.description??"";
            if(SelectedOption.id==14)description=string.Format(description,KeyLabel(profile.restartKey));
            return description;
        }
        void OptionText(string value,float x,float y,Color color,int align=0)
        {
            // GM rounds centered odd-width text to the next native pixel.
            if(align==1)x-=Mathf.Floor(MenuFont.Metrics.Measure(value)/2);
            else if(align==2)x-=MenuFont.Metrics.Measure(value);
            MenuFont.Draw(value,x,y,color);
        }
        void DrawOptionTabButton(float x,string key)
        {
            Rect(x,22,10,11,Color.white);
            OptionText(key,x+2,23,Color.black);
        }
        void DrawOptionsFrame()
        {
            // Inset only the left edge by one native pixel. Keep the right edge,
            // text and controls fixed; omit one empty column beside that edge.
            var frame=art["sp_options2025_0"];
            GUI.color=Color.white;
            PixelCanvas.DrawTextureWithTexCoords(new Rect(60,20,2,200),frame,new Rect(0,0,2f/200,1));
            PixelCanvas.DrawTextureWithTexCoords(new Rect(62,20,197,200),frame,new Rect(3f/200,0,197f/200,1));
        }
        void DrawNativeOptions()=>NativeBootDraw(()=>
        {
            GUI.color=Color.white;PixelCanvas.DrawTexture(new Rect(0,0,320,180),optionsBackdrop.Render(Now-optionsEpoch));
            if(optionsPanel.Length>0){DrawOptionsPanel();return;}
            DrawOptionsFrame();
            OptionText(systemOptionCatalog.categories[optionsTab].title,159,23,Color.white,1);
            DrawOptionTabButton(49,"W");DrawOptionTabButton(260,"E");
            ShopWrap(OptionDescription(),64,148,192,Color.white,10);
            PixelCanvas.BeginGroup(new Rect(62,40,195,99));
            try
            {
                GUI.color=Color.white;PixelCanvas.DrawTextureWithTexCoords(new Rect(0,0,195,99),art["sp_options2025_bg1_0"],new Rect(1f/196,0,195f/196,1));
                for(int row=0;row<OptionRows.Length;row++)
                {
                    float y=(float)Math.Round(optionsBaseY)+row*23;
                    if(y+23<0||y>99)continue;
                    var option=systemOptionCatalog.options[OptionRows[row]];
                    OptionText(option.name,97,y+2,Color.white,1);
                    OptionText(OptionValue(option),97,y+12,Color.white,1);
                }
            }
            finally{PixelCanvas.EndGroup();}
            // Original third camera, cropped by the same one-pixel left inset.
            PixelCanvas.BeginGroup(new Rect(62,78,195,23));
            try
            {
                GUI.color=Color.white;PixelCanvas.DrawTextureWithTexCoords(new Rect(0,0,195,23),art["sp_options2025_bg2_0"],new Rect(1f/196,1-61f/99,195f/196,23f/99));
                for(int row=0;row<OptionRows.Length;row++)
                {
                    float y=(float)Math.Round(optionsBaseY)+row*23-38;if(y+23<0||y>23)continue;
                    var option=systemOptionCatalog.options[OptionRows[row]];
                    OptionText(option.name,97,y+2,Color.black,1);
                    NativeSprite("sp_newopt_cursors",0,22,y+12);
                    OptionText(OptionValue(option),97,y+12,Color.white,1);
                }
            }
            finally{PixelCanvas.EndGroup();}
        });
        void DisposeNativeOptions(){optionsBackdrop?.Dispose();alternateMenuFont?.Dispose();DisposeOptionsPanel();}
    }
}
