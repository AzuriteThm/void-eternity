using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    [Serializable] public sealed class NativePackCatalog {public NativePack[] packs;}
    [Serializable] public sealed class NativePack {public string key,name;public int[] songs;}
    public sealed partial class PhaseOneGame
    {
        NativePack[] nativePacks;
        bool menuShatter=>nativePacks!=null && nativePacks[profile.pack].key=="boundary-shatter";
        int menuPopup,popupRow,popupColumn;
        double sortPressed=-1;
        int[] filterDraft;
        readonly HeldRepeat confirmRepeat=new HeldRepeat(),popupRepeat=new HeldRepeat();
        float confirmCam;
        double confirmPreviewPosition;
        const int ConfirmOptionCount=7;
        static readonly string[] sortNames={"DEFAULT","TITLE","DIFFICULTY","SCORE","ARTIST","VERSION"};
        static readonly string[] levelNames={"1","2","3","4","5","6","7","8","9","10","11","11+","12","12+","13","13+","14","14+","15","15+","16","16+","17"};
        string CurrentPackName=>nativePacks==null?"All Songs":nativePacks[profile.pack].name;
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
                int d=popupRepeat.Poll(KeyboardHeld(Key.DownArrow)?1:KeyboardHeld(Key.UpArrow)?-1:0,Time.unscaledTimeAsDouble);
                if(d!=0)popupRow=SongMenuLogic.Wrap(popupRow+d,nativePacks.Length);
                if(Down(Key.Enter)){profile.pack=popupRow;menuPopup=0;RebuildMenuEntries();Save();}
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
            if(Down(Key.W)){menuPopup=1;popupRow=profile.pack;popupRepeat.Reset();CancelOriginLink();}
            if(Down(Key.E) && menuEntries.Count>0 && !menuShatter)
            {
                if(!profile.favourites.Remove(Song.id))profile.favourites.Add(Song.id);
                if(nativePacks[profile.pack].key=="favourites")RebuildMenuEntries();Save();MenuSound("sfx_songsel_cursor");
            }
            if(Down(Key.S) && !menuShatter)sortPressed=now;
            if(sortPressed>=0 && KeyboardHeld(Key.S) && now-sortPressed>=.25)
            {menuPopup=2;popupColumn=0;filterDraft=new[]{difficultySelection.Primary,difficultySelection.Secondary,profile.sortType,profile.sortReverse?1:0,Math.Max(0,Math.Min(22,profile.minLevel)),Math.Max(0,Math.Min(22,profile.maxLevel))};sortPressed=-1;popupRepeat.Reset();}
            if(sortPressed>=0 && !KeyboardHeld(Key.S))
            {profile.sortType=SongMenuLogic.Wrap(profile.sortType+(KeyboardHeld(Key.LeftShift)||KeyboardHeld(Key.RightShift)?-1:1),6);sortPressed=-1;RebuildMenuEntries();Save();}
            if(Down(Key.D) && !menuShatter){profile.sortReverse=!profile.sortReverse;RebuildMenuEntries();Save();}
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
        void DrawNativeMenuPopup()
        {
            if(menuPopup==0)return;
            Rect(3,34,201,131,new Color(0,0,0,.92f));MenuOutline(3,34,201,131);
            if(menuPopup==1)
            {
                for(int i=Math.Max(0,popupRow-5);i<Math.Min(nativePacks.Length,popupRow+6);i++)
                    MenuFont.Draw((i==popupRow?"> ":"  ")+nativePacks[i].name,8,94+(i-popupRow)*11,Color.white);
            }
            else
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
