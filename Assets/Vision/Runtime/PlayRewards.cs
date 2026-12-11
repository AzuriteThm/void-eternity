using System;

namespace VisionStarchasers
{
    public readonly struct PlayReward
    {
        public readonly double basePoints,baseBattery;
        public readonly long points,battery;
        public PlayReward(double p,double b,long pp,long bb){basePoints=p;baseBattery=b;points=pp;battery=bb;}
    }
    public static class PlayRewards
    {
        // Ordinary results, before Soundscan medals/daily/accessibility bonuses.
        // Review Autoplay and incomplete mechanics previews cannot credit a wallet.
        public static PlayReward Calculate(int score,double constant,double length,int[] counts,bool failed,int boost,bool review,int currencyMedals=0)
        {
            if(review || constant<0)return default;
            double bonus=Math.Max(0,(score-900000)/5000.0);
            double basis=Math.Pow(Math.Max(0,(score-500000)/2000.0),1.2)/20+25+Math.Max(0,constant+1)*2;
            double p=Math.Round((basis+bonus)*Math.Max(0,Math.Min(4,(length-90)/44))*2.5,MidpointRounding.AwayFromZero);
            double b=5+Math.Pow(Math.Max(0,(score-500000)/50000.0)*2,1.175)+bonus/2;
            if(!failed && counts[4]==0){b+=5;if(counts[2]+counts[3]==0){b+=10;if(counts[1]==0)b+=15;}}
            double medal=currencyMedals*.05;
            return new PlayReward(p,b,(long)Math.Round(p*(boost==1?2+medal:boost==2?1:1.5+medal/2),MidpointRounding.AwayFromZero),
                (long)Math.Round(b*(boost==2?2+medal:boost==1?1:1.5+medal/2),MidpointRounding.AwayFromZero));
        }
        public static void Credit(LocalProfile profile,PlayReward reward)
        {
            // Subtraction before addition avoids overflowing an older large wallet.
            profile.points+=Math.Min(Math.Max(0,reward.points),Math.Max(0,profile.pointsCapacity-profile.points));
            profile.battery+=Math.Min(Math.Max(0,reward.battery),Math.Max(0,profile.batteryCapacity-profile.battery));
        }
    }
}
