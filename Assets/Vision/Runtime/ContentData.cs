using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VisionStarchasers
{
    [Serializable] public sealed class Catalog { public SongData[] songs; }
    [Serializable] public sealed class SongData
    {
        public int id;
        public string key, title, artist, bpm, jacketCredit,version,category,sortTitle;
        public string shopKey;
        public SoundscanUnlock[] soundscanUnlocks;
        public string[] sortArtists;
        public bool isOriginal;
        public SongLevel[] levels;
        public ChartInfo[] charts;
        public SongOrigin origin;
    }
    [Serializable] public sealed class SongOrigin {public string name,url;}
    [Serializable] public sealed class SongLevel
    {
        public string label,designer;
        public float constant;
    }
    [Serializable] public sealed class ChartInfo
    {
        public string difficulty, level, designer, file,playCacheFile,icTimelineFile,icTempoFile,icPlayerChart;
        public double initialBpm;
        public float constant;
        public string sourceDifficulty, sourceSongKey, title, artist, bpm, audioKey, jacketKey, jacketCredit;
        public string[] sortArtists;
        public int menuSlot=-1;
        public bool noteMechanicsOnly;
        public string originalChartFile;
        public int notes, scoringNotes, ignoredRecords, originalScoringNotes;
        public double[] menuStats;
    }
    [Serializable] public sealed class BestRecord
    {
        public string key;
        public int score, maxCombo;
        public int exScore;
        public double exRatio;
        public bool fullCombo, allCritical;
    }
    [Serializable] public sealed class SoundscanCatalog {public int[] order;public SoundscanMap[] maps;public SoundscanChallenge[] challenges;public SoundscanTitle[] titles;}
    [Serializable] public sealed class SoundscanTitle {public string key,name;}
    [Serializable] public sealed class SoundscanMap {public int id,maxEp,storyThreshold;public string name;public SoundscanReward[] rewards;public SoundscanGate[] gates;}
    [Serializable] public sealed class SoundscanReward {public int ep,type,amount;public string detail;}
    [Serializable] public sealed class SoundscanGate {public int ep,song,cost,grade=-1,difficulty=-1,decrypt=7;}
    [Serializable] public sealed class SoundscanChallenge {public int id,tier;public string description,shortDescription;}
    [Serializable] public sealed class SoundscanUnlock {public int map,ep;public bool encore;}
    [Serializable] public sealed class SoundscanPath {public int song,chart,challenge;}
    [Serializable] public sealed class SoundscanData
    {
        public int boostTickets,rerollTickets,arcadeTickets,medals,progressBoost,currencyBoost,ticketBoost,respecs;
        public int lastMap,lastDifficulty,lastPath,voidClears;
        public bool apocalypseKey,scarletQuest,arcadeChallenge;
        public int scarletQuestProgress;
        public string lastResult="";
        public List<string> titles=new List<string>();
        public List<SoundscanArcade> arcade=new List<SoundscanArcade>();
        public int[] viceUnlocks=new int[4];
    }
    [Serializable] public sealed class SoundscanArcade
    {
        public int difficulty,stage=1,ap,totalAp,heals,rerolls,vice;
        public double hp=100;
        public SoundscanPath[] paths;
        public bool rewardPending;
    }
    [Serializable] public sealed class ShopProgress
    {public int map,points,gate,reserve;public SoundscanPath[] paths;public List<int> claimed;}
    [Serializable] public sealed class LocalProfile
    {
        public int version=DefaultBindings.ProfileVersion;
        public string playerName="Player",profileTitle="Initiate";
        public int highestClass;
        public double rating;
        public float speed=5, offsetMs=0, volume=.7f;
        public string[] keys=DefaultBindings.CreateKeys();
        public bool hitParticles=true;
        public int judgementStyle=2,earlyLateMode=1;
        public bool showCombo=true,showJudgementCounts=false;
        public int topNumberMode=1;
        public bool showFcAcIndicator=true;
        public float laneBeamOpacity=.5f,visualOffsetMs=0;
        public bool gameplayGlow=true;
        public int backgroundParticles=1;
        public int noteSounds=0,gaugeMode=0,boostMode=0,sortType=0,pack=-1;
        public bool mirrorMode,sortReverse;
        public string lastFreeplaySong="";
        public int lastFreeplaySongDifficulty,lastFreeplayPrimary,lastFreeplaySecondary;
        public int minLevel=0,maxLevel=26;
        public long points,battery;
        public long pointsCapacity=10000,batteryCapacity=1000;
        public bool stargazersUnlocked;
        // Read old snapshots without treating review access as a purchase.
        public bool shopReviewAccess;
        public bool developerOptions;
        public double[] systemOptions;
        public string menuConfirm="Enter",menuCancel="Escape",restartKey="R";
        public List<string> localAchievements=new List<string>();
        public double Option(int id,double fallback=0)=>systemOptions!=null&&id>=0&&id<systemOptions.Length?systemOptions[id]:fallback;
        public float BgmVolume=>(float)Option(6,volume*100)/100;
        public float SoundEffectVolume=>(float)Option(7,volume*100)/100;
        public float NoteSoundVolume=>(float)Option(19,volume*100)/100;
        public int storyProgress;
        public long shopPointsSpent;
        public List<string> shopPurchases=new List<string>();
        public List<ShopProgress> shopSoundscanProgress=new List<ShopProgress>();
        public SoundscanData soundscan=new SoundscanData();
        public List<int> favourites=new List<int>();
        public List<BestRecord> records=new List<BestRecord>();
        public BestRecord Find(string key) => records.Find(r=>r.key==key);
        public void UpgradeDisplaySettings()
        {
            if(version<4)
            {
                topNumberMode=showCombo?1:0;
                showFcAcIndicator=true;laneBeamOpacity=.5f;visualOffsetMs=0;
            }
            if(version<5){gameplayGlow=true;backgroundParticles=1;}
            topNumberMode=Math.Max(0,Math.Min(6,topNumberMode));
            showCombo=topNumberMode!=0;
            laneBeamOpacity=float.IsNaN(laneBeamOpacity)?.5f:Math.Max(0,Math.Min(1,laneBeamOpacity));
            visualOffsetMs=float.IsNaN(visualOffsetMs)?0:Math.Max(-300,Math.Min(300,visualOffsetMs));
            backgroundParticles=Math.Max(0,Math.Min(3,backgroundParticles));
            if(version<6){pack=-1;minLevel=0;maxLevel=26;}
            shopReviewAccess=false;
            if(shopPurchases==null)shopPurchases=new List<string>();
            if(shopSoundscanProgress==null)shopSoundscanProgress=new List<ShopProgress>();
            if(soundscan==null)soundscan=new SoundscanData();
            if(soundscan.titles==null)soundscan.titles=new List<string>();
            if(soundscan.arcade==null)soundscan.arcade=new List<SoundscanArcade>();
            if(soundscan.viceUnlocks==null || soundscan.viceUnlocks.Length!=4)soundscan.viceUnlocks=new int[4];
            shopPointsSpent=Math.Max(0,shopPointsSpent);storyProgress=Math.Max(0,storyProgress);
            if(favourites==null)favourites=new List<int>();
            if(string.IsNullOrEmpty(playerName))playerName="Player";
            if(string.IsNullOrEmpty(profileTitle))profileTitle="Initiate";
            if(localAchievements==null)localAchievements=new List<string>();
            if(string.IsNullOrEmpty(menuConfirm))menuConfirm="Enter";
            if(string.IsNullOrEmpty(menuCancel)||menuCancel==menuConfirm)menuCancel="Escape";
            if(string.IsNullOrEmpty(restartKey))restartKey="R";
            highestClass=Math.Max(0,Math.Min(13,highestClass));
            if(double.IsNaN(rating) || double.IsInfinity(rating) || rating<0)rating=0;
            // Preserve balances earned before capacity support; never erase an
            // existing wallet when upgrading an older local profile.
            points=Math.Max(0,points);battery=Math.Max(0,battery);
            pointsCapacity=Math.Max(10000,Math.Max(pointsCapacity,points));
            batteryCapacity=Math.Max(1000,Math.Max(batteryCapacity,battery));
            noteSounds=Math.Max(0,Math.Min(4,noteSounds));gaugeMode=Math.Max(0,Math.Min(3,gaugeMode));
            boostMode=Math.Max(0,Math.Min(2,boostMode));sortType=Math.Max(0,Math.Min(5,sortType));
            lastFreeplaySong=lastFreeplaySong??"";
            lastFreeplaySongDifficulty=Math.Max(0,Math.Min(3,lastFreeplaySongDifficulty));
            lastFreeplayPrimary=Math.Max(0,Math.Min(3,lastFreeplayPrimary));
            lastFreeplaySecondary=Math.Max(0,Math.Min(3,lastFreeplaySecondary));
        }
    }
    public static class ProfileStore
    {
        public static string FilePath => Path.Combine(Application.persistentDataPath,"phase1-profile.json");
        public static LocalProfile Load(string path=null)
        {
            foreach(var candidate in path==null?ReadPaths():new[]{path,path+".bak"})
            {
                try
                {
                    if(!File.Exists(candidate)) continue;
                    var data=JsonUtility.FromJson<LocalProfile>(File.ReadAllText(candidate));
                    if(data==null || data.version<1 || data.version>DefaultBindings.ProfileVersion || data.records==null) continue;
                    data.keys=DefaultBindings.UpgradeKeys(data.keys,data.version);
                    if(data.version<2) data.hitParticles=true;
                    if(data.version<3)
                    {data.judgementStyle=2;data.earlyLateMode=1;data.showCombo=true;data.showJudgementCounts=false;}
                    data.judgementStyle=Mathf.Clamp(data.judgementStyle,0,3);
                    data.earlyLateMode=Mathf.Clamp(data.earlyLateMode,0,2);
                    data.UpgradeDisplaySettings();
                    data.version=DefaultBindings.ProfileVersion;
                    data.speed=float.IsNaN(data.speed)||float.IsInfinity(data.speed)?5:Mathf.Clamp(data.speed,1,20);
                    data.offsetMs=float.IsNaN(data.offsetMs)?0:Mathf.Clamp(data.offsetMs,-300,300);
                    data.volume=float.IsNaN(data.volume)?.7f:Mathf.Clamp01(data.volume);
                    return data;
                }
                catch(Exception e) { Debug.LogWarning("Profile read: "+e.Message); }
            }
            return new LocalProfile();
        }
        static IEnumerable<string> ReadPaths()
        {
            yield return FilePath;yield return FilePath+".bak";
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string legacy=Path.Combine(Directory.GetParent(local)?.FullName??local,"LocalLow","VisionStarchasers","visionstarchasers","phase1-profile.json");
            yield return legacy;yield return legacy+".bak";
            string config=Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if(string.IsNullOrEmpty(config))config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".config");
            legacy=Path.Combine(config,"unity3d","VisionStarchasers","visionstarchasers","phase1-profile.json");
            yield return legacy;yield return legacy+".bak";
        }
        public static void Save(LocalProfile data)
        {Save(data,FilePath);}
        public static void Save(LocalProfile data,string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+".tmp";
            File.WriteAllText(temp,JsonUtility.ToJson(data,true));
            if(File.Exists(path)) File.Replace(temp,path,path+".bak");
            else File.Move(temp,path);
        }
    }
}
