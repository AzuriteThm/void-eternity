using System;
using System.Collections.Generic;

namespace VisionStarchasers
{
    public readonly struct AmbientParticle
    {
        public readonly double Born,X,Y,Vx,Vy;
        public readonly int Frame;
        public readonly uint Rgb;
        public readonly double Opacity;
        public AmbientParticle(double born,double x,double y,double vx,double vy,int frame,uint rgb=0xffffff,double opacity=1)
        {Born=born;X=x;Y=y;Vx=vx;Vy=vy;Frame=frame;Rgb=rgb;Opacity=opacity;}
        public double Alpha(double now)=>Opacity*Math.Max(0,Math.Min(1,1-(now-Born)*.5));
        public double PositionX(double now)=>X+(now-Born)*60*Vx;
        public double PositionY(double now)=>Y+(now-Born)*60*Vy;
    }

    // Standard o_songgameplay_particlesystem: white diamond outlines, two-frame
    // emission cadence at 60 Hz, +/-1.5 velocity, 0.5 alpha loss per second.
    // Random draws are indexed so skipped frames do not change density or history.
    public sealed class OriginalBackgroundState
    {
        readonly List<AmbientParticle> particles=new List<AmbientParticle>(128);
        readonly double start;
        readonly uint seed;
        long emitted;
        double previous;
        public IReadOnlyList<AmbientParticle> Particles=>particles;
        public OriginalBackgroundState(double startTime,int seed)
        {start=previous=startTime;this.seed=unchecked((uint)seed);}
        static uint Mix(uint value)
        {unchecked{value^=value>>16;value*=0x7feb352d;value^=value>>15;value*=0x846ca68b;return value^(value>>16);}}
        double Random(long tick,int slot,int channel)
        {unchecked{return (Mix(seed+(uint)tick*0x9e3779b9+(uint)slot*0x85ebca6b+(uint)channel*0xc2b2ae35)>>8)/16777216.0;}}
        public void Advance(double now,int density)
        {
            if(double.IsNaN(now) || double.IsInfinity(now) || now<previous-1e-8)throw new ArgumentOutOfRangeException(nameof(now));
            previous=now;particles.RemoveAll(p=>p.Alpha(now)<=0);
            long last=(long)Math.Floor(Math.Max(0,now-start)*30+1e-8);
            // A long hitch only needs the last two seconds of still-visible history.
            long first=Math.Max(emitted+1,(long)Math.Floor((now-start-2)*30)+1);
            int count=density<=0?0:(int)(1+1.0/Math.Min(3,density));
            for(long tick=first;tick<=last;tick++)for(int slot=0;slot<count;slot++)
            {
                double born=start+tick/30.0;
                particles.Add(new AmbientParticle(born,Math.Floor(Random(tick,slot,0)*321),Math.Floor(Random(tick,slot,1)*181),
                    (Random(tick,slot,2)*2-1)*1.5,(Random(tick,slot,3)*2-1)*1.5,(int)(Random(tick,slot,4)*4)));
            }
            emitted=last;
        }
    }

    public static class NativeBackgroundMath
    {
        public const int Width=320,Height=180;
        public const float GlowIntensity=.5f;
        public static readonly float[] GlowRadii={3.0314331330207964f,-9.18958683997628f,27.85761802547597f,-84.44850628946526f,256};
        public static float JacketU(int x)=>(x+.5f+50)/420;
        public static float JacketV(int y)=>(y+.5f+50)/268;
        public static float Contrast(float particle,float jacket)=>Math.Max(0,Math.Min(1,.5f+(particle*(1+jacket)-.5f)*1.6f));
        static byte Byte(float value)=>(byte)Math.Max(0,Math.Min(255,(int)Math.Round(value*255)));
        // Pixel buffers use top-left rows. Frame alpha is kept separately from
        // the life fade; source-over accumulation precedes jacket multiplication.
        public static void Rasterize(IReadOnlyList<AmbientParticle> particles,double now,byte[][] frames,
            float[] jacket,byte[] destination)
        {
            Array.Clear(destination,0,destination.Length);
            foreach(var p in particles)
            {
                float fade=(float)p.Alpha(now);if(fade<=0)continue;
                int left=(int)Math.Floor(p.PositionX(now)-4+.5),top=(int)Math.Floor(p.PositionY(now)-4+.5);
                byte[] image=frames[p.Frame];
                for(int y=0;y<9;y++)for(int x=0;x<9;x++)
                {
                    int px=left+x,py=top+y;if(px<0 || px>=Width || py<0 || py>=Height)continue;
                    int src=(y*9+x)*4,dst=(py*Width+px)*4;
                    float alpha=image[src+3]/255f*fade;if(alpha<=0)continue;
                    for(int c=0;c<3;c++)destination[dst+c]=(byte)Math.Round(image[src+c]*((p.Rgb>>(16-8*c))&255)/255f*alpha+destination[dst+c]*(1-alpha));
                }
            }
            for(int i=0;i<Width*Height;i++)
            {
                int pixel=i*4;
                if((destination[pixel]|destination[pixel+1]|destination[pixel+2])!=0)
                    for(int c=0;c<3;c++)destination[pixel+c]=Byte(Contrast(destination[pixel+c]/255f,jacket[i*3+c]));
                destination[pixel+3]=255;
            }
        }
    }
}
