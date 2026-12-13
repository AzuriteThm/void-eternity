using System;
using System.Collections.Generic;

namespace VisionStarchasers
{
    public sealed class NativeLibraryRow
    {public int song,chart;public string artist;public NativeLibraryRow(int song,int chart,string artist=null){this.song=song;this.chart=chart;this.artist=artist;}}
    public static class NativeLibrary
    {
        public static string RecordKey(SongData song,ChartInfo chart,bool mirror)=>"rules-v3/"+song.key+"/"+chart.difficulty+
            (chart.noteMechanicsOnly?"/notes-only":"")+(mirror?"/mirror":"");
        public static int Slot(ChartInfo chart)=>chart.menuSlot>=0?chart.menuSlot:SongMenuLogic.Slot(chart.difficulty);
        // process_song_unlocks grants temporary permission (value 3), never the
        // saved Shop/Soundscan/story unlock. show_encore remains an independent
        // gate in process_song_unlocks and create_song_backstages.
        public static string SpecialLockHint(LocalProfile profile,SongData song,ChartInfo chart)
        {
            if(Slot(chart)!=3)return "";
            if(song.id==106&&profile.highestClass<13)return "Reach Class 13";
            if(song.id==180&&(profile.soundscan?.scarletQuestProgress??0)<4)return "Complete the Scarlet Death quest";
            if(song.id==193&&SoundscanLogic.Progress(profile,20)<7000)return "Reach 7000 EP in The Chimaera";
            return "";
        }
        public static bool HasTemporaryAccess(LocalProfile profile,SongData song,ChartInfo chart,long? unixTime=null)
        {
            if(profile.Option(37)==0||SpecialLockHint(profile,song,chart).Length>0)return false;
            // create_song_unlock_times: STARCRASHERS joins the accessibility
            // unlock on Jan. 10 2026. A genuine earlier unlock stays valid.
            return song.id!=130||(unixTime??DateTimeOffset.UtcNow.ToUnixTimeSeconds())>=1768032000;
        }
        // Visibility belongs to pack/range filters. Ownership only controls the
        // card overlay and starting play, so locked rows keep their list position.
        public static string LockHint(LocalProfile profile,SongData song,ChartInfo chart)
        {
            if(song.category=="SHATTER")return "";
            string special=SpecialLockHint(profile,song,chart);if(special.Length>0)return special;
            if(HasTemporaryAccess(profile,song,chart))return "";
            if(!ShopLogic.SongOwned(profile,song))return "Purchase from the shop";
            return SoundscanLogic.SongUnlocked(profile,song,chart)?"":"Unlock in Soundscan";
        }
        public static bool IsPlayable(LocalProfile profile,SongData song,ChartInfo chart)=>LockHint(profile,song,chart).Length==0;
        public static bool InRange(ChartInfo chart,int minimum,int maximum)
        {
            double c=chart.constant;int index=(int)Math.Floor(c);
            if(index>=12)index+=index-11;if(c-Math.Floor(c)>=.5)index++;index--;
            return index==-1 || index>=Math.Min(minimum,maximum) && index<=Math.Max(minimum,maximum);
        }
        public static int CompareVersion(string a,string b)
        {
            string[] aa=(a??"0").Split('.'),bb=(b??"0").Split('.');
            for(int i=0;i<Math.Max(aa.Length,bb.Length);i++)
            {if(i>=aa.Length)return -1;if(i>=bb.Length)return 1;int.TryParse(aa[i],out int av);int.TryParse(bb[i],out int bv);if(av!=bv)return av.CompareTo(bv);}
            return 0;
        }
        public static List<NativeLibraryRow> Build(Catalog catalog,LocalProfile profile,NativePack pack,int primary,int secondary,bool shatter)
        {
            shatter=pack.key=="boundary-shatter";
            var indices=new List<int>();var seen=new HashSet<int>();
            int[] order=pack.key=="favourites"?profile.favourites.ToArray():pack.songs;
            foreach(int id in order)for(int i=0;i<catalog.songs.Length;i++)if(catalog.songs[i].id==id && seen.Add(i))indices.Add(i);
            if(!shatter && pack.key=="all")for(int i=0;i<catalog.songs.Length;i++)if(catalog.songs[i].category!="SHATTER" && seen.Add(i))indices.Add(i);
            var result=new List<NativeLibraryRow>();
            foreach(int i in indices)
            {
                var song=catalog.songs[i];if(song.key=="tutorial" || song.key=="tutorial2" || (song.category=="SHATTER")!=shatter)continue;
                var slots=new int[song.charts.Length];for(int c=0;c<slots.Length;c++)slots[c]=Slot(song.charts[c]);
                foreach(int c in shatter?new[]{0}:SongMenuLogic.ChartsForRange(slots,primary,secondary))
                    if(shatter || InRange(song.charts[c],profile.minLevel,profile.maxLevel))
                    {
                        if(profile.sortType==4 && !shatter)
                        {
                            foreach(string artist in song.charts[c].sortArtists??song.sortArtists??new[]{song.artist})
                                result.Add(new NativeLibraryRow(i,c,artist.Replace("あ","A").ToLowerInvariant()));
                        }
                        else result.Add(new NativeLibraryRow(i,c));
                    }
            }
            if(shatter)return result;
            var ordinal=new Dictionary<NativeLibraryRow,int>();for(int i=0;i<result.Count;i++)ordinal[result[i]]=i;
            result.Sort((a,b)=>
            {
                var sa=catalog.songs[a.song];var sb=catalog.songs[b.song];int compared=0;
                switch(profile.sortType)
                {
                    case 1:compared=StringComparer.Ordinal.Compare(sa.sortTitle??sa.title.ToLowerInvariant(),sb.sortTitle??sb.title.ToLowerInvariant());break;
                    case 2:compared=sa.charts[a.chart].constant.CompareTo(sb.charts[b.chart].constant);break;
                    case 3:compared=(profile.Find(RecordKey(sb,sb.charts[b.chart],profile.mirrorMode))?.score??0).CompareTo(profile.Find(RecordKey(sa,sa.charts[a.chart],profile.mirrorMode))?.score??0);break;
                    case 4:compared=StringComparer.Ordinal.Compare(a.artist,b.artist);break;
                    case 5:compared=CompareVersion(sa.version,sb.version);break;
                }
                return compared==0?ordinal[a].CompareTo(ordinal[b]):compared;
            });
            if(profile.sortReverse)result.Reverse();return result;
        }
    }
}
