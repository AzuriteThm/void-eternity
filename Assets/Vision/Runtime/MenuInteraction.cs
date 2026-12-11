using System;
using System.IO;

namespace VisionStarchasers
{
    public sealed class HeldRepeat
    {
        int direction;double next;
        public void Reset(){direction=0;next=0;}
        public int Poll(int held,double now,double delay=.35,double interval=.045)
        {
            if(held==0){Reset();return 0;}
            if(held!=direction){direction=held;next=now+delay;return held;}
            if(now<next)return 0;
            int count=Math.Min(8,1+(int)((now-next)/interval));next+=count*interval;return held*count;
        }
    }
    public sealed class DecryptionGauge
    {
        public static readonly string[] Names={"BASIC","CHARGE","HARMONY","ULTIMATE","SOUNDSCAN","ULTIMATE-X","ULTIMATE-XX","ARCADE"};
        public static readonly int[] SourceIds={0,2,3,4,7,8,9,12};
        static readonly double[] gain={0,.5,.4,0,.5,0,0,0},loss={0,18,25,10000,18,10000,10000,5};
        static readonly double[] gainWeights={1,1,.7,.4};
        static readonly double[] chain={1,.9,.8,.7,.65,.6,.55,.5};
        public readonly int Mode;public double Health{get;private set;}=100;
        int misses;readonly int challenge,vice;readonly Random random;
        public bool Failed=>Mode!=0 && Health<=0;
        public DecryptionGauge(int mode,int challenge=0,int vice=0,double health=100,int seed=0)
        {Mode=Math.Max(0,Math.Min(7,mode));this.challenge=challenge;this.vice=vice;Health=Math.Max(0,Math.Min(100,health));random=new Random(seed);}
        public void Judge(Judgement judgement,bool sustain=false)
        {
            if(Mode==0 || Failed)return;
            int j=(int)judgement;double change;
            if(Mode==3 && j>=4 || Mode==5 && j>=2 || Mode==6 && j>=1){Health=0;return;}
            if(j==4){change=-loss[Mode]*chain[Math.Min(7,misses++)];}
            else{change=gain[Mode]*gainWeights[j];misses=0;}
            if(challenge==9 && j!=0)change=-loss[Mode]/3;
            if(challenge==10 && j==4 && random.Next(101)<27)change=-200;
            if((challenge==2 || challenge==5) && change>0)change/=2;
            if((challenge==1 || challenge==5) && change<0)change*=2;
            if(vice>=2 && change<0)change*=1.5;
            if(sustain)change*=.5;
            Health=Math.Max(0,Math.Min(100,Health+change));
        }
    }
    public static class PlayCache
    {
        public static ChartData Read(string path)
        {
            using(var reader=new BinaryReader(File.OpenRead(path)))
            {
                if(reader.ReadUInt32()!=0x31504e56)throw new InvalidDataException("Invalid note cache header");
                int count=reader.ReadInt32(),units=reader.ReadInt32();
                if(count<0 || count>1000000 || reader.BaseStream.Length!=12L+count*29)throw new InvalidDataException("Invalid note cache length");
                var notes=new NoteData[count];
                for(int i=0;i<count;i++)notes[i]=new NoteData{kind=reader.ReadInt32(),lane=reader.ReadInt32(),time=reader.ReadSingle(),end=reader.ReadSingle(),tickInterval=reader.ReadDouble(),ticks=reader.ReadInt32(),sourceReverseHold=reader.ReadBoolean()};
                return new ChartData{notes=notes,scoringNotes=units};
            }
        }
    }
}
