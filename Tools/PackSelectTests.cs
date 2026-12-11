using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

class PackSelectTests
{
    static int checks;
    static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
    static void Main(string[] args)
    {
        string root=args[0];var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        var catalog=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(root,"catalog.json")));
        var packs=json.Deserialize<NativePackCatalog>(File.ReadAllText(Path.Combine(root,"packs.json"))).packs;
        var shop=json.Deserialize<ShopCatalog>(File.ReadAllText(Path.Combine(root,"shop.json")));ShopLogic.ApplyCatalog(catalog,shop);
        var profile=new LocalProfile();var alpha=Array.Find(packs,p=>p.key=="cha");
        Check(Array.FindIndex(packs,p=>p.key=="boundary-shatter")==Array.FindIndex(packs,p=>p.key=="favourites")+1,"Boundary placement");
        foreach(var p in packs)
        {Check(!string.IsNullOrEmpty(p.description),"Description: "+p.key);Check(p.color1!=0 || p.color2!=0,"Palette: "+p.key);}
        Check(alpha.name=="Chapter Alpha / NEUTRON:HEXIMA","Full source Alpha label");
        var summary=PackSelectLogic.Summarize(catalog,profile,alpha,2,2);
        Check(summary.charts==15 && summary.score==0 && summary.fullCombos==0 && summary.allCriticals==0,"Unplayed Alpha summary");
        for(int i=0;i<2;i++)
        {
            var song=Array.Find(catalog.songs,s=>s.id==alpha.songs[i]);var chart=Array.Find(song.charts,c=>c.menuSlot==2);
            profile.records.Add(new BestRecord{key=NativeLibrary.RecordKey(song,chart,false),score=i==0?306636:1000000,fullCombo=i==0,allCritical=i==1});
            profile.records.Add(new BestRecord{key=NativeLibrary.RecordKey(song,chart,true),score=999999});
        }
        summary=PackSelectLogic.Summarize(catalog,profile,alpha,2,2);
        Check(summary.score==1306636 && summary.fullCombos==2 && summary.allCriticals==1,"Actual records aggregate; AC counts as FC; mirror bank excluded");
        profile.minLevel=profile.maxLevel=22;profile.sortType=4;profile.sortReverse=true;
        var filtered=PackSelectLogic.Summarize(catalog,profile,alpha,2,2);
        Check(filtered.charts==15 && filtered.score==summary.score,"Pack totals independent of list level filter and artist expansion");
        Check(PackSelectLogic.Summarize(catalog,profile,alpha,0,2).charts==45,"Three-difficulty range");
        Check(PackSelectLogic.Summarize(catalog,profile,alpha,3,3).charts==15,"Source encore-only counters fall back to Finale where no Encore exists");
        var collection=Array.Find(packs,p=>p.key=="single");Check(collection.songs.Length==55,"Source dynamically appended Shop products");
        Check(PackSelectLogic.Summarize(catalog,profile,collection,2,2).charts==55,"Pack denominator includes all source members");
        profile.minLevel=0;profile.maxLevel=26;profile.sortType=0;
        var collectionRows=NativeLibrary.Build(catalog,profile,collection,2,2,false);
        Check(collectionRows.Count==55 && collectionRows.All(r=>!NativeLibrary.IsPlayable(profile,catalog.songs[r.song],catalog.songs[r.song].charts[r.chart])),"All 55 Shop cards are visible with purchase locks");
        profile.shopPurchases.Add(shop.products.First(p=>p.kind==0).key);
        collectionRows=NativeLibrary.Build(catalog,profile,collection,2,2,false);
        Check(collectionRows.Count==55 && collectionRows.Count(r=>NativeLibrary.IsPlayable(profile,catalog.songs[r.song],catalog.songs[r.song].charts[r.chart]))==1,"Purchase unlocks one card without removing or adding rows");
        var favorites=Array.Find(packs,p=>p.key=="favourites");Check(PackSelectLogic.Summarize(catalog,profile,favorites,2,2).charts==0,"Empty Favorites");
        profile.favourites.Add(alpha.songs[0]);Check(PackSelectLogic.Summarize(catalog,profile,favorites,2,2).score==306636,"Favorites summary reads current membership");
        var shatter=Array.Find(packs,p=>p.key=="boundary-shatter");
        for(int a=0;a<4;a++)for(int b=0;b<4;b++)Check(PackSelectLogic.Summarize(catalog,profile,shatter,a,b).charts==21,"Independent Shatter chart count");
        Console.WriteLine("PASS: "+checks+" pack membership, metadata, record aggregation, difficulty, filters and ownership checks.");
    }
}
