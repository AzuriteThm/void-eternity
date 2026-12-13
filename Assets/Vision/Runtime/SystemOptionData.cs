using System;

namespace VisionStarchasers
{
    [Serializable] public sealed class SystemOptionCategory {public string title;public int[] options;}
    [Serializable] public sealed class SystemOptionDefinition
    {
        public int id,type,defaultValue,decimals;
        public string name,description,key;
        public string[] values;
        public double[] range,increments;
        public bool enforceRange;
    }
    [Serializable] public sealed class SystemOptionCatalog
    {
        public SystemOptionCategory[] categories;
        public SystemOptionDefinition[] options;
        public bool Initialize(LocalProfile p)
        {
            if(p.systemOptions!=null && p.systemOptions.Length==options.Length)
            {
                foreach(var o in options)
                {
                    double v=p.systemOptions[o.id];
                    if(double.IsNaN(v)||double.IsInfinity(v))v=o.defaultValue;
                    if(o.type==0)v=Math.Max(0,Math.Min(o.values.Length-1,Math.Round(v)));
                    if(o.type==1&&o.range!=null)v=Math.Max(o.range[0],Math.Min(o.range[1],v));
                    p.systemOptions[o.id]=v;
                }
                p.systemOptions[28]=0;p.systemOptions[57]=0;
                return false;
            }
            p.systemOptions=new double[options.Length];foreach(var o in options)p.systemOptions[o.id]=o.defaultValue;
            // Existing preferences remain authoritative when upgrading the old UI.
            foreach(int id in new[]{4,5,8,9,11,12,16,18,21,22,24,25,26,53,58})p.systemOptions[id]=Read(p,id);
            p.systemOptions[6]=p.systemOptions[7]=p.systemOptions[19]=p.volume*100;
            p.systemOptions[15]=1; // Preserve the port's existing unfocus behaviour.
            if(!p.hitParticles){p.systemOptions[23]=1;p.hitParticles=true;}
            p.systemOptions[28]=0;p.systemOptions[57]=0;
            return true;
        }
        public static double Read(LocalProfile p,int id)
        {
            switch(id)
            {
                case 4:return p.speed;case 5:return p.volume*100;case 8:return p.backgroundParticles;case 9:return p.gameplayGlow?1:0;
                case 11:return -p.offsetMs;case 12:return p.visualOffsetMs;case 16:return p.laneBeamOpacity*100;case 18:return p.noteSounds;
                case 21:return p.topNumberMode;case 22:return p.showJudgementCounts?1:0;case 24:return p.showFcAcIndicator?1:0;
                case 25:return p.earlyLateMode;case 26:return p.judgementStyle==1?2:p.judgementStyle==2?1:p.judgementStyle;
                case 53:return p.mirrorMode?1:0;case 58:return p.developerOptions?1:0;
                default:return p.Option(id);
            }
        }
        public static void Write(LocalProfile p,int id,double v)
        {
            p.systemOptions[id]=v;
            switch(id)
            {
                case 4:p.speed=(float)v;break;case 5:p.volume=(float)v/100;break;case 8:p.backgroundParticles=(int)v;break;case 9:p.gameplayGlow=v!=0;break;
                case 11:p.offsetMs=-(float)v;break;case 12:p.visualOffsetMs=(float)v;break;case 16:p.laneBeamOpacity=(float)v/100;break;
                case 18:p.noteSounds=(int)v;break;case 21:p.topNumberMode=(int)v;p.showCombo=v!=0;break;
                case 22:p.showJudgementCounts=v!=0;break;case 23:p.hitParticles=true;break;case 24:p.showFcAcIndicator=v!=0;break;case 25:p.earlyLateMode=(int)v;break;
                case 26:p.judgementStyle=v==1?2:v==2?1:(int)v;break;case 53:p.mirrorMode=v!=0;break;case 58:p.developerOptions=v!=0;break;
            }
        }
    }
}
