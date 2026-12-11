using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class ShopTests
{
    static int count;
    static void Check(bool value,string message){count++;if(!value)throw new Exception(message);}
    static void Main(string[] args)
    {
        var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        var shop=json.Deserialize<ShopCatalog>(File.ReadAllText(Path.Combine(args[0],"shop.json")));
        var songs=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(args[0],"catalog.json")));
        var packs=json.Deserialize<NativePackCatalog>(File.ReadAllText(Path.Combine(args[0],"packs.json"))).packs;
        Check(shop.products.Count(p=>p.kind==0)==55 && shop.products.Count(p=>p.kind==1)==25,"Native product coverage");
        Check(shop.products.Select(p=>p.key).Distinct().Count()==80,"Stable unique purchase keys");
        foreach(var p in shop.products){Check(p.cost>0,"Positive native cost "+p.key);if(p.kind==0)Check(songs.songs.Any(s=>s.id==p.songId),"Product references a real song");}
        var wave=shop.products.Single(p=>p.title=="Wavetapper");var outfit=shop.products.Single(p=>p.key=="portrait/satport");
        Check(wave.cost==250 && outfit.cost==2000,"Original fixture prices");
        var profile=new LocalProfile();int saves=0;Action<LocalProfile> save=p=>saves++;
        Check(ShopLogic.Purchase(profile,shop,wave.key,0,save)==PurchaseResult.Insufficient && profile.points==0 && saves==0,"Insufficient funds cannot mutate or save");
        profile.points=1000;
        Check(ShopLogic.Purchase(profile,shop,wave.key,0,save)==PurchaseResult.Purchased && profile.points==750 && profile.shopPointsSpent==250,"Buy debits real Points and records spend");
        Check(ShopLogic.Purchase(profile,shop,wave.key,0,save)==PurchaseResult.Owned && profile.points==750 && saves==1,"Double purchase cannot charge twice");
        var another=shop.products.First(p=>p.kind==0 && p.key!=wave.key && p.storyThreshold==0);
        Check(ShopLogic.Purchase(profile,shop,another.key,0,p=>{throw new IOException("disk full");})==PurchaseResult.SaveFailed && profile.points==750 && profile.shopPointsSpent==250 && !ShopLogic.Owned(profile,another),"Save failure rolls back ownership, balance and total spend");
        Check(ShopLogic.Purchase(profile,shop,"unknown",0,save)==PurchaseResult.Invalid && saves==1,"Unknown product rejected");
        Check(ShopLogic.Purchase(profile,shop,outfit.key,101,save)==PurchaseResult.Invalid,"Invalid discount rejected");
        var locked=shop.products.First(p=>p.kind==0 && p.storyThreshold==16);profile.points=10000;
        Check(ShopLogic.Purchase(profile,shop,locked.key,0,save)==PurchaseResult.Locked,"Chapter-locked product cannot be bought");
        profile.storyProgress=16;Check(ShopLogic.Available(profile,locked,shop),"Native chapter threshold unlocks eligibility");
        var scan=shop.products.First(p=>p.soundscanMap>0);Check(!ShopLogic.Available(profile,scan,shop),"Missing Soundscan progress stays locked");
        profile.shopSoundscanProgress.Add(new ShopProgress{map=scan.soundscanMap,points=scan.soundscanThreshold});Check(ShopLogic.Available(profile,scan,shop),"Native Soundscan threshold checked");
        var final=shop.products.Single(p=>p.requiresAllSongs);profile.storyProgress=34;profile.stargazersUnlocked=true;
        Check(!ShopLogic.Available(profile,final,shop),"Final item requires all other song purchases");
        foreach(var p in shop.products.Where(p=>p.kind==0 && p!=final))if(!profile.shopPurchases.Contains(p.key))profile.shopPurchases.Add(p.key);
        Check(ShopLogic.Available(profile,final,shop),"Final item unlocks after all native requirements");
        var fresh=new LocalProfile();ShopLogic.ApplyCatalog(songs,shop);var all=packs.Single(p=>p.key=="all");
        var waveSong=songs.songs.Single(s=>s.id==wave.songId);
        Check(NativeLibrary.Build(songs,fresh,all,0,3,false).Any(r=>songs.songs[r.song].id==wave.songId) && !NativeLibrary.IsPlayable(fresh,waveSong,waveSong.charts[0]),"Unpurchased Shop songs remain visible but cannot start");
        fresh.points=250;ShopLogic.Purchase(fresh,shop,wave.key,0,save);
        Check(NativeLibrary.Build(songs,fresh,all,0,3,false).Any(r=>songs.songs[r.song].id==wave.songId) && NativeLibrary.IsPlayable(fresh,waveSong,waveSong.charts[0]),"Successful purchase unlocks the existing visible charts");
        var legacy=new LocalProfile{version=6,points=16329,battery=1208};legacy.UpgradeDisplaySettings();
        Check(legacy.shopReviewAccess && legacy.points==16329 && legacy.battery==1208,"Legacy migration preserves review access and balances");
        Check(!new LocalProfile().shopReviewAccess,"New profiles use purchase progression");
        var copy=json.Deserialize<LocalProfile>(json.Serialize(fresh));copy.UpgradeDisplaySettings();
        Check(copy.points==0 && copy.shopPurchases.Contains(wave.key),"Wallet and ownership survive serialization");
        Check(ShopLogic.Price(wave,30)==175,"Native percentage rounding");
        for(int day=1;day<=28;day++)
        {
            var date=new DateTime(2026,12,day);int a,b;var one=ShopLogic.Daily(shop,fresh,date,out a);var two=ShopLogic.Daily(shop,fresh,date,out b);
            Check(one.key==two.key && a==b && ShopLogic.Available(fresh,one,shop),"Daily is stable and eligible");
            Check(date.DayOfWeek==DayOfWeek.Saturday?a>=25&&a<=50:a>=10&&a<=30,"Native daily discount range");
        }
        Console.WriteLine("PASS: "+count+" Shop product, pricing, transaction, rollback, unlock, migration, library and daily checks.");
    }
}
