using System;
using System.Collections.Generic;
using System.Linq;

namespace VisionStarchasers
{
    public readonly struct SoundscanEarnings
    {
        public readonly int basis,path,boost,total;public readonly bool gateFailed;
        public SoundscanEarnings(int b,int p,int t,int sum,bool fail){basis=b;path=p;boost=t;total=sum;gateFailed=fail;}
    }
    public static class SoundscanLogic
    {
        public static readonly double[] BoostMultipliers={1,1.2,1.5,1.8},PathMultipliers={1,1.3,1.5},DifficultyMultipliers={1,1.05,1.1,1.15},ChallengeMultipliers={0,.25,.5,1,1.3,1.6,2};
        public static readonly string[] DifficultyNames={"OPENING","MIDDLE","FINALE","ENCORE"};
        public static readonly string[] RewardNames={"Batteries","Boost Tickets","Medals","Titles","Songs","Max Points+","Max Battery+","Apocalypse Key","Reroll Tickets","Arcade Tickets","Encores","Gates","?????"};
        public static string[] RewardCaption(Catalog songs,SoundscanCatalog data,SoundscanReward reward,Random mysteryRandom)
        {
            string title,detail;
            switch(reward.type)
            {
                case 0:title="Gained batteries!";detail="+"+reward.amount+"B";break;
                case 1:title="Gained Boost Tickets!";detail="+"+reward.amount+" tickets";break;
                case 2:title="Gained medals!";detail="+"+reward.amount+" medals";break;
                case 3:title="Unlocked a new title!";detail=Array.Find(data.titles,t=>t.key==reward.detail)?.name??reward.detail;break;
                case 4:case 10:title=reward.type==4?"Unlocked a new song!":"Unlocked a new encore!";detail=Array.Find(songs.songs,s=>s.id==reward.amount)?.title??reward.amount.ToString();break;
                case 5:title="Points MAX expanded!";detail="+"+reward.amount;break;
                case 6:title="Battery MAX expanded!";detail="+"+reward.amount;break;
                case 7:title="Unlocked Apocalypse Challenge!";detail="You may find it in Betweenspace.";break;
                case 12:
                    string Encode(int low,int high)=>Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(mysteryRandom.Next(low,high+1).ToString(System.Globalization.CultureInfo.InvariantCulture))).TrimEnd('=');
                    title="Unlocked "+Encode(10000000,50000000)+"!";detail="You may find it in "+Encode(100000,500000)+".";break;
                default:title="Unlocked!";detail=string.IsNullOrEmpty(reward.detail)?reward.amount.ToString():reward.detail;break;
            }
            return new[]{title,detail};
        }
        static int Round(double n)=>(int)Math.Round(n,MidpointRounding.AwayFromZero);
        public static int Progress(LocalProfile p,int id)=>p.shopSoundscanProgress.Find(m=>m.map==id)?.points??0;
        public static ShopProgress MapProgress(LocalProfile p,SoundscanMap map)
        {
            var m=p.shopSoundscanProgress.Find(x=>x.map==map.id);
            if(m==null){m=new ShopProgress{map=map.id,claimed=new List<int>()};p.shopSoundscanProgress.Add(m);}
            // Existing progress is already earned; migration must not duplicate rewards.
            if(m.claimed==null)
            {
                m.claimed=new List<int>();for(int i=0;i<map.rewards.Length;i++)if(map.rewards[i].ep<=m.points)m.claimed.Add(i);
                // Older snapshots only stored map/points. A gate strictly below
                // that balance has already been passed; do not pull EP backwards.
                while(m.gate<map.gates.Length && map.gates[m.gate].ep<m.points)m.gate++;
            }
            return m;
        }
        public static void ApplyCatalog(Catalog songs,SoundscanCatalog data)
        {
            foreach(var song in songs.songs)
            {
                var rules=new List<SoundscanUnlock>();
                foreach(int id in data.order)foreach(var r in data.maps[id].rewards)
                    if((r.type==4 || r.type==10) && r.amount==song.id)rules.Add(new SoundscanUnlock{map=id,ep=r.ep,encore=r.type==10});
                song.soundscanUnlocks=rules.ToArray();
            }
        }
        public static bool SongUnlocked(LocalProfile p,SongData song,ChartInfo chart)
        {
            if(song.category=="SHATTER" || song.soundscanUnlocks==null)return true;
            bool encore=NativeLibrary.Slot(chart)==3;
            foreach(bool extra in new[]{false,true})
            {
                if(extra && !encore)continue;
                var rules=Array.FindAll(song.soundscanUnlocks,r=>r.encore==extra);
                if(rules.Length>0 && !Array.Exists(rules,r=>Progress(p,r.map)>=r.ep))return false;
            }
            return true;
        }
        public static List<SoundscanPath> Pool(Catalog songs,LocalProfile p,bool encore,bool arcade=false)
        {
            var pool=new List<SoundscanPath>();
            foreach(var song in songs.songs)
            {
                if(song.category=="SHATTER" || song.key=="tutorial" || song.key=="tutorial2" || song.key=="plaudite" || song.key=="n7")continue;
                if(!ShopLogic.SongOwned(p,song))continue;
                for(int c=0;c<song.charts.Length;c++)
                    if(!song.charts[c].noteMechanicsOnly && (arcade || song.charts[c].constant<16.5) && (encore || NativeLibrary.Slot(song.charts[c])<3) && SongUnlocked(p,song,song.charts[c]))
                        pool.Add(new SoundscanPath{song=song.id,chart=c});
            }
            return pool;
        }
        public static SoundscanPath Pick(Catalog songs,List<SoundscanPath> pool,double target,bool higher,Random random)
        {
            if(pool.Count==0)throw new InvalidOperationException("No unlocked charts for Soundscan");
            int want=Round(target),chosen=higher?int.MaxValue:int.MinValue;
            Func<SoundscanPath,int> level=c=>Round(Array.Find(songs.songs,s=>s.id==c.song).charts[c.chart].constant*10);
            foreach(var c in pool){int v=level(c);if(higher?v>=want && v<chosen:v<=want && v>chosen)chosen=v;}
            if(chosen==int.MaxValue)chosen=pool.Max(level);
            if(chosen==int.MinValue)chosen=pool.Min(level);
            var options=pool.FindAll(c=>level(c)==chosen);var p=options[random.Next(options.Count)];return new SoundscanPath{song=p.song,chart=p.chart};
        }
        public static void GeneratePaths(Catalog songs,LocalProfile profile,SoundscanMap map,ShopProgress progress,Random random)
        {
            var basic=Pool(songs,profile,false);var extra=Pool(songs,profile,true);var paths=new SoundscanPath[12];
            int[,] ranges={{20,50,40,70},{50,80,70,110},{80,125,110,140},{125,150,140,165}};
            double perc=(double)progress.points/map.maxEp;
            for(int d=0;d<4;d++)
            {
                int challenge=random.Next(30); // Source excludes the final challenge in random paths.
                for(int route=0;route<3;route++)
                {
                    int col=route==0?0:2;double low=ranges[d,col]+(ranges[d,col+1]-ranges[d,col])*perc/2;
                    double high=low+(ranges[d,col+1]-ranges[d,col])*.5;
                    var path=Pick(songs,(route==0?d==3:d>=2)?extra:basic,low+random.NextDouble()*(high-low),route!=0,random);
                    path.challenge=route==2?challenge:0;paths[d*3+route]=path;
                }
            }
            progress.paths=paths;
        }
        public static SoundscanGate Gate(SoundscanMap map,ShopProgress p)=>p.gate<map.gates.Length && p.points==map.gates[p.gate].ep?map.gates[p.gate]:null;
        public static int GateChart(SongData song,int preferred)=>SongMenuLogic.ChartForSlot(song.charts.Select(NativeLibrary.Slot).ToArray(),preferred);
        public static double MapScroll(double current,double target,double seconds)=>target+(current-target)*Math.Pow(.9,Math.Max(0,seconds)*60);
        public static double MapSlideY(double age,bool opening)
        {double t=SongTransition.Clamp(age/.75),ease=1-(1-t)*(1-t);return 180*(opening?1-ease:ease);}
        public static double MapLayerAlpha(double age,bool opening)
        {double t=SongTransition.Clamp(age/.5)*Math.PI/2;return opening?Math.Cos(t):Math.Sin(t);}
        public static double Multiplier(SoundscanCatalog data,int difficulty,int route,int challenge)=>PathMultipliers[route]+DifficultyMultipliers[difficulty]-1+(route==2?ChallengeMultipliers[data.challenges[challenge].tier]:0);
        // Fixed Gates may require a stage-preview chart. Its visual scope must
        // not block map progression; ordinary preview routes remain unrewarded.
        public static bool ReviewRun(bool autoplay,bool developerPerfectRun,bool stagePreview,SoundscanGate gate)
            =>autoplay && !developerPerfectRun || stagePreview && gate==null;
        public static SoundscanEarnings Earnings(int score,int[] counts,bool failed,bool review,double multiplier,int tickets,int medals,SoundscanGate gate,bool arcade=false)
        {
            bool gateFailed=gate!=null && (failed || gate.grade>=0 && ScoreGrade.Index(score)>gate.grade);
            if(review)return new SoundscanEarnings(0,0,0,0,true);
            double ep=(score+Math.Max(0,score-800000))/100000.0;
            if(score>700000)ep*=Math.Max(1,Math.Pow((score-700000)/75000.0,1.2))/2;
            if(!arcade && counts[4]==0){ep+=3;if(counts[2]+counts[3]==0){ep+=3;if(counts[1]==0)ep+=3;}}
            int b=Round(Math.Max(0,ep)*10),path=Round(b*multiplier)-b,boost=Round((b+path)*(BoostMultipliers[Math.Max(0,Math.Min(3,tickets))]-1));
            int total=arcade?b:Round((b+path+boost)*(1+medals*.05));
            if(gateFailed)total=0;
            return new SoundscanEarnings(b,path,boost,total,gateFailed);
        }
        public static List<SoundscanReward> Advance(LocalProfile profile,SoundscanMap map,ShopProgress p,int ep,bool gateClear=false)
        {
            if(gateClear && Gate(map,p)!=null){p.gate++;ep+=p.reserve;p.reserve=0;}
            int cap=p.gate<map.gates.Length?map.gates[p.gate].ep:map.maxEp;
            int next=Math.Min(cap,p.points+Math.Max(0,ep));
            if(next==cap && p.points<cap && p.gate<map.gates.Length)p.reserve=Math.Max(0,p.points+ep-cap);
            p.points=next;var claimed=new List<SoundscanReward>();
            for(int i=0;i<map.rewards.Length;i++)if(p.points>=map.rewards[i].ep && !p.claimed.Contains(i))
            {p.claimed.Add(i);Reward(profile,map.rewards[i]);claimed.Add(map.rewards[i]);}
            return claimed;
        }
        public static List<SoundscanReward> DeveloperAdvance(LocalProfile profile,SoundscanMap map)
        {
            if(!profile.developerOptions)return new List<SoundscanReward>();
            var p=MapProgress(profile,map);
            // Preserve EP already earned at a gate, and use the normal reward
            // ledger. The explicit developer shortcut passes intervening gates.
            int target=(int)Math.Min(map.maxEp,(long)p.points+500+p.reserve);p.reserve=0;
            while(p.gate<map.gates.Length && map.gates[p.gate].ep<=target)p.gate++;
            return Advance(profile,map,p,Math.Max(0,target-p.points));
        }
        public static void Reward(LocalProfile profile,SoundscanReward r)
        {
            var p=profile.soundscan;
            switch(r.type)
            {
                case 0:CreditBattery(profile,Round(r.amount*(1+p.currencyBoost*.05)));break;
                case 1:p.boostTickets+=r.amount+p.ticketBoost;break;
                case 2:p.medals+=r.amount;break;
                case 3:if(!p.titles.Contains(r.detail))p.titles.Add(r.detail);break;
                case 5:profile.pointsCapacity+=r.amount;break;
                case 6:profile.batteryCapacity+=r.amount;break;
                case 7:p.apocalypseKey=true;break;
                case 8:p.rerollTickets+=r.amount;break;
                case 9:p.arcadeTickets+=r.amount;break;
                case 12:p.scarletQuest=true;break;
                // Songs and Encores read their exact map thresholds, never a fake purchase.
            }
        }
        public static void CreditPoints(LocalProfile p,int amount)=>p.points+=Math.Min(Math.Max(0,amount),Math.Max(0,p.pointsCapacity-p.points));
        public static void CreditBattery(LocalProfile p,int amount)=>p.battery+=Math.Min(Math.Max(0,amount),Math.Max(0,p.batteryCapacity-p.battery));
        public static readonly int[] TicketCosts={500,1200,2000,3200,100,250,400,444},TicketAmounts={1,3,5,10,1,3,5,1};
        public static bool BuyTickets(LocalProfile p,int row)
        {
            if(row<0 || row>=8 || p.points<TicketCosts[row])return false;
            p.points-=TicketCosts[row];if(row<4)p.soundscan.boostTickets+=TicketAmounts[row];else if(row<7)p.soundscan.rerollTickets+=TicketAmounts[row];else p.soundscan.arcadeTickets++;
            return true;
        }
        public static int FreeMedals(SoundscanData p)=>p.medals-p.progressBoost-p.currencyBoost-p.ticketBoost;
        public static int RespecCost(SoundscanData p)=>p.respecs==0?1500:1500+Math.Min(p.respecs*500,8000)+Round(Math.Pow(p.respecs-1,1.1))*10;
        public static bool Upgrade(LocalProfile p,int row)
        {
            var s=p.soundscan;
            if(row==3)
            {
                int cost=RespecCost(s);if(p.points<cost || s.progressBoost+s.currencyBoost+s.ticketBoost==0)return false;
                p.points-=cost;s.progressBoost=s.currencyBoost=s.ticketBoost=0;s.respecs++;return true;
            }
            if(FreeMedals(s)<=0)return false;
            if(row==0 && s.progressBoost<20){s.progressBoost++;return true;}
            if(row==1 && s.currencyBoost<20){s.currencyBoost++;return true;}
            if(row==2 && s.ticketBoost<3){s.ticketBoost++;return true;}return false;
        }
        public static bool VoidOpen(LocalProfile p,SoundscanCatalog data)
        {
            if(p.soundscan.voidClears>0)return true;
            foreach(int id in data.order)
            {
                var map=data.maps[id];var progress=p.shopSoundscanProgress.Find(x=>x.map==id);
                if(progress==null)return false;
                if(progress.points<map.maxEp && Gate(map,progress)?.cost!=-1)return false;
            }
            return true;
        }
    }
}
