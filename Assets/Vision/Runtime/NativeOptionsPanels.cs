using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Cal=InfinityCreatingPlayer.Play.CalibrationSession;

namespace VisionStarchasers
{
    [Serializable] public sealed class OptionAchievement {public string name,description,internalName;public bool hidden;}
    [Serializable] sealed class OptionAchievements {public OptionAchievement[] achievements;}
    public sealed partial class PhaseOneGame
    {
        int optionsPanelCursor,optionsBinding=-1;
        string optionCode="",optionMessage="",optionConfirm="",optionBackup="";
        Keyboard optionTextKeyboard;
        readonly Cal optionCalibration=new Cal();
        readonly List<double> calibrationTicks=new List<double>();
        AudioSource[] optionTickSources;
        int optionTickSource;
        string[] optionBackupFiles=Array.Empty<string>();
        OptionAchievement[] optionAchievements=Array.Empty<OptionAchievement>();
        string OptionsSavePath=>profileSavePathOverride??ProfileStore.FilePath;
        void OpenOptionAction(int id)
        {
            optionsPanelCursor=0;optionsBinding=-1;optionMessage="";optionConfirm="";
            MenuSound("sfx_songsel_beginsong");
            switch(id)
            {
                case 10:
                    optionsPanel="calibration";optionCalibration.Stop();bootAudio.Pause();
                    if(optionTickSources==null){optionTickSources=new AudioSource[8];for(int i=0;i<8;i++){var audio=gameObject.AddComponent<AudioSource>();audio.playOnAwake=false;audio.spatialBlend=0;optionTickSources[i]=audio;}}
                    break;
                case 29:optionsPanel="bindings";break;
                case 30:Application.OpenURL(new Uri(Path.Combine(Root,"Manual","vivid_stasis User Manual.pdf")).AbsoluteUri);break;
                case 41:optionsPanel="backups";RefreshOptionBackups();break;
                case 42:
                    optionsPanel="achievements";
                    optionAchievements=JsonUtility.FromJson<OptionAchievements>(File.ReadAllText(Path.Combine(Root,"achievements.json"))).achievements;
                    if(profile.localAchievements==null)profile.localAchievements=new List<string>();
                    break;
                case 50:optionsPanel="reset";optionConfirm="reset";break;
                case 51:
                    optionsPanel="code";optionCode="";optionTextKeyboard=Keyboard.current;
                    if(optionTextKeyboard!=null)optionTextKeyboard.onTextInput+=OptionCodeCharacter;
                    break;
                default:throw new InvalidOperationException("Unknown native settings action: "+id);
            }
        }
        void LeaveOptionsPanel()
        {
            if(optionTextKeyboard!=null)optionTextKeyboard.onTextInput-=OptionCodeCharacter;optionTextKeyboard=null;
            foreach(var source in optionTickSources??Array.Empty<AudioSource>())source.Stop();
            if(optionsPanel=="calibration"){optionCalibration.Stop();bootAudio.UnPause();}
            optionsPanel="";optionsBinding=-1;optionMessage="";optionConfirm="";
        }
        string[] BindingNames=>profile.Option(14)!=0?new[]{"Lane 1","Lane 2","Lane 3","Lane 4","Restart","Confirm / Enter","Back / Cancel"}:new[]{"Lane 1","Lane 2","Lane 3","Lane 4","Confirm / Enter","Back / Cancel"};
        string BindingKey(int index)=>index<4?profile.keys[index]:profile.Option(14)!=0&&index==4?profile.restartKey:index==BindingNames.Length-2?profile.menuConfirm:profile.menuCancel;
        void AssignBinding(Key key)
        {
            if(key==Key.None||key==Key.F11){optionMessage="That key is reserved.";return;}
            string value=key.ToString();
            if(optionsBinding>=4&&profile.keys.Contains(value)){optionMessage="That key is already assigned to a lane.";return;}
            if(optionsBinding<4)
            {
                if(value==profile.menuConfirm||value==profile.menuCancel||profile.keys.Where((s,i)=>i!=optionsBinding).Contains(value)){optionMessage="That key is already assigned.";return;}
                profile.keys[optionsBinding]=value;laneKeys[optionsBinding]=key;
            }
            else if(profile.Option(14)!=0&&optionsBinding==4)profile.restartKey=value;
            else if(optionsBinding==BindingNames.Length-2)
            {if(value==profile.menuCancel){optionMessage="Confirm and Cancel need different keys.";return;}profile.menuConfirm=value;}
            else{if(value==profile.menuConfirm){optionMessage="Confirm and Cancel need different keys.";return;}profile.menuCancel=value;}
            optionsBinding=-1;optionMessage="";Save();
        }
        void UpdateOptionsPanel()
        {
            if(optionsPanel=="bindings")
            {
                if(optionsBinding>=0)
                {
                    if(RawDown(Key.Escape)){optionsBinding=-1;optionMessage="";return;}
                    if(Keyboard.current!=null)foreach(var key in Keyboard.current.allKeys)if(key.wasPressedThisFrame){AssignBinding(key.keyCode);break;}
                    return;
                }
                if(Down(Key.Escape)){LeaveOptionsPanel();return;}
                if(RawDown(Key.LeftCtrl)||RawDown(Key.RightCtrl))
                {profile.keys=DefaultBindings.CreateKeys();for(int i=0;i<4;i++)laneKeys[i]=(Key)Enum.Parse(typeof(Key),profile.keys[i]);profile.menuConfirm="Enter";profile.menuCancel="Escape";profile.restartKey="R";Save();return;}
                if(Down(Key.UpArrow))optionsPanelCursor=SongMenuLogic.Wrap(optionsPanelCursor-1,BindingNames.Length);
                if(Down(Key.DownArrow))optionsPanelCursor=SongMenuLogic.Wrap(optionsPanelCursor+1,BindingNames.Length);
                if(Down(Key.Enter))optionsBinding=optionsPanelCursor;
                if(Mouse.current?.leftButton.wasPressedThisFrame==true)
                {
                    Vector2 p=MainMousePosition();for(int i=0;i<BindingNames.Length;i++)if(new Rect(72,BindingY(i)-1,177,9).Contains(p)){optionsPanelCursor=optionsBinding=i;break;}
                }
                return;
            }
            if(optionsPanel=="calibration")
            {
                double now=AudioSettings.dspTime*1000;
                if(Down(Key.Enter))
                {
                    if(optionCalibration.Current==Cal.Phase.Idle)optionCalibration.Begin(Cal.Phase.Timing,now+500);
                    else
                    {
                        bool timing=optionCalibration.Current==Cal.Phase.Timing;
                        bool done=optionCalibration.Confirm(now+500);
                        if(timing)SetOption(11,optionCalibration.TimingOffsetMs);
                        if(done){SetOption(12,optionCalibration.VisualOffsetMs);LeaveOptionsPanel();return;}
                    }
                    foreach(var source in optionTickSources)source.Stop();return;
                }
                if(Down(Key.Escape)){if(optionCalibration.Current==Cal.Phase.Idle)LeaveOptionsPanel();else optionCalibration.Reset();return;}
                if(optionCalibration.Current!=Cal.Phase.Idle)
                {
                    optionCalibration.PullTicks(now,100,calibrationTicks);
                    foreach(double tick in calibrationTicks)
                    {
                        int beat=(int)Math.Round((tick-optionCalibration.StartMs)/Cal.BeatMs)%Cal.BeatsPerLoop;
                        string name=beat==Cal.TargetBeat?"select":"sound0";
                        if(optionCalibration.Current==Cal.Phase.Timing&&beat<4&&menuSounds.TryGetValue(name,out var clip))
                        {var source=optionTickSources[optionTickSource++%optionTickSources.Length];source.clip=clip;source.volume=profile.SoundEffectVolume;source.PlayScheduled(Math.Max(AudioSettings.dspTime,tick/1000));}
                    }
                    if(Keyboard.current?.anyKey.wasPressedThisFrame==true||Mouse.current?.leftButton.wasPressedThisFrame==true)optionCalibration.Press(now);
                }
                return;
            }
            if(Down(Key.Escape))
            {if(optionConfirm.Length>0){optionConfirm="";if(optionsPanel=="reset")LeaveOptionsPanel();}else LeaveOptionsPanel();return;}
            if(optionsPanel=="code")
            {
                if(RawDown(Key.Backspace)&&optionCode.Length>0)optionCode=optionCode.Substring(0,optionCode.Length-1);
                if(RawDown(Key.V)&&(KeyboardHeld(Key.LeftCtrl)||KeyboardHeld(Key.RightCtrl)))foreach(char c in GUIUtility.systemCopyBuffer??"")OptionCodeCharacter(c);
                if(Down(Key.Enter))SubmitOptionCode();return;
            }
            if(optionConfirm.Length>0)
            {if(Down(Key.Enter))ConfirmOptionAction();return;}
            int count=optionsPanel=="backups"?optionBackupFiles.Length+1:optionAchievements.Length;
            if(count==0)return;
            if(Down(Key.UpArrow))optionsPanelCursor=SongMenuLogic.Wrap(optionsPanelCursor-1,count);
            if(Down(Key.DownArrow))optionsPanelCursor=SongMenuLogic.Wrap(optionsPanelCursor+1,count);
            if(Mouse.current?.scroll.ReadValue().y is float wheel&&Math.Abs(wheel)>.1)optionsPanelCursor=Mathf.Clamp(optionsPanelCursor+(wheel>0?-1:1),0,count-1);
            if(optionsPanel=="backups")
            {
                if(Down(Key.Enter))
                {
                    if(optionsPanelCursor==0)
                    {
                        try{Save();string folder=Path.Combine(Path.GetDirectoryName(OptionsSavePath),"settings-backups");Directory.CreateDirectory(folder);File.Copy(OptionsSavePath,Path.Combine(folder,"profile-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".json"));RefreshOptionBackups();optionMessage="Backup created.";}
                        catch(Exception e){optionMessage="Backup failed: "+e.Message;}
                    }
                    else{optionBackup=optionBackupFiles[optionsPanelCursor-1];optionConfirm="restore";}
                }
                if(RawDown(Key.Delete)&&optionsPanelCursor>0){optionBackup=optionBackupFiles[optionsPanelCursor-1];optionConfirm="delete";}
            }
            else if(Down(Key.Enter))
            {
                string id=optionAchievements[optionsPanelCursor].internalName;
                if(profile.localAchievements.Contains(id))optionConfirm="revoke";
                else optionMessage="Steam synchronization is unavailable; this achievement is not unlocked locally.";
            }
        }
        void RefreshOptionBackups()
        {
            var files=new List<string>();if(File.Exists(OptionsSavePath+".bak"))files.Add(OptionsSavePath+".bak");
            string folder=Path.Combine(Path.GetDirectoryName(OptionsSavePath),"settings-backups");
            if(Directory.Exists(folder))files.AddRange(Directory.GetFiles(folder,"profile-*.json").OrderByDescending(p=>p));
            optionBackupFiles=files.ToArray();optionsPanelCursor=Mathf.Clamp(optionsPanelCursor,0,optionBackupFiles.Length);
        }
        void ConfirmOptionAction()
        {
            try
            {
                if(optionConfirm=="restore")
                {
                    var loaded=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(optionBackup));
                    if(loaded==null||loaded.records==null||loaded.version<1||loaded.version>DefaultBindings.ProfileVersion)throw new InvalidDataException("Invalid profile backup");
                    loaded.keys=DefaultBindings.UpgradeKeys(loaded.keys,loaded.version);loaded.UpgradeDisplaySettings();loaded.version=DefaultBindings.ProfileVersion;
                    systemOptionCatalog.Initialize(loaded);profile=loaded;Save();for(int i=0;i<4;i++)laneKeys[i]=(Key)Enum.Parse(typeof(Key),profile.keys[i]);ApplyNativeOptions();
                    optionMessage="Backup restored.";
                }
                else if(optionConfirm=="delete"){File.Delete(optionBackup);optionMessage="Backup deleted.";}
                else if(optionConfirm=="revoke"){profile.localAchievements.Remove(optionAchievements[optionsPanelCursor].internalName);Save();optionMessage="Local achievement revoked.";}
                else if(optionConfirm=="reset")
                {
                    // Original system preferences are separate from story saves.
                    var prior=profile;var reset=new LocalProfile{records=prior.records,systemOptions=(double[])prior.systemOptions.Clone(),keys=(string[])prior.keys.Clone(),menuConfirm=prior.menuConfirm,menuCancel=prior.menuCancel,restartKey=prior.restartKey};
                    foreach(var option in systemOptionCatalog.options)if(option.type<2)SystemOptionCatalog.Write(reset,option.id,SystemOptionCatalog.Read(prior,option.id));
                    profile=reset;Save();LeaveOptionsPanel();optionsNotice="Story progress reset. Highscores and system settings were kept.";return;
                }
                optionConfirm="";if(optionsPanel=="backups")RefreshOptionBackups();
            }
            catch(Exception e){optionMessage="Operation failed: "+e.Message;optionConfirm="";}
        }
        void OptionCodeCharacter(char c){if(c>=32&&c<127&&optionCode.Length<64)optionCode+=c;}
        void SubmitOptionCode()
        {
            string code=optionCode.Trim();
            if(code=="6239384112")
            {
                if(profile.soundscan.titles.Contains("thanksforplaying")){optionMessage="This code has already been used.";return;}
                profile.soundscan.titles.Add("thanksforplaying");profile.batteryCapacity+=2000;Save();optionMessage="Unlocked 'Thanks For Playing' title!\nMax Points expanded by 2000!";
            }
            else if(code=="2637488129")optionMessage="This code is no longer usable!";
            else if(code=="5293847533"){optionNhAssist=true;optionMessage="temporary gauge reduction for N:H";}
            else if(code=="4373148635")optionMessage="The Scarlet Death ARG scene is not available in this build.";
            else optionMessage="Invalid code.";
        }
        bool optionNhAssist;
        float BindingY(int i)=>i<4||profile.Option(14)!=0&&i==4?60+i*9:132+(i-(BindingNames.Length-2))*9;
        void PanelText(string text,float x,float y,Color? tint=null,int align=0)=>OptionText(text,x,y-1,tint??Color.white,align);
        void DrawOptionsPanel()
        {
            Rect(0,0,320,180,new Color(0,0,0,.8f));
            if(optionsPanel=="bindings")
            {
                PanelText("Controller Settings",160,24,null,1);PanelText("Gameplay Bindings",160,50,Color.gray,1);PanelText("Menu Bindings",160,122,Color.gray,1);
                for(int i=0;i<BindingNames.Length;i++)
                {float y=BindingY(i);PanelText(BindingNames[i],75,y,i==optionsPanelCursor?Color.cyan:Color.white);PanelText(optionsBinding==i?"...":KeyLabel(BindingKey(i)),246,y,null,2);}
                PanelText(optionsBinding>=0?"Press any key to assign it.":KeyLabel(profile.menuCancel)+": Back",160,152,null,1);
                PanelText("Press CTRL to reset to default",319,171,Color.gray,2);
                if(optionMessage.Length>0)PanelText(optionMessage,160,162,Color.red,1);return;
            }
            if(optionsPanel=="calibration"){DrawOptionsCalibration();return;}
            string title=optionsPanel=="backups"?"Manage Save Backups":optionsPanel=="achievements"?"Manage Achievements":optionsPanel=="code"?"Code Entry Screen":"Reset Story Progress";
            PanelText(title,160,20,null,1);
            if(optionConfirm.Length>0)
            {
                string question=optionConfirm=="reset"?"Reset story progress, currency and unlocks?\nHighscores and system settings will be kept.":optionConfirm=="restore"?"Restore this backup?\n"+Path.GetFileName(optionBackup):optionConfirm=="delete"?"Delete this backup?\n"+Path.GetFileName(optionBackup):"Revoke this local achievement?";
                ShopWrap(question,44,65,232,Color.white,12);PanelText(KeyLabel(profile.menuConfirm)+": Confirm",160,115,Color.cyan,1);PanelText(KeyLabel(profile.menuCancel)+": Cancel",160,132,null,1);return;
            }
            if(optionsPanel=="code")
            {Rect(45,58,230,22,Color.white);Rect(46,59,228,20,Color.black);PanelText(optionCode+"_",160,65,null,1);PanelText(KeyLabel(profile.menuConfirm)+": Submit",160,91,Color.cyan,1);ShopWrap(optionMessage,45,110,230,Color.white,11);PanelText(KeyLabel(profile.menuCancel)+": Back",160,167,null,1);return;}
            int count=optionsPanel=="backups"?optionBackupFiles.Length+1:optionAchievements.Length,start=Math.Max(0,optionsPanelCursor-4);
            for(int i=start;i<Math.Min(count,start+9);i++)
            {
                string text=optionsPanel=="backups"?(i==0?"Create Backup":Path.GetFileName(optionBackupFiles[i-1])):(profile.localAchievements.Contains(optionAchievements[i].internalName)?"[+] ":"[ ] ")+optionAchievements[i].name;
                PixelCanvas.BeginGroup(new Rect(24,43+(i-start)*10,272,10));try{PanelText(text,0,0,i==optionsPanelCursor?Color.cyan:Color.white);}finally{PixelCanvas.EndGroup();}
            }
            string help=optionMessage.Length>0?optionMessage:optionsPanel=="backups"?"Enter: Create / Restore   Delete: Remove":"Local achievement list. Steam sync unavailable.";
            ShopWrap(help,24,142,272,Color.white,10);PanelText(KeyLabel(profile.menuCancel)+": Back",296,171,Color.gray,2);
        }
        void DrawOptionsCalibration()
        {
            var phase=optionCalibration.Current;
            PanelText(phase==Cal.Phase.Idle?"Timing Calibration":phase==Cal.Phase.Timing?"Audio Calibration":"Video Calibration",160,30,null,1);
            if(phase==Cal.Phase.Idle)
            {PanelText(KeyLabel(profile.menuConfirm)+": Begin",160,100,null,1);PanelText(KeyLabel(profile.menuCancel)+": Cancel",160,115,null,1);return;}
            PanelText("Press any button on the fourth beat.",160,60,null,1);
            double now=AudioSettings.dspTime*1000;
            if(phase==Cal.Phase.Visual)
            {
                int lit=optionCalibration.LitDots(now);
                for(int i=0;i<4;i++){float x=114+i*30;for(int y=-8;y<=8;y++){float width=Mathf.Floor(Mathf.Sqrt(64-y*y));Rect(x-width,90+y,width*2+1,1,lit>i?Color.white:new Color(.13f,.13f,.13f));}}
                Rect(204,74,1,33,Color.gray);if(lit>0)Rect(114+(float)optionCalibration.SweepFraction(now)*90,74,1,33,Color.white);
            }
            if(optionCalibration.HasLastDiff)PanelText(optionCalibration.LastDiffMs.ToString("F0")+"ms",160,110,null,1);
            PanelText((phase==Cal.Phase.Timing?"Timing":"Visual")+" Offset: "+optionCalibration.RawAverageMs.ToString("F0")+"ms",160,124,null,1);
            PanelText(KeyLabel(profile.menuCancel)+": Reset",160,145,null,1);PanelText(KeyLabel(profile.menuConfirm)+(phase==Cal.Phase.Timing?": Next (Visual)":": Finish"),160,160,null,1);
        }
        void DisposeOptionsPanel(){if(optionTextKeyboard!=null)optionTextKeyboard.onTextInput-=OptionCodeCharacter;foreach(var source in optionTickSources??Array.Empty<AudioSource>())if(source!=null)source.Stop();}
    }
}
