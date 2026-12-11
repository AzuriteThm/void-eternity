using System;
using System.Collections.Generic;

namespace VisionStarchasers
{
    public sealed class PackSummary {public int charts,fullCombos,allCriticals;public long score;}
    public static class PackSelectLogic
    {
        // Pack counters ignore the song-list sort and level filter, and use the
        // normal record bank, matching o_packobject.get_info.
        public static PackSummary Summarize(Catalog catalog,LocalProfile profile,NativePack pack,int primary,int secondary)
        {
            var result=new PackSummary();var seen=new HashSet<int>();
            foreach(int id in pack.key=="favourites"?profile.favourites.ToArray():pack.songs)
            {
                if(!seen.Add(id))continue;var song=Array.Find(catalog.songs,s=>s.id==id);
                bool shatter=pack.key=="boundary-shatter";
                if(song==null || song.key=="tutorial" || song.key=="tutorial2" || (song.category=="SHATTER")!=shatter)continue;
                var slots=new int[song.charts.Length];for(int i=0;i<slots.Length;i++)slots[i]=NativeLibrary.Slot(song.charts[i]);
                var selected=shatter?new[]{0}:SongMenuLogic.ChartsForRange(slots,primary,secondary);
                if(!shatter && primary==3 && secondary==3 && selected.Length==0)
                    selected=SongMenuLogic.ChartsForRange(slots,2,2);
                foreach(int index in selected)
                {
                    result.charts++;var record=profile.Find(NativeLibrary.RecordKey(song,song.charts[index],false));if(record==null)continue;
                    result.score+=record.score;if(record.fullCombo || record.allCritical)result.fullCombos++;if(record.allCritical)result.allCriticals++;
                }
            }
            return result;
        }
    }
}
