using System;
using System.Collections.Generic;

namespace VisionStarchasers
{
    public static class SongMenuLogic
    {
        public static int Slot(string difficulty)=>difficulty=="OPENING"?0:difficulty=="MIDDLE"?1:difficulty=="FINALE"?2:
            difficulty=="ENCORE" || difficulty=="BACKSTAGE"?3:throw new ArgumentException("Unsupported menu difficulty: "+difficulty);
        public static int ChartForSlot(IReadOnlyList<int> slots,int preferred)
        {
            if(slots.Count==0)throw new ArgumentException("No playable difficulties");
            int best=0,distance=int.MaxValue;
            for(int i=0;i<slots.Count;i++)
            {
                int d=Math.Abs(slots[i]-preferred);
                if(d<distance || (d==distance && slots[i]<slots[best])){best=i;distance=d;}
            }
            return best;
        }
        public static int[] ChartsForRange(IReadOnlyList<int> slots,int primary,int secondary)
        {
            if(primary==secondary)
            {for(int i=0;i<slots.Count;i++)if(slots[i]==primary)return new[]{i};return new int[0];}
            int low=Math.Min(primary,secondary),high=Math.Max(primary,secondary);
            var result=new List<int>();
            for(int i=0;i<slots.Count;i++)if(slots[i]>=low && slots[i]<=high)result.Add(i);
            return result.ToArray();
        }
        public static double Smooth(double current,double target,double seconds)=>target+(current-target)*Math.Pow(.7,Math.Max(0,seconds)*60);
        public static double ConfirmCardY(double age)=>90-54*(1-Math.Pow(1-SongTransition.Clamp(age/.5),2));
        public static double ConfirmPanelX(double age)
        {
            double t=SongTransition.Clamp(age-.25),ease=t<.5?2*t*t:1-Math.Pow(-2*t+2,2)/2;
            return -110+114*ease;
        }
        public static int LevelFrame(string level)
        {
            if(string.IsNullOrEmpty(level))return 0;
            bool plus=level.EndsWith("+");
            if(!int.TryParse(plus?level.Substring(0,level.Length-1):level,out int value))return 0;
            return Math.Max(0,Math.Min(27,plus?19+value-9:value));
        }
        public static int Wrap(int value,int count)=>count<=0?0:(value%count+count)%count;
    }
}
