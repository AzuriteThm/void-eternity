using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class SoundscanTests
{
    static int checks;
    static void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
    static void Main(string[] args)
    {
        var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};string root=args[0];
        var data=json.Deserialize<SoundscanCatalog>(File.ReadAllText(Path.Combine(root,"soundscan.json")));
        var catalog=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(root,"catalog.json")));
        var shop=json.Deserialize<ShopCatalog>(File.ReadAllText(Path.Combine(root,"shop.json")));
        ShopLogic.ApplyCatalog(catalog,shop);SoundscanLogic.ApplyCatalog(catalog,data);
        CheckVisibleLocks(json,root,catalog,shop);
        CheckDeveloperProgress(json,data,catalog);
        CheckRewardCaptions(data,catalog);
        CheckStagePreviewGates(data,catalog);
        foreach(var map in data.maps)foreach(var gate in map.gates)
        {
            var song=Array.Find(catalog.songs,s=>s.id==gate.song);
            for(int preferred=0;preferred<4;preferred++)
            {
                int actual=NativeLibrary.Slot(song.charts[SoundscanLogic.GateChart(song,preferred)]);
                if(Array.Exists(song.charts,c=>NativeLibrary.Slot(c)==preferred))Check(actual==preferred,"Gate retains an available difficulty");
                else if(preferred==3 && Array.Exists(song.charts,c=>NativeLibrary.Slot(c)==2))Check(actual==2,"Gate without Encore falls back to Finale instead of Opening");
                else Check(song.charts.Any(c=>NativeLibrary.Slot(c)==actual),"Gate fallback always selects an actual chart");
            }
        }
        Check(Math.Abs(SoundscanLogic.MapScroll(0,30,1/60.0)-3)<1e-8,"Map selection uses the source 0.1 per-frame easing");
        double[] scrolls=new double[3];int[] fps={30,60,144};for(int i=0;i<3;i++)for(int f=0;f<fps[i];f++)scrolls[i]=SoundscanLogic.MapScroll(scrolls[i],30,1.0/fps[i]);
        Check(scrolls.Max()-scrolls.Min()<1e-8,"Map selection easing is frame-rate independent");
        Check(SoundscanLogic.MapSlideY(0,true)==180 && SoundscanLogic.MapSlideY(.75,true)==0 && SoundscanLogic.MapSlideY(.375,true)==45,"Route entry follows the source 45-frame EaseOutQuad");
        Check(SoundscanLogic.MapSlideY(0,false)==0 && SoundscanLogic.MapSlideY(.75,false)==180,"Route exit returns below the screen");
        Check(SoundscanLogic.MapLayerAlpha(0,true)==1 && Math.Abs(SoundscanLogic.MapLayerAlpha(.5,true))<1e-8 && SoundscanLogic.MapLayerAlpha(.5,false)==1,"Map layer fades with source sine easing");
        Check(data.order.Length==18 && data.maps.Length==21 && data.challenges.Length==31,"All source v2 maps and challenges");
        Check(data.maps[1].maxEp==30000 && data.maps[4].maxEp==18000 && data.maps[19].maxEp==28000,"Caps follow last reward, not the unused constructor argument");
        foreach(int id in data.order)
        {
            var map=data.maps[id];var p=new LocalProfile();var progress=SoundscanLogic.MapProgress(p,map);
            SoundscanLogic.GeneratePaths(catalog,p,map,progress,new Random(id));
            Check(progress.paths.Length==12,"Twelve paths: "+map.name);
            foreach(var path in progress.paths)
            {var song=Array.Find(catalog.songs,s=>s.id==path.song);Check(SoundscanLogic.SongUnlocked(p,song,song.charts[path.chart]),"Paths cannot use locked Soundscan rewards");Check(song.category!="SHATTER" && song.charts[path.chart].constant<16.5,"Normal map pool excludes Shatter and 16.5+");}
            int loops=0;
            while(progress.points<map.maxEp && loops++<100)
            {
                var gate=SoundscanLogic.Gate(map,progress);
                if(gate!=null)
                {int before=progress.gate;SoundscanLogic.Advance(p,map,progress,100,true);Check(progress.gate==before+1,"Gate advances once");}
                else SoundscanLogic.Advance(p,map,progress,1000000);
            }
            Check(progress.points==map.maxEp && progress.claimed.Count==map.rewards.Length,"Every reward reachable exactly once: "+map.name);
            long points=p.points,battery=p.battery,pc=p.pointsCapacity,bc=p.batteryCapacity;int medals=p.soundscan.medals,tickets=p.soundscan.boostTickets;
            Check(SoundscanLogic.Advance(p,map,progress,1000).Count==0 && p.points==points && p.battery==battery && p.pointsCapacity==pc && p.batteryCapacity==bc && p.soundscan.medals==medals && p.soundscan.boostTickets==tickets,"No duplicate rewards on re-entry: "+map.name);
            Check(p.storyProgress==0,"Soundscan cannot invent story progress");
        }
        foreach(int id in data.order)foreach(var r in data.maps[id].rewards.Where(r=>r.type==4 || r.type==10))
        {
            var song=Array.Find(catalog.songs,s=>s.id==r.amount);var p=new LocalProfile();
            var affected=Array.Find(song.charts,c=>r.type==4 || NativeLibrary.Slot(c)==3);if(affected==null)throw new Exception("Reward chart missing");
            Check(!SoundscanLogic.SongUnlocked(p,song,affected),"Reward locked initially: "+song.key);
            foreach(var rule in song.soundscanUnlocks)p.shopSoundscanProgress.Add(new ShopProgress{map=rule.map,points=rule.ep-1});
            // Other required base/encore rules can coexist, but crossing all of them must unlock.
            Check(!SoundscanLogic.SongUnlocked(p,song,affected),"Exact lower boundary: "+song.key);
            foreach(var rule in song.soundscanUnlocks)p.shopSoundscanProgress.Find(m=>m.map==rule.map).points=Math.Max(SoundscanLogic.Progress(p,rule.map),rule.ep);
            Check(SoundscanLogic.SongUnlocked(p,song,affected),"Exact earned boundary: "+song.key);
        }
        var intro=new LocalProfile();var ip=SoundscanLogic.MapProgress(intro,data.maps[0]);
        SoundscanLogic.Advance(intro,data.maps[0],ip,9500);
        Check(ip.points==9000 && ip.reserve==500 && ip.gate==0,"EP stops at gate and overflow is reserved");
        var bad=SoundscanLogic.Earnings(800000,new[]{0,0,0,0,1},false,false,1,0,0,SoundscanLogic.Gate(data.maps[0],ip));
        Check(bad.gateFailed && bad.total==0,"Gate score failure earns zero EP");
        SoundscanLogic.Advance(intro,data.maps[0],ip,100,true);Check(ip.points==9600 && ip.reserve==0 && ip.gate==1,"Passing gate restores reserved EP");
        int[] scores={600000,700000,800000,900000,1000000,1010000},bases={60,70,56,162,317,335};
        for(int i=0;i<scores.Length;i++)Check(SoundscanLogic.Earnings(scores[i],new[]{0,0,0,0,1},false,false,1,0,0,null).total==bases[i],"Source score EP algorithm "+scores[i]);
        var ep=SoundscanLogic.Earnings(1010000,new[]{100,0,0,0,0},false,false,2,3,20,null);
        Check(ep.basis==425 && ep.path==425 && ep.boost==680 && ep.total==3060,"AC+, route, ticket and medal multipliers");
        Check(SoundscanLogic.Earnings(1010000,new[]{100,0,0,0,0},false,true,2,3,20,null).total==0,"Review autoplay cannot grant EP");
        var ticketsProfile=new LocalProfile{points=10000};Check(SoundscanLogic.BuyTickets(ticketsProfile,3) && ticketsProfile.points==6800 && ticketsProfile.soundscan.boostTickets==10,"Ticket exchange exact price");
        Check(SoundscanLogic.BuyTickets(ticketsProfile,6) && ticketsProfile.soundscan.rerollTickets==5,"Reroll bundle");
        Check(SoundscanLogic.BuyTickets(ticketsProfile,7) && ticketsProfile.soundscan.arcadeTickets==1,"Arcade Ticket purchase");
        var upgrade=new LocalProfile{points=10000};upgrade.soundscan.medals=50;
        for(int i=0;i<20;i++)Check(SoundscanLogic.Upgrade(upgrade,0),"Progress medal allocation");
        Check(!SoundscanLogic.Upgrade(upgrade,0),"Progress medals capped at 20");
        for(int i=0;i<3;i++)Check(SoundscanLogic.Upgrade(upgrade,2),"Ticket medal allocation");
        Check(!SoundscanLogic.Upgrade(upgrade,2),"Extra tickets capped at 3");
        Check(SoundscanLogic.Upgrade(upgrade,3) && upgrade.points==8500 && SoundscanLogic.FreeMedals(upgrade.soundscan)==50 && SoundscanLogic.RespecCost(upgrade.soundscan)==2000,"Respec refunds allocations and increases next price");
        var current=new LocalProfile{points=10000};current.soundscan.currencyBoost=20;
        var counts=new[]{100,0,0,0,0};var reward=PlayRewards.Calculate(1010000,10,180,counts,false,1,false,20);var basic=PlayRewards.Calculate(1010000,10,180,counts,false,1,false);
        Check(reward.battery==basic.battery && Math.Abs(reward.points-basic.points*1.5)<=1,"Currency medals add to the boosted currency only");
        foreach(var outfit in shop.products.Where(p=>p.soundscanMap>0))
        {var p=new LocalProfile();Check(!ShopLogic.Available(p,outfit,shop),"Outfit initially locked");p.shopSoundscanProgress.Add(new ShopProgress{map=outfit.soundscanMap,points=outfit.soundscanThreshold});Check(ShopLogic.Available(p,outfit,shop),"Real map progress unlocks outfit: "+outfit.key);}
        var half=new DecryptionGauge(4,2,0,50);half.Judge(Judgement.ACritical);Check(Math.Abs(half.Health-50.25)<1e-6,"Half gauge gain challenge");
        var doubled=new DecryptionGauge(4,1);doubled.Judge(Judgement.Failed);Check(Math.Abs(doubled.Health-64)<1e-6,"Double gauge loss challenge");
        var ultimate=new DecryptionGauge(5);ultimate.Judge(Judgement.Critical);Check(!ultimate.Failed,"ULTIMATE-X permits CRIT");ultimate.Judge(Judgement.Great);Check(ultimate.Failed,"ULTIMATE-X fails below CRIT");
        var arc=new DecryptionGauge(7,0,2,50);arc.Judge(Judgement.Failed);Check(Math.Abs(arc.Health-42.5)<1e-6,"Arcade carries health and vice damage");
        var normal=new RhythmSession(new[]{new NoteData{kind=0,lane=0,time=1}});normal.Press(0,1.03);Check(normal.Counts[0]==1,"Default timing unchanged");
        var tight=new RhythmSession(new[]{new NoteData{kind=0,lane=0,time=1}}){TimingScale=.5};tight.Press(0,1.03);Check(tight.Counts[1]==1,"Challenge timing windows applied to actual input");
        Check(TitleMarquee.Offset(100,145,10)==0 && TitleMarquee.Offset(200,145,1)==0 && Math.Abs(TitleMarquee.Offset(200,145,2.25)-18)<1e-6,"Marquee keeps short titles still and pauses before scrolling");
        Check(Math.Abs(TitleMarquee.Offset(200,145,5)-55)<1e-6 && TitleMarquee.Offset(200,145,7)<55,"Marquee reaches the end, holds and returns");
        var voidProfile=new LocalProfile();Check(!SoundscanLogic.VoidOpen(voidProfile,data),"Void initially hidden");
        foreach(int id in data.order)voidProfile.shopSoundscanProgress.Add(new ShopProgress{map=id,points=data.maps[id].maxEp});
        Check(SoundscanLogic.VoidOpen(voidProfile,data),"Completed maps do not prevent Void entry");
        var migrated=new LocalProfile();migrated.shopSoundscanProgress.Add(new ShopProgress{map=0,points=10000});long cap=migrated.batteryCapacity;
        var migratedMap=SoundscanLogic.MapProgress(migrated,data.maps[0]);SoundscanLogic.Advance(migrated,data.maps[0],migratedMap,0);Check(migrated.batteryCapacity==cap,"Existing progress migration cannot re-award currency or capacity");
        Check(migratedMap.points==10000 && migratedMap.gate==1,"Legacy map/points snapshots preserve earned EP beyond an earlier gate");
        Console.WriteLine("PASS: "+checks+" Soundscan map, reward, gate, unlock, wallet, challenge and marquee checks.");
    }
    static void CheckVisibleLocks(JavaScriptSerializer json,string root,Catalog catalog,ShopCatalog shop)
    {
        var packs=json.Deserialize<NativePackCatalog>(File.ReadAllText(Path.Combine(root,"packs.json"))).packs;
        var locked=new LocalProfile();var unlocked=new LocalProfile();
        foreach(var product in shop.products.Where(p=>p.kind==0))unlocked.shopPurchases.Add(product.key);
        foreach(var song in catalog.songs)foreach(var rule in song.soundscanUnlocks)
        {
            var progress=unlocked.shopSoundscanProgress.Find(m=>m.map==rule.map);
            if(progress==null){progress=new ShopProgress{map=rule.map};unlocked.shopSoundscanProgress.Add(progress);}
            progress.points=Math.Max(progress.points,rule.ep);
        }
        var scanSongs=catalog.songs.Where(s=>s.soundscanUnlocks.Length>0).ToArray();
        foreach(var song in scanSongs)
        {
            locked.favourites.Add(song.id);unlocked.favourites.Add(song.id);
            foreach(var chart in song.charts)
            {
                bool scanLock=!SoundscanLogic.SongUnlocked(locked,song,chart);
                bool shopLock=!string.IsNullOrEmpty(song.shopKey);
                Check(NativeLibrary.IsPlayable(locked,song,chart)==(!scanLock && !shopLock),"Only affected difficulties are masked: "+song.key+"/"+chart.difficulty);
                if(scanLock && !shopLock)Check(NativeLibrary.LockHint(locked,song,chart)=="Unlock in Soundscan","Original Soundscan lock hint");
                Check(NativeLibrary.IsPlayable(unlocked,song,chart),"Earned base/Encore threshold removes the lock: "+song.key+"/"+chart.difficulty);
            }
        }
        foreach(string packKey in new[]{"all","favourites","single"})
        for(int sort=0;sort<=5;sort++)for(int reverse=0;reverse<2;reverse++)for(int diff=0;diff<5;diff++)
        {
            locked.sortType=unlocked.sortType=sort;locked.sortReverse=unlocked.sortReverse=reverse==1;
            var pack=packs.Single(p=>p.key==packKey);int lo=diff==4?0:diff,hi=diff==4?3:diff;
            var before=NativeLibrary.Build(catalog,locked,pack,lo,hi,false);var after=NativeLibrary.Build(catalog,unlocked,pack,lo,hi,false);
            Check(before.Select(r=>r.song+"/"+r.chart+"/"+r.artist).SequenceEqual(after.Select(r=>r.song+"/"+r.chart+"/"+r.artist)),"Unlocking preserves membership and order: "+packKey+" sort="+sort+" reverse="+reverse+" difficulty="+diff);
        }
        var all=packs.Single(p=>p.key=="all");var rows=NativeLibrary.Build(catalog,locked,all,0,3,false);
        foreach(var song in scanSongs)foreach(var chart in song.charts.Where(c=>!SoundscanLogic.SongUnlocked(locked,song,c)))
            Check(rows.Any(r=>catalog.songs[r.song]==song && song.charts[r.chart]==chart),"Locked chart remains in All Songs: "+song.key+"/"+chart.difficulty);
        var shopSong=catalog.songs.First(s=>s.shopKey==shop.products.First(p=>p.kind==0).key);
        Check(NativeLibrary.LockHint(locked,shopSong,shopSong.charts[0])=="Purchase from the shop","Original Shop lock hint");
        locked.shopReviewAccess=true;Check(!NativeLibrary.IsPlayable(locked,shopSong,shopSong.charts[0]),"Legacy Shop review flag cannot bypass real ownership");
        foreach(var song in catalog.songs.Where(s=>s.category=="SHATTER"))Check(NativeLibrary.IsPlayable(locked,song,song.charts[0]),"Shatter stays independent of normal unlocks");
        var pool=SoundscanLogic.Pool(catalog,new LocalProfile{shopReviewAccess=true},true);
        Check(pool.All(r=>{var s=catalog.songs.Single(t=>t.id==r.song);return NativeLibrary.IsPlayable(new LocalProfile(),s,s.charts[r.chart]);}),"Visible library locks do not leak into random Soundscan routes");
    }
    static void CheckStagePreviewGates(SoundscanCatalog data,Catalog catalog)
    {
        Check(SoundscanLogic.ReviewRun(false,false,true,null) && SoundscanLogic.ReviewRun(false,true,true,null),"Ordinary stage-preview play and developer clears still cannot grant Soundscan rewards");
        int affected=0;
        foreach(var map in data.maps)for(int index=0;index<map.gates.Length;index++)
        {
            var gate=map.gates[index];var song=catalog.songs.Single(s=>s.id==gate.song);
            foreach(var chart in song.charts.Where(c=>c.noteMechanicsOnly && (gate.difficulty<0 || NativeLibrary.Slot(c)==gate.difficulty)))
            {
                affected++;
                foreach(bool developer in new[]{false,true})
                {
                    bool review=SoundscanLogic.ReviewRun(false,developer,true,gate);
                    var ep=SoundscanLogic.Earnings(1010000,new[]{100,0,0,0,0},false,review,1,0,0,gate);
                    Check(!ep.gateFailed && ep.total>0,"Required stage-preview Gate accepts a qualifying non-review result: "+song.title+"/"+chart.difficulty);
                    var profile=new LocalProfile();var progress=SoundscanLogic.MapProgress(profile,map);progress.points=gate.ep;progress.gate=index;progress.reserve=487;
                    SoundscanLogic.Advance(profile,map,progress,ep.total,!ep.gateFailed);
                    Check(progress.gate==index+1 && progress.points==Math.Min(index+1<map.gates.Length?map.gates[index+1].ep:map.maxEp,gate.ep+487+ep.total) && progress.reserve==0,"Stage-preview Gate applies earned EP and restores overflow once");
                }
                Check(SoundscanLogic.ReviewRun(true,false,true,gate) && !SoundscanLogic.ReviewRun(true,true,true,gate),"F8 remains review-only at a required Gate unless the explicit three-Tab developer completion is used");
                var failed=SoundscanLogic.Earnings(1010000,new[]{100,0,0,0,0},true,false,1,0,0,gate);
                Check(failed.gateFailed && failed.total==0,"Required preview Gate still rejects a failed gauge");
                if(gate.grade>=0)
                {
                    var low=SoundscanLogic.Earnings(1,new[]{0,0,0,0,1},false,false,1,0,0,gate);
                    Check(low.gateFailed && low.total==0,"Required preview Gate still enforces its score grade");
                }
            }
        }
        Check(affected>0,"Actual imported Gate data includes required stage-preview charts");
    }
    static void CheckRewardCaptions(SoundscanCatalog data,Catalog catalog)
    {
        var headings=new System.Collections.Generic.Dictionary<int,string>{{0,"Gained batteries!"},{1,"Gained Boost Tickets!"},{2,"Gained medals!"},{3,"Unlocked a new title!"},{4,"Unlocked a new song!"},{5,"Points MAX expanded!"},{6,"Battery MAX expanded!"},{7,"Unlocked Apocalypse Challenge!"},{10,"Unlocked a new encore!"}};
        var random=new Random(20261212);int count=0;
        foreach(var reward in data.maps.SelectMany(m=>m.rewards))
        {
            var text=SoundscanLogic.RewardCaption(catalog,data,reward,random);count++;
            Check(text.Length==2 && !string.IsNullOrEmpty(text[0]) && !string.IsNullOrEmpty(text[1]),"Every actual reward has both visible caption lines");
            if(reward.type==12)continue;
            Check(text[0]==headings[reward.type],"Reward heading matches native wording for type "+reward.type);
            string detail=reward.type==0?"+"+reward.amount+"B":reward.type==1?"+"+reward.amount+" tickets":reward.type==2?"+"+reward.amount+" medals":
                reward.type==3?data.titles.Single(t=>t.key==reward.detail).name:reward.type==4 || reward.type==10?catalog.songs.Single(s=>s.id==reward.amount).title:
                reward.type==7?"You may find it in Betweenspace.":"+"+reward.amount;
            Check(text[1]==detail,"Reward detail uses its actual amount, display title or song name");
        }
        Check(count==178 && data.maps.SelectMany(m=>m.rewards).Select(r=>r.type).Distinct().Count()==10,"All 178 rewards across ten native popup types are checked");
        var secret=new SoundscanReward{type=12,amount=1};var variations=new System.Collections.Generic.HashSet<string>();
        for(int i=0;i<50;i++)
        {
            var text=SoundscanLogic.RewardCaption(catalog,data,secret,random);variations.Add(text[0]);
            Check(text[0].StartsWith("Unlocked ") && text[0].EndsWith("!") && text[1].StartsWith("You may find it in ") && text[1].EndsWith("."),"Hidden reward keeps both native sentence patterns");
            string a=text[0].Substring(9,text[0].Length-10),b=text[1].Substring(19,text[1].Length-20);
            Func<string,int> decode=s=>int.Parse(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(s.PadRight((s.Length+3)/4*4,'='))));
            int first=decode(a),second=decode(b);
            Check(!a.Contains("=") && !b.Contains("=") && first>=10000000 && first<=50000000 && second>=100000 && second<=500000,"Hidden hint uses padding-free base64 within the two original random ranges");
        }
        Check(variations.Count>40,"Hidden reward text changes with the visual random stream");
    }
    static void CheckDeveloperProgress(JavaScriptSerializer json,SoundscanCatalog data,Catalog catalog)
    {
        var disabled=new LocalProfile();string before=json.Serialize(disabled);
        Check(SoundscanLogic.DeveloperAdvance(disabled,data.maps[0]).Count==0 && json.Serialize(disabled)==before,"Developer shortcut defaults off and cannot mutate normal progress");
        foreach(int id in data.order)
        {
            var p=new LocalProfile{developerOptions=true};var map=data.maps[id];var progress=SoundscanLogic.MapProgress(p,map);
            for(int step=0;progress.points<map.maxEp;step++)
            {
                int previous=progress.points;SoundscanLogic.DeveloperAdvance(p,map);
                Check(progress.points==Math.Min(map.maxEp,previous+500),"Each developer press advances exactly 500 EP through gates: "+map.name);
                Check(progress.reserve==0 && p.storyProgress==0 && p.records.Count==0 && p.shopPurchases.Count==0,"Developer progress cannot invent grades, purchases or story progress");
            }
            Check(progress.claimed.Count==map.rewards.Length,"Developer shortcut uses every real reward in the normal ledger: "+map.name);
            var copy=json.Deserialize<LocalProfile>(json.Serialize(p));string complete=json.Serialize(copy);SoundscanLogic.DeveloperAdvance(copy,map);
            Check(json.Serialize(copy)==complete,"Completed map cannot duplicate rewards after reload: "+map.name);
        }
        var intro=new LocalProfile{developerOptions=true};var song=catalog.songs.Single(s=>s.id==133);
        for(int i=0;i<14;i++)SoundscanLogic.DeveloperAdvance(intro,data.maps[0]);
        Check(!SoundscanLogic.SongUnlocked(intro,song,song.charts[0]),"Fourteen presses stop before the first song threshold");
        SoundscanLogic.DeveloperAdvance(intro,data.maps[0]);Check(SoundscanLogic.SongUnlocked(intro,song,song.charts[0]),"Fifteenth press grants the real Intro song unlock");
        var reserved=new LocalProfile{developerOptions=true};var atGate=SoundscanLogic.MapProgress(reserved,data.maps[0]);SoundscanLogic.Advance(reserved,data.maps[0],atGate,9500);
        SoundscanLogic.DeveloperAdvance(reserved,data.maps[0]);Check(atGate.points==10000 && atGate.reserve==0,"Existing earned gate overflow is carried forward exactly once");
    }
}
