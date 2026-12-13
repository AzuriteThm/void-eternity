using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class OptionsTests
{
    static int checks;
    static void Check(bool test,string label){checks++;if(!test)throw new Exception(label);}
    static void Main(string[] args)
    {
        var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        var catalog=json.Deserialize<SystemOptionCatalog>(File.ReadAllText(Path.Combine(args[0],"options.json")));
        Check(catalog.categories.Length==5&&catalog.options.Length==59,"Native catalog + developer extension");
        Check(catalog.categories[3].options.Last()==58,"Developer Mode placement");
        Check(catalog.categories[0].options.SequenceEqual(new[]{0,1,52,2,54,8,9,23,49}),"Video source order");
        Check(catalog.categories[1].options.SequenceEqual(new[]{5,6,7,18,19,20,27,57}),"Audio source order");
        var old=new LocalProfile{speed=7.3f,volume=.37f,offsetMs=24,visualOffsetMs=-13,judgementStyle=2,earlyLateMode=1,hitParticles=false,developerOptions=true};
        Check(catalog.Initialize(old),"Missing option array migrates");
        Check(Math.Abs(SystemOptionCatalog.Read(old,4)-7.3)<.0001&&Math.Abs(SystemOptionCatalog.Read(old,5)-37)<.0001,"Legacy speed/music retained");
        Check(SystemOptionCatalog.Read(old,11)==-24&&SystemOptionCatalog.Read(old,12)==-13,"Legacy timing sign migration");
        Check(old.developerOptions&&SystemOptionCatalog.Read(old,58)==1,"Existing developer setting retained");
        Check(old.hitParticles&&old.Option(23)==1,"Old no-particle setting maps to native reduced mode");
        Check(Math.Abs(old.BgmVolume-.37)<.0001&&Math.Abs(old.SoundEffectVolume-.37)<.0001,"Old shared volume seeds independent sliders");
        Check(!catalog.Initialize(old),"Migration is idempotent");
        foreach(var option in catalog.options)
        {
            Check(option.id>=0&&option.id<catalog.options.Length&&!string.IsNullOrEmpty(option.name),"Valid literal definition "+option.id);
            if(option.type>=2)continue;
            int count=option.type==0?option.values.Length:3;
            for(int i=0;i<count;i++)
            {
                double value=option.type==0?i:i==0?option.range[0]:i==1?option.defaultValue:option.range[1];
                SystemOptionCatalog.Write(old,option.id,value);
                Check(Math.Abs(SystemOptionCatalog.Read(old,option.id)-value)<.001,"Roundtrip setting "+option.id+" / "+i);
            }
        }
        SystemOptionCatalog.Write(old,5,11);SystemOptionCatalog.Write(old,6,22);SystemOptionCatalog.Write(old,7,33);SystemOptionCatalog.Write(old,19,44);
        Check(Math.Abs(old.volume-.11)<.001&&Math.Abs(old.BgmVolume-.22)<.001&&Math.Abs(old.SoundEffectVolume-.33)<.001&&Math.Abs(old.NoteSoundVolume-.44)<.001,"Volume buses do not overwrite one another");
        var copy=json.Deserialize<LocalProfile>(json.Serialize(old));
        Check(copy.systemOptions.SequenceEqual(old.systemOptions)&&copy.developerOptions==old.developerOptions,"Profile data roundtrip");
        copy.systemOptions[54]=double.NaN;copy.systemOptions[33]=99;catalog.Initialize(copy);
        Check(copy.Option(54)==100&&copy.Option(33)==3,"Invalid numeric preferences sanitize to source ranges");
        Check(catalog.options[31].key=="autoplay"&&catalog.options[33].key=="access_currencymultiplier"&&catalog.options[30].name=="User Manual","Action and accessibility indices match literal source definitions");
        var songs=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(args[0],"catalog.json")));
        var shop=json.Deserialize<ShopCatalog>(File.ReadAllText(Path.Combine(args[0],"shop.json")));
        ShopLogic.ApplyCatalog(songs,shop);SoundscanLogic.ApplyCatalog(songs,json.Deserialize<SoundscanCatalog>(File.ReadAllText(Path.Combine(args[0],"soundscan.json"))));
        var access=new LocalProfile{points=2199,battery=87};catalog.Initialize(access);
        string beforeAccess=json.Serialize(access);
        var shopSong=songs.songs.Single(s=>s.key=="options");var scanSong=songs.songs.Single(s=>s.id==133);
        Check(!NativeLibrary.IsPlayable(access,shopSong,shopSong.charts[0])&&!NativeLibrary.IsPlayable(access,scanSong,scanSong.charts[0]),"Fresh profile really has Shop and Soundscan locks");
        SystemOptionCatalog.Write(access,37,1);
        Check(NativeLibrary.IsPlayable(access,shopSong,shopSong.charts[0])&&NativeLibrary.IsPlayable(access,scanSong,scanSong.charts[0]),"Unlock All Songs grants temporary play permission for unpurchased and Soundscan songs");
        Check(!ShopLogic.SongOwned(access,shopSong)&&!SoundscanLogic.SongUnlocked(access,scanSong,scanSong.charts[0]),"Temporary permission does not become ownership or earned Soundscan unlocks");
        var pool=SoundscanLogic.Pool(songs,access,true);
        Check(pool.Any(r=>r.song==shopSong.id)&&pool.Any(r=>r.song==scanSong.id),"Soundscan pools use the same temporary access without awarding EP");
        Check(!ShopLogic.Available(access,new ShopProduct{storyThreshold=16},shop),"Temporary play access does not fake story progress for Shop purchases");
        var savedAccess=json.Deserialize<LocalProfile>(json.Serialize(access));
        Check(savedAccess.Option(37)==1&&NativeLibrary.IsPlayable(savedAccess,scanSong,scanSong.charts[0]),"The preference survives a save/reload without rewriting unlocks");
        var timed=songs.songs.Single(s=>s.id==130);
        Check(!NativeLibrary.HasTemporaryAccess(access,timed,timed.charts[0],1768031999)&&NativeLibrary.HasTemporaryAccess(access,timed,timed.charts[0],1768032000),"STARCRASHERS respects the source accessibility release timestamp");
        SystemOptionCatalog.Write(access,37,0);
        Check(!NativeLibrary.IsPlayable(access,shopSong,shopSong.charts[0])&&!NativeLibrary.IsPlayable(access,scanSong,scanSong.charts[0]),"Disabling temporary access reinstates both original locks");
        Check(json.Serialize(access)==beforeAccess,"A full on/off cycle leaves all story, Soundscan, Shop, wallet and score data unchanged");
        SystemOptionCatalog.Write(access,37,1);
        var stargazers=songs.songs.Single(s=>s.id==106);var crimson=songs.songs.Single(s=>s.id==180);var chimaera=songs.songs.Single(s=>s.id==193);
        Check(NativeLibrary.IsPlayable(access,stargazers,stargazers.charts[0])&&!NativeLibrary.IsPlayable(access,stargazers,stargazers.charts.Single(c=>NativeLibrary.Slot(c)==3)),"STARGAZERS base access does not bypass its Class 13 Encore gate");
        access.highestClass=13;Check(NativeLibrary.IsPlayable(access,stargazers,stargazers.charts.Single(c=>NativeLibrary.Slot(c)==3)),"Class 13 enables the special Encore independently");
        Check(!NativeLibrary.IsPlayable(access,crimson,crimson.charts.Single(c=>NativeLibrary.Slot(c)==3)),"Scarlet Death remains behind its independent quest completion gate");
        access.soundscan.scarletQuest=true;Check(!NativeLibrary.IsPlayable(access,crimson,crimson.charts.Single(c=>NativeLibrary.Slot(c)==3)),"Receiving the Scarlet quest does not count as completing all four stages");
        access.soundscan.scarletQuestProgress=4;Check(NativeLibrary.IsPlayable(access,crimson,crimson.charts.Single(c=>NativeLibrary.Slot(c)==3)),"The completed Scarlet quest enables its special Backstage");
        Check(!NativeLibrary.IsPlayable(access,chimaera,chimaera.charts.Single(c=>NativeLibrary.Slot(c)==3)),"Era Chimaera retains its independent 7000 EP visibility gate");
        access.shopSoundscanProgress.Add(new ShopProgress{map=20,points=7000});Check(NativeLibrary.IsPlayable(access,chimaera,chimaera.charts.Single(c=>NativeLibrary.Slot(c)==3)),"The source Chimaera threshold permits temporary access after 7000 actual EP");
        Console.WriteLine("PASS: "+checks+" native settings metadata/migration/value checks.");
    }
}
