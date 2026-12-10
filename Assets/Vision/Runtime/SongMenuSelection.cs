using System;

namespace VisionStarchasers
{
    // Source o_songselect_main Create/Step. Keep the two ends independent:
    // Shift moves only the secondary difficulty, ordinary Left/Right collapses
    // a range before the next ordinary step changes the primary difficulty.
    public sealed class SongMenuSelection
    {
        public int Primary {get;private set;}
        public int Secondary {get;private set;}
        public int Low=>Math.Min(Primary,Secondary);
        public int High=>Math.Max(Primary,Secondary);
        public double Start {get;private set;}=150;
        public double End {get;private set;}=162;
        readonly double[,,] background=new double[4,2,3];
        readonly double[,] brightness=new double[4,2];
        readonly double[] alpha=new double[4];
        double pending;
        public SongMenuSelection(){Reset(0,false);}
        public void Select(int slot){Primary=Secondary=Math.Max(0,Math.Min(3,slot));}
        public void SetRange(int primary,int secondary)
        {Primary=Math.Max(0,Math.Min(3,primary));Secondary=Math.Max(0,Math.Min(3,secondary));}
        public void Change(int delta,bool shift)
        {
            if(shift)Secondary=Math.Max(0,Math.Min(3,Secondary+delta));
            else if(Primary!=Secondary)Secondary=Primary;
            else Primary=Secondary=SongMenuLogic.Wrap(Primary+delta,4);
        }
        static int Channel(int rgb,int c)=>(rgb>>(8*c))&255;
        int Stop(int index,bool backstage)=>index==0?Low:index==3?SongMenuChrome.ColorIndex(High,backstage):Math.Max(Low,Math.Min(High,index));
        public void Reset(int slot,bool backstage)
        {
            Select(slot);Start=150+14*Low;End=162+14*High;pending=0;
            for(int i=0;i<4;i++)for(int edge=0;edge<2;edge++)
            {
                int rgb=SongMenuChrome.Color(Stop(i,backstage),edge);
                for(int c=0;c<3;c++)background[i,edge,c]=Channel(rgb,c);
                brightness[i,edge]=i>=Low && i<=High?0:1;
                alpha[i]=i>=Low && i<=High?.6:1;
            }
        }
        public void Update(double seconds,bool backstage)
        {
            pending+=Math.Max(0,seconds)*60;
            while(pending>=1-1e-9)
            {
                pending-=1;double a=150+14*Low,b=162+14*High;
                Start+=(a-Start)*.2;if(Math.Abs(Start-a)<.25)Start=a;
                if(Math.Abs(End-b)<.25)End=b;End+=(b-End)*.2;
                for(int i=0;i<4;i++)
                {
                    bool selected=i>=Low && i<=High;
                    for(int edge=0;edge<2;edge++)
                    {
                        int rgb=SongMenuChrome.Color(Stop(i,backstage),edge);
                        for(int c=0;c<3;c++)background[i,edge,c]+=(Channel(rgb,c)-background[i,edge,c])*.2;
                        brightness[i,edge]+=((selected?0:1)-brightness[i,edge])*.2;
                    }
                    alpha[i]+=((selected?.6:1)-alpha[i])*.1;
                }
            }
        }
        // The original 55x12 strip has a 6-pixel flat cap on both sides and
        // three 14-pixel horizontal transitions between the palette stops.
        public double Background(int x,int y,int channel)
        {
            double p=Math.Max(0,Math.Min(3,(x-6)/14.0));int lo=Math.Min(2,(int)p);double f=p-lo;
            double top=background[lo,0,channel]*(1-f)+background[lo+1,0,channel]*f;
            double bottom=background[lo,1,channel]*(1-f)+background[lo+1,1,channel]*f;
            return top+(bottom-top)*y/11.0;
        }
        public double Number(int slot,int y,int channel,bool backstage)
        {
            int index=SongMenuChrome.ColorIndex(slot,backstage);
            double a=Channel(SongMenuChrome.Color(index,0),channel)*brightness[slot,0];
            double b=Channel(SongMenuChrome.Color(index,1),channel)*brightness[slot,1];
            return a+(b-a)*y/11.0;
        }
        public double Alpha(int slot)=>alpha[slot];
    }
}
