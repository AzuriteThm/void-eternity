using System;
using System.Collections.Generic;
using InfinityCreating;
using InfinityCreating.Play;

namespace VisionStarchasers
{
    // Rendering adapter only: existing validated judgement/score clocks remain
    // authoritative. Native VSB IDs are mapped offline from the original code.
    public sealed class IcAmbientState
    {
        readonly VsmTimeline timeline;
        readonly BackgroundParticlePowerTrack power;
        readonly List<VsmEvent> bursts=new List<VsmEvent>();
        readonly List<AmbientParticle> particles=new List<AmbientParticle>(256);
        readonly double startMs;
        public IReadOnlyList<AmbientParticle> Particles=>particles;
        public IcAmbientState(double start,VsmTimeline timeline)
        {
            this.timeline=timeline;startMs=start*1000;power=new BackgroundParticlePowerTrack(timeline,startMs);
            if(timeline!=null)foreach(var e in timeline.Events)
                if(e.Proxy==-1 && (e.Name=="pburstleft" || e.Name=="pburstright"))bursts.Add(e);
        }
        public void Advance(double now,int density)
        {
            particles.Clear();double ms=now*1000;
            if(density==0)return;
            power.EnsureThrough(ms);
            double rainbow=timeline?.ValueAt("rainbow",ms,0)??0,alpha=timeline?.ValueAt("particle_alpha",ms,1)??1;
            long first=BackgroundParticleField.FirstLiveEmission(startMs,ms),last=BackgroundParticleField.LastStartedEmission(startMs,ms);
            for(long e=first;e<=last;e++)for(int p=0;p<BackgroundParticleField.ParticlesPerEmission(density);p++)
                if(BackgroundParticleField.TrySample(startMs,ms,e,p,density,power,out var sample))Add(sample,now,rainbow,alpha);
            foreach(var burst in bursts)
            {
                if(burst.StartMs>ms)break;if(burst.StartMs<ms-BackgroundParticleField.BurstLifetimeMs)continue;
                int count=BackgroundParticleField.BurstParticleCount(burst,density);
                for(int i=0;i<Math.Min(count,4096);i++)if(BackgroundParticleField.TrySampleBurst(burst,ms,density,power,i,out var sample))Add(sample,now,rainbow,alpha);
            }
        }
        void Add(BackgroundParticleSample sample,double now,double saturation,double alpha)
        {
            uint rgb=0xffffff;
            if(sample.UsesRainbow)
            {
                // Same HSV-to-RGB path as IC BackgroundParticleView.DrawSample.
                double h=sample.Hue*6,s=Math.Max(0,Math.Min(1,saturation)),f=h-Math.Floor(h),p=1-s,q=1-f*s,t=1-(1-f)*s;
                double[] colors;
                switch((int)h%6){case 0:colors=new[]{1.0,t,p};break;case 1:colors=new[]{q,1.0,p};break;case 2:colors=new[]{p,1.0,t};break;case 3:colors=new[]{p,q,1.0};break;case 4:colors=new[]{t,p,1.0};break;default:colors=new[]{1.0,p,q};break;}
                rgb=(uint)(((int)Math.Round(colors[0]*255)<<16)|((int)Math.Round(colors[1]*255)<<8)|(int)Math.Round(colors[2]*255));
            }
            double opacity=sample.Alpha*(sample.UsesParticleAlpha?Math.Max(0,Math.Min(1,alpha)):1);
            particles.Add(new AmbientParticle(now,sample.X,sample.Y,0,0,sample.Frame,rgb,opacity));
        }
    }
    public sealed partial class PhaseOneGame
    {
        VsmTimeline icTimeline;
        VscChart icChart;
        readonly NoteMotionSnapshot icMotion=new NoteMotionSnapshot();
        float noteOpacity=1;
        void SampleIcMotion(double time)
        {
            SampleScanMods(time);SampleIcGimmicks(time);
            NoteMotionSampler.SampleInto(icMotion,icTimeline,time*1000,profile.speed,icMods,icChart);
            icScene?.Sample(time*1000,icMotion,icMods,icAnySlash);
        }
    }
}
