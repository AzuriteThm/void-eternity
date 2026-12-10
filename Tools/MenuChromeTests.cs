using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class MenuChromeTests
{
    static int count;
    static void Check(bool yes,string message){count++;if(!yes)throw new Exception(message);}
    static void Near(double x,double y,string message)=>Check(Math.Abs(x-y)<1e-6,message);
    static void Main(string[] args)
    {
        var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        var catalog=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(args[0],"catalog.json")));
        var packs=json.Deserialize<NativePackCatalog>(File.ReadAllText(Path.Combine(args[0],"packs.json"))).packs;
        var profile=new LocalProfile();var all=packs.Single(p=>p.key=="all");var shatter=packs.Single(p=>p.key=="boundary-shatter");
        var main=NativeLibrary.Build(catalog,profile,all,0,3,false);var special=NativeLibrary.Build(catalog,profile,shatter,0,3,false);
        Check(main.Count==702 && main.All(r=>catalog.songs[r.song].category!="SHATTER"),"All Songs excludes the independent Shatter catalogue");
        Check(special.Count==21 && special.All(r=>catalog.songs[r.song].category=="SHATTER"),"Named pack selects all 21 Shatter entries without difficulty fallback");
        Check(catalog.songs[special[0].song].id==1001 && catalog.songs[special[2].song].id==1000,"Special pack preserves native order");
        Check(NativeLibrary.Build(catalog,profile,all,0,3,true).All(r=>catalog.songs[r.song].category!="SHATTER"),"Legacy hidden flag cannot replace a named pack");
        Check(catalog.songs.Single(s=>s.id==140).origin.url=="https://www.rotaeno.com/","Source Rotaeno link retained");
        foreach(var s in catalog.songs)foreach(var c in s.charts)Check(c.menuStats.Length==6 && c.menuStats.All(v=>!double.IsNaN(v)&&!double.IsInfinity(v)),"All displayed chart stats finite: "+c.file);
        var utf=catalog.songs.Single(s=>s.key=="utf").charts.Single(c=>c.difficulty=="FINALE");
        Check(MenuChromeLogic.TechRows(utf.menuStats)==5,"No gimmick weight shows five rows, independent of the visual modifier preview flag");
        Check(MenuChromeLogic.TechRows(new double[]{0,0,0,0,0,1})==6,"A positive gimmick weight adds the sixth row");
        var link=new SongOriginShortcut();link.Press("a","https://www.rotaeno.com/");Check(link.Release("a")=="https://www.rotaeno.com/","Shift tap resolves the current source URL");
        Check(link.Release("a")==null,"Link only fires once");link.Press("a","https://example.com/");link.Cancel();Check(link.Release("a")==null,"Shift chord cancels navigation");
        link.Press("a","https://example.com/");Check(link.Release("b")==null,"Selection changes cannot open the old URL");
        link.Press("a","file:///etc/passwd");Check(link.Release("a")==null,"Only source web links are accepted");
        foreach(int fps in new[]{30,60,240})
        {
            double pos=0;pos=MenuChromeLogic.PagePosition(pos,1,1.0/fps);Check(pos>0 && pos<1,"Page starts between both panels rather than flashing at "+fps);
            for(int n=1;n<fps/2;n++)pos=MenuChromeLogic.PagePosition(pos,1,1.0/fps);
            Check(pos>.998 && pos<=1,"Page settles at native .2 easing independent of frame rate");
        }
        Near(MenuChromeLogic.PagePosition(0,1,1.0/60),.2,"Original first step");
        int[] ac={100,0,0,0,0},fc={90,5,5,0,0},dead={90,0,0,0,1};
        var p0=PlayRewards.Calculate(1000000,12.5,180,ac,false,0,false);
        var p1=PlayRewards.Calculate(1000000,12.5,180,ac,false,1,false);
        var p2=PlayRewards.Calculate(1000000,12.5,180,ac,false,2,false);
        Near(p0.basePoints,Math.Round((Math.Pow(250,1.2)/20+25+27+20)*(90.0/44)*2.5,MidpointRounding.AwayFromZero),"Native ordinary point basis");
        Near(p0.baseBattery,5+Math.Pow(20,1.175)+10+5+10+15,"Native all-critical battery basis");
        Check(p1.points==p0.basePoints*2 && p2.points==p0.basePoints,"Point boost and battery boost use their separate native multipliers");
        Check(p2.battery==(long)Math.Round(p0.baseBattery*2,MidpointRounding.AwayFromZero),"Battery boost doubles battery income");
        Near(PlayRewards.Calculate(1000000,12.5,180,fc,false,0,false).baseBattery,p0.baseBattery-25,"FC omits AC and AC+ bonuses");
        Near(PlayRewards.Calculate(1000000,12.5,180,dead,true,0,false).baseBattery,p0.baseBattery-30,"Death cannot earn completion bonuses");
        Check(PlayRewards.Calculate(1000000,12.5,180,ac,false,0,true).points==0,"Review autoplay and preview branch gives no currency");
        Check(PlayRewards.Calculate(1000000,12.5,90,ac,false,0,false).points==0,"Native length factor begins at 90 seconds");
        profile.points=9999;profile.battery=999;PlayRewards.Credit(profile,p0);Check(profile.points==10000 && profile.battery==1000,"Fresh wallet caps match native starting capacities");
        profile.points=16329;profile.battery=1208;profile.UpgradeDisplaySettings();Check(profile.points==16329 && profile.battery==1208 && profile.pointsCapacity>=16329 && profile.batteryCapacity>=1208,"Migration preserves existing balances above the newly introduced base caps");
        var restored=json.Deserialize<LocalProfile>(json.Serialize(profile));restored.UpgradeDisplaySettings();Check(restored.points==profile.points && restored.battery==profile.battery,"Wallet survives serialization and settings migration");
        Console.WriteLine("PASS: "+count+" menu pack, native metadata, Shift gesture, page animation, rewards and wallet migration checks.");
    }
}
