using System;
using InfinityCreating.Play;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        ModValueStore scanMods;
        double scanModTime,scanClockDsp,scanClockPosition,scanPitch=1,scanNextMod,scanModStarted,scanModFrom,scanModTarget;
        static string ScanGaugeName(int source)=>source==3?"HARMONY":source==4?"ULTIMATE":source==8?"ULTIMATE-X":source==9?"ULTIMATE-XX":"SOUNDSCAN";
        int ScanGaugeMode=>scanRunChallenge==15?3:scanRunChallenge==18?5:scanRunChallenge==30?6:scanRunGate?.decrypt==3?2:scanRunGate?.decrypt==4?3:scanConfirmReturn==ScanPage.ArcadePaths?7:4;
        void InitializeScanGameplay()
        {
            scanMods=null;music.pitch=1;
            if(!soundscanFlow)return;
            int vice=scanConfirmReturn==ScanPage.ArcadePaths?ScanArcade.vice:0;
            gauge=new DecryptionGauge(ScanGaugeMode,scanRunChallenge,vice,scanConfirmReturn==ScanPage.ArcadePaths?ScanArcade.hp:100,Environment.TickCount);
            double timing=scanRunChallenge==4?.9:scanRunChallenge==11?.75:scanRunChallenge==17?.5:scanRunChallenge==22?.25:1;
            if(vice>=1)timing*=vice>=5?.6:.85;session.TimingScale=timing;
            scanPitch=scanRunChallenge==3?1.1:scanRunChallenge==6?1.25:scanRunChallenge==12?1.5:scanRunChallenge==29?1.75:1;
            music.pitch=(float)scanPitch;scanClockDsp=startDsp;scanClockPosition=0;
            scanMods=new ModValueStore();scanModTime=double.NaN;
            double scroll=NoteMotion.SpeedToScroll(profile.speed);
            if(scanRunChallenge==7)scroll/=2;
            if(scanRunChallenge==8)scroll*=1.5;
            if(scanRunChallenge==13)scroll=1;
            if(scanRunChallenge==14)scroll=5;
            if(scanRunChallenge==25)scroll=-1;
            if(scanRunChallenge==19)scroll=scanRandom.Next(2)==0?1+scanRandom.NextDouble():3+scanRandom.NextDouble()*2;
            if(scanRunChallenge==26)scroll=scanRandom.Next(2)==0?1+scanRandom.NextDouble()*4:7.5+scanRandom.NextDouble()*5;
            if(scanRunChallenge==16 || scanRunChallenge==23)scroll*=.7;
            if(scroll!=NoteMotion.SpeedToScroll(profile.speed))scanMods.Seed("scrollspeed",scroll);
            if(scanRunChallenge==16)scanMods.Seed("wave",scanRandom.Next(90,121));
            if(scanRunChallenge==21)for(int i=0;i<7;i++)scanMods.Seed("scrollspeedind"+i,.8+scanRandom.NextDouble()*.4);
            scanNextMod=scanRandom.Next(5,11);scanModStarted=0;scanModFrom=scanRunChallenge==20?scroll:0;scanModTarget=scanRunChallenge==20?scroll:80+scanRandom.NextDouble()*220;
        }
        double ScanSongTime()
        {
            double dsp=UnityEngine.AudioSettings.dspTime;
            if(dsp<scanClockDsp)return dsp-scanClockDsp;
            scanClockPosition+=(dsp-scanClockDsp)*scanPitch;scanClockDsp=dsp;
            if(scanRunChallenge==27)scanPitch=1+(double)session.Combo/Math.Max(1,session.TotalUnits);
            if(scanRunChallenge==28)scanPitch=1+Math.Min(1,Math.Max(0,scanClockPosition)/Math.Max(1,musicDuration));
            music.pitch=(float)scanPitch;return scanClockPosition;
        }
        void ResumeScanClock(double dsp,double position)
        {if(!soundscanFlow)return;scanClockPosition=Math.Max(0,position);scanClockDsp=position<0?dsp-position:dsp;}
        void SampleScanMods(double time)
        {
            if(!soundscanFlow || scanMods==null)return;
            scanMods.Refresh(icTimeline,scanModTime,time*1000);scanModTime=time*1000;
            if(scanRunChallenge!=20 && scanRunChallenge!=23)return;
            if(time>=scanNextMod)
            {scanModFrom=scanModTarget;scanModTarget=scanRunChallenge==20?1+scanRandom.NextDouble()*4:80+scanRandom.NextDouble()*220;scanModStarted=time;scanNextMod=time+scanRandom.Next(5,11);}
            double t=Math.Max(0,Math.Min(1,time-scanModStarted));scanMods.Write(scanRunChallenge==20?"scrollspeed":"wave",scanModFrom+(scanModTarget-scanModFrom)*t);
        }
        int ScanInputMask(int mask)=>soundscanFlow && scanRunChallenge==24?((mask&1)<<3)|((mask&2)<<1)|((mask&4)>>1)|((mask&8)>>3):mask;
        void DrawSoundscanEarnings()
        {
            Rect(227,58,91,36,UnityEngine.Color.black);
            MenuFont.Draw("Base EP",229,59,UnityEngine.Color.white);MenuFont.Draw(scanEarnings.basis.ToString(),313,59,UnityEngine.Color.white,2);
            MenuFont.Draw("Path / Boost",229,69,UnityEngine.Color.white);MenuFont.Draw("+"+scanEarnings.path+" / +"+scanEarnings.boost,313,78,UnityEngine.Color.cyan,2);
            MenuFont.Draw((scanConfirmReturn==ScanPage.ArcadePaths?"AP ":"EP ")+scanEarnings.total,272,87,scanEarnings.gateFailed?UnityEngine.Color.red:UnityEngine.Color.yellow,1);
        }
    }
}
