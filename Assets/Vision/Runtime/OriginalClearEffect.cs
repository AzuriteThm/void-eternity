using System;
using System.Collections.Generic;

namespace VisionStarchasers
{
    public enum ClearEffectKind { None, FullCombo, AllCritical }

    public readonly struct ClearParticle
    {
        public readonly double Born,Vx,Vy,Hue;
        public readonly int Frame;
        public ClearParticle(double born,double vx,double vy,double hue,int frame)
        {Born=born;Vx=vx;Vy=vy;Hue=hue;Frame=frame;}
        public double Alpha(double now)=>Math.Max(0,1-(now-Born)*.5);
        public double X(double now)=>160+Vx*60*Math.Max(0,now-Born);
        public double Y(double now)=>90+Vy*60*Math.Max(0,now-Born);
    }

    // cc.EndStep -> CreateFC/ACIndicator -> o_fcac_2025 / o_rect_fcac.
    // Keep completion separate from the song's later exit/results transition.
    public sealed class OriginalClearEffect
    {
        public const double BurstDelay=.5,ParticleLifetime=2;
        // The old Easy tweener counts frames. Original default FPS Target is 120;
        // normalize its 750-frame flash to seconds instead of host render frames.
        public const double FlashDuration=750.0/120;
        readonly List<ClearParticle> particles=new List<ClearParticle>();
        readonly Random random;
        public bool Checked {get;private set;}
        public bool BurstEmitted {get;private set;}
        public ClearEffectKind Kind {get;private set;}
        public double Born {get;private set;}
        public IReadOnlyList<ClearParticle> Particles=>particles;
        public int StripeCount=>Kind==ClearEffectKind.AllCritical?16:Kind==ClearEffectKind.FullCombo?8:0;
        public OriginalClearEffect(int seed=1){random=new Random(seed);}
        public void Reset()
        {Checked=false;BurstEmitted=false;Kind=ClearEffectKind.None;Born=0;particles.Clear();}
        public bool Observe(RhythmSession session,double now)
        {
            if(Checked || session.TotalUnits==0 || !session.Finished)return false;
            Checked=true;Born=now;
            Kind=session.AllCritical?ClearEffectKind.AllCritical:session.FullCombo?ClearEffectKind.FullCombo:ClearEffectKind.None;
            return Kind!=ClearEffectKind.None;
        }
        public void Advance(double now,int particleDensity)
        {
            if(Kind==ClearEffectKind.None)return;
            if(!BurstEmitted && now>=Born+BurstDelay-1e-9)
            {
                BurstEmitted=true;
                // Skip already expired particles after a hitch, never emit twice.
                int count=particleDensity<=0 || now>=Born+BurstDelay+ParticleLifetime?0:100/Math.Min(3,particleDensity)+1;
                for(int i=0;i<count;i++)
                {
                    double vx=(random.NextDouble()*2-1)*-1.5,vy=(random.NextDouble()*2-1)*-1.5;
                    double hue=Kind==ClearEffectKind.AllCritical?random.NextDouble()*360*.71:(175+random.NextDouble()*106)*.7;
                    // Original irandom(image_number) includes the wrapped frame 4.
                    particles.Add(new ClearParticle(Born+BurstDelay,vx,vy,hue,random.Next(5)%4));
                }
            }
            particles.RemoveAll(p=>now>=p.Born+ParticleLifetime-1e-9);
        }
        public double BadgeAlpha(double now)=>Kind==ClearEffectKind.None?0:SongTransition.Clamp((now-Born)/.25);
        public double BadgeScaleX(double now)=>2-SongTransition.InExpo((now-Born)/.5);
        public double BadgeScaleY(double now)=>SongTransition.InExpo((now-Born)/.5);
        public double StripeHeight(int index,double now)
        {
            if(index<0 || index>=StripeCount)throw new ArgumentOutOfRangeException(nameof(index));
            return (60-index*index/2.0)*SongTransition.OutExpo(now-Born-(double)index/StripeCount);
        }
        public double StripeHue(int index)=>Kind==ClearEffectKind.AllCritical?240.0*index/16:128+84.0*index/8;
        public double FlashAlpha(double now)
        {
            double age=now-Born-BurstDelay;
            return Kind==ClearEffectKind.None || age<0?0:.5*Math.Pow(1-SongTransition.Clamp(age/FlashDuration),5);
        }
    }
}
