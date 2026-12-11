using System;
using System.Collections.Generic;

namespace VisionStarchasers
{
    [Serializable] public sealed class ShopCatalog {public ShopProduct[] products;}
    [Serializable] public sealed class ShopProduct
    {
        public string key,title,portrait,hint;
        public int kind,songId,cost,storyThreshold,soundscanMap,soundscanThreshold;
        public bool requiresAllSongs,requiresStargazers;
    }
    public enum PurchaseResult {Purchased,Owned,Locked,Insufficient,SaveFailed,Invalid}
    public static class ShopLogic
    {
        public static bool Owned(LocalProfile profile,ShopProduct item)=>profile.shopPurchases.Contains(item.key);
        // The list, gameplay entry and Soundscan pool share the Shop's saved
        // purchases. Old full-library review flags do not grant ownership.
        public static bool SongOwned(LocalProfile profile,SongData song)=>string.IsNullOrEmpty(song.shopKey) || profile.shopPurchases.Contains(song.shopKey);
        public static bool Available(LocalProfile profile,ShopProduct item,ShopCatalog catalog)
        {
            if(profile.storyProgress<item.storyThreshold || item.requiresStargazers && !profile.stargazersUnlocked)return false;
            if(item.soundscanMap>0 && !profile.shopSoundscanProgress.Exists(p=>p.map==item.soundscanMap && p.points>=item.soundscanThreshold))return false;
            if(item.requiresAllSongs)
                foreach(var other in catalog.products)if(other.kind==0 && other.key!=item.key && !Owned(profile,other))return false;
            return true;
        }
        public static void ApplyCatalog(Catalog songs,ShopCatalog shop)
        {foreach(var item in shop.products)if(item.kind==0)foreach(var song in songs.songs)if(song.id==item.songId)song.shopKey=item.key;}
        public static PurchaseResult Purchase(LocalProfile profile,ShopCatalog catalog,string key,int discount,Action<LocalProfile> save)
        {
            var item=Array.Find(catalog.products,p=>p.key==key);
            if(item==null || item.cost<0 || discount<0 || discount>100)return PurchaseResult.Invalid;
            if(Owned(profile,item))return PurchaseResult.Owned;
            if(!Available(profile,item,catalog))return PurchaseResult.Locked;
            long cost=Price(item,discount);if(profile.points<cost)return PurchaseResult.Insufficient;
            long balance=profile.points,spent=profile.shopPointsSpent;
            profile.points-=cost;profile.shopPointsSpent+=cost;profile.shopPurchases.Add(key);
            try{save(profile);return PurchaseResult.Purchased;}
            catch{profile.points=balance;profile.shopPointsSpent=spent;profile.shopPurchases.Remove(key);return PurchaseResult.SaveFailed;}
        }
        public static long Price(ShopProduct item,int discount)=>checked((long)Math.Round(item.cost*(1-discount/100.0),MidpointRounding.AwayFromZero));
        // Stable VE daily selection. Original GM random-stream parity is still
        // pending; weekday ranges and price rounding follow the supplied source.
        public static ShopProduct Daily(ShopCatalog catalog,LocalProfile profile,DateTime day,out int discount)
        {
            uint seed=unchecked((uint)(day.Year*day.Month*day.Day));
            seed=unchecked(seed*1664525+1013904223);
            bool saturday=day.DayOfWeek==DayOfWeek.Saturday;int low=saturday?25:10,high=saturday?50:30;
            discount=low+(int)(seed%(high-low+1));
            var eligible=Array.FindAll(catalog.products,p=>p.kind==0 && Available(profile,p,catalog));
            seed=unchecked(seed*1664525+1013904223);
            return eligible.Length==0?null:eligible[seed%eligible.Length];
        }
    }
}
