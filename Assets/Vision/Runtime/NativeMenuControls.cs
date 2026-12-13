using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    [Serializable] public sealed class NativePackCatalog {public NativePack[] packs;}
    [Serializable] public sealed class NativePack {public string key,name,description;public int color1,color2;public int[] songs;}
    public sealed partial class PhaseOneGame
    {
        NativePack[] nativePacks;
        bool menuShatter=>nativePacks!=null && profile!=null && profile.pack>=0 && profile.pack<nativePacks.Length && nativePacks[profile.pack].key=="boundary-shatter";
        int menuPopup,popupRow,popupColumn;
        double sortPressed=-1;
        double sortNoticeStarted=double.NegativeInfinity;
        Texture2D sortNoticeTexture;
        int[] filterDraft;
        readonly HeldRepeat confirmRepeat=new HeldRepeat(),popupRepeat=new HeldRepeat();
        float confirmCam;
        double confirmPreviewPosition;
        const int ConfirmOptionCount=7;
        static readonly string[] sortNames={"DEFAULT","TITLE","DIFFICULTY","SCORE","ARTIST","VERSION"};
        static readonly string[] sortNoticeNames={"Default","Title","Difficulty","Highscore","Artist","Version"};
        static readonly string[] levelNames={"1","2","3","4","5","6","7","8","9","10","11","11+","12","12+","13","13+","14","14+","15","15+","16","16+","17"};
        string CurrentPackName=>nativePacks==null || profile==null || profile.pack<0 || profile.pack>=nativePacks.Length?"All Songs":nativePacks[profile.pack].name;
        void LoadNativePacks()
        {
            nativePacks=JsonUtility.FromJson<NativePackCatalog>(File.ReadAllText(Path.Combine(Root,"packs.json"))).packs;
            if(profile.pack<0 || profile.pack>=nativePacks.Length)profile.pack=Array.FindIndex(nativePacks,p=>p.key=="all");
        }
        bool MenuPopupInput()
        {
            if(menuPopup==0)return false;
            if(menuPopup==1)
            {
                UpdatePackSelect();return true;
            }
            else
            {
                if(Down(Key.LeftArrow))popupColumn=SongMenuLogic.Wrap(popupColumn-1,6);
                if(Down(Key.RightArrow))popupColumn=SongMenuLogic.Wrap(popupColumn+1,6);
                int d=popupRepeat.Poll(KeyboardHeld(Key.DownArrow)?1:KeyboardHeld(Key.UpArrow)?-1:0,Time.unscaledTimeAsDouble);
                int[] lengths={4,4,6,2,23,23};if(d!=0)filterDraft[popupColumn]=SongMenuLogic.Wrap(filterDraft[popupColumn]+d,lengths[popupColumn]);
                if(Down(Key.Enter))
                {
                    difficultySelection.SetRange(filterDraft[0],filterDraft[1]);profile.sortType=filterDraft[2];profile.sortReverse=filterDraft[3]!=0;
                    profile.minLevel=filterDraft[4];profile.maxLevel=filterDraft[5];menuPopup=0;RebuildMenuEntries();Save();
                }
            }
            if(Down(Key.Escape)){menuPopup=0;sortPressed=-1;}
            return true;
        }
        void NativeMenuShortcuts()
        {
            UpdateOriginLink();
            double now=Time.unscaledTimeAsDouble;
            if(Down(Key.W))OpenPackSelect();
            if(Down(Key.E) && menuEntries.Count>0 && !menuShatter)
            {
                if(!profile.favourites.Remove(Song.id))profile.favourites.Add(Song.id);
                if(nativePacks[profile.pack].key=="favourites")RebuildMenuEntries();Save();MenuSound("sfx_songsel_cursor");
            }
            if(Down(Key.S) && !menuShatter)sortPressed=now;
            if(sortPressed>=0 && KeyboardHeld(Key.S) && now-sortPressed>=.25)
            {menuPopup=2;popupColumn=0;filterDraft=new[]{difficultySelection.Primary,difficultySelection.Secondary,profile.sortType,profile.sortReverse?1:0,Math.Max(0,Math.Min(22,profile.minLevel)),Math.Max(0,Math.Min(22,profile.maxLevel))};sortPressed=-1;popupRepeat.Reset();}
            if(sortPressed>=0 && !KeyboardHeld(Key.S))
            {profile.sortType=SongMenuLogic.Wrap(profile.sortType+(KeyboardHeld(Key.LeftShift)||KeyboardHeld(Key.RightShift)?-1:1),6);sortPressed=-1;RebuildMenuEntries();Save();MenuSound("sfx_songsel_cursor");ShowSortNotice();}
            if(Down(Key.D) && !menuShatter){profile.sortReverse=!profile.sortReverse;RebuildMenuEntries();Save();MenuSound("sfx_songsel_cursor");ShowSortNotice();}
            if(Down(Key.Tab))ChangeMenuStatsPage(KeyboardHeld(Key.LeftShift)||KeyboardHeld(Key.RightShift)?-1:1);
            for(int i=0;i<4;i++)if(Down(new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4}[i]))SetMenuStatsPage(i);
            if(menuEntries.Count>0)
            {
                if(Down(Key.PageDown))ChangeSong(Math.Min(5,menuEntries.Count-1-menuCursor));
                if(Down(Key.PageUp))ChangeSong(-Math.Min(5,menuCursor));
                if(Down(Key.Home))ChangeSong(-menuCursor);if(Down(Key.End))ChangeSong(menuEntries.Count-1-menuCursor);
                if(Down(Key.R))ChangeSong(UnityEngine.Random.Range(0,menuEntries.Count));
            }
        }
        void ShowSortNotice()
        {
            // o_sortpopup draws into one opaque surface, then fades the whole
            // surface. Fading background and letters separately changes blending.
            const int width=187,height=12;
            var pixels=new Color32[width*height];
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(0,0,0,255);
            string text="Sort: "+(profile.sortReverse?"Reverse ":"")+sortNoticeNames[SongMenuLogic.Wrap(profile.sortType,sortNoticeNames.Length)];
            MenuFont.RasterText(pixels,width,height,text,104,1,1);
            var upload=new Color32[pixels.Length];
            for(int y=0;y<height;y++)Array.Copy(pixels,y*width,upload,(height-1-y)*width,width);
            if(sortNoticeTexture==null)sortNoticeTexture=new Texture2D(width,height,TextureFormat.RGBA32,false)
                {name="Sort notice",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            sortNoticeTexture.SetPixels32(upload);sortNoticeTexture.Apply(false,false);
            sortNoticeStarted=Time.unscaledTimeAsDouble;
        }
        void DrawSortNotice()
        {
            // TweenEasyFade(4,0,0,90,EaseLinear), at the original 60 Hz.
            float alpha=Mathf.Clamp01((float)(4-4*(Time.unscaledTimeAsDouble-sortNoticeStarted)/1.5));
            if(alpha<=0||sortNoticeTexture==null)return;
            var color=GUI.color;GUI.color=new Color(1,1,1,alpha);
            PixelCanvas.DrawTexture(new Rect(10,84,187,12),sortNoticeTexture);GUI.color=color;
        }
        void DrawNativeMenuPopup()
        {
            DrawSortNotice();
            if(menuPopup==0)return;
            if(menuPopup==1){DrawPackSelect();return;}
            Rect(3,34,201,131,new Color(0,0,0,.92f));MenuOutline(3,34,201,131);
            {
                string[] labels={"LOW DIFF","HIGH DIFF","SORT TYPE","DIRECTION","MIN LEVEL","MAX LEVEL"};
                string[][] choices={new[]{"OPENING","MIDDLE","FINALE","ENCORE"},new[]{"OPENING","MIDDLE","FINALE","ENCORE"},sortNames,new[]{"NORMAL","REVERSE"},levelNames,levelNames};
                int first=popupColumn<3?0:3;
                for(int col=first;col<first+3;col++)
                {
                    float x=6+(col-first)*65;MenuFont.Draw(labels[col],x,36,col==popupColumn?Cyan:Color.white);
                    int count=choices[col].Length,start=Math.Max(0,filterDraft[col]-9);
                    for(int row=start;row<Math.Min(count,start+11);row++)
                        MenuFont.Draw((row==filterDraft[col]?">":" ")+choices[col][row],x,49+(row-start)*10,col==popupColumn && row==filterDraft[col]?Cyan:Color.white);
                }
            }
        }
        int confirmPrimary,confirmSecondary,confirmOriginalChart;
        bool confirmFocusActive;
        void BeginConfirmFocus()
        {
            confirmPrimary=difficultySelection.Primary;confirmSecondary=difficultySelection.Secondary;
            confirmOriginalChart=chartIndex;confirmFocusActive=true;difficultySelection.Select(MenuSlot(Chart));
        }
        void FocusConfirmDifficulty(int slot)
        {
            int c=ChartAtMenuSlot(slot);if(c<0)return;
            chartIndex=c;menuEntries[menuCursor].chart=c;difficultySelection.Select(slot);
            StartSongPreparation();MenuSound("sfx_songsel_diff");
        }
        void RestoreConfirmFocus()
        {
            if(!confirmFocusActive)return;confirmFocusActive=false;
            difficultySelection.SetRange(confirmPrimary,confirmSecondary);
            chartIndex=confirmOriginalChart;if(menuEntries.Count>0)menuEntries[menuCursor].chart=chartIndex;
        }
    }
}
