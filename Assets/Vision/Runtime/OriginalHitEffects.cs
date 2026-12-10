using System;
using System.Collections.Generic;

namespace VisionStarchasers
{
    public readonly struct HitParticle
    {
        public readonly double Born, CenterLane, X, Vx, Vy;
        public readonly int Frame;
        public readonly int Kind,Lane;
        public readonly Judgement Judgement;
        public readonly bool Diamond;
        public double Lifetime => Diamond?.25:1.0/4.8;
        public HitParticle(JudgementFeedback hit,bool diamond,double x,double vx,double vy,int frame)
        {Born=hit.Time;Kind=hit.Kind;Lane=hit.Lane;CenterLane=hit.Lane+(hit.Wide?1:.5);Diamond=diamond;X=x;Vx=vx;Vy=vy;Frame=frame;Judgement=hit.Judgement;}
        public double Alpha(double now) => Math.Max(0,(Diamond?.8:1)-(now-Born)*(Diamond?3.2:4.8));
        public double Scale(double now) => Diamond?1:Math.Max(0,2-(now-Born)*9.6);
        // The original advances its particle buffers with delta_s * 240.
        public double PositionX(double now) => X+Vx*240*(now-Born);
        public double PositionY(double now) => Vy*240*(now-Born);
    }
    public readonly struct HitIndicator
    {
        public readonly double Born, CenterLane;
        public readonly bool Wide;
        public readonly int Kind,Lane;
        public readonly Judgement Judgement;
        public HitIndicator(JudgementFeedback hit)
        {Born=hit.Time;Kind=hit.Kind;Lane=hit.Lane;CenterLane=hit.Lane+(hit.Wide?1:.5);Wide=hit.Wide;Judgement=hit.Judgement;}
        public static double Ease(double elapsed) => elapsed<=0?0:elapsed>=1.0/3?1:1-Math.Pow(2,-30*elapsed);
        public double HalfWidth(double now) => (Wide?27:15)*Ease(now-Born);
        public double HalfHeight(double now) => 7*Ease(now-Born);
        public double Alpha(double now) => now-Born>=.5?0:1-Ease(now-Born-1.0/6);
    }

    // Emission positions, tint, frame selection and fade rates come from
    // handle_judgement, o_note_particlesystem and obj_noteIndicator*New.
    // Coordinates remain in original 320x180 units until drawn in the playfield.
    public sealed class OriginalHitEffects
    {
        public const int MaxParticles=4096, MaxIndicators=256;
        readonly List<HitParticle> particles=new List<HitParticle>();
        readonly List<HitIndicator> indicators=new List<HitIndicator>();
        readonly Random random;
        bool accepting=true;
        public bool ParticlesEnabled=true;
        public IReadOnlyList<HitParticle> Particles => particles;
        public IReadOnlyList<HitIndicator> Indicators => indicators;
        public OriginalHitEffects(int seed=1) {random=new Random(seed);}
        public void Clear() {particles.Clear();indicators.Clear();}
        public static uint ColorRgb(Judgement judgement) => judgement<=Judgement.Critical?0xffff00u
            :judgement==Judgement.Great?0x00ff00u:judgement==Judgement.Good?0x00ffffu:0xff0000u;
        public void Emit(JudgementFeedback hit)
        {
            if(!accepting)return;
            if((hit.Style&FeedbackStyle.Indicator)!=0)
            {
                if(indicators.Count==MaxIndicators) indicators.RemoveAt(0);
                indicators.Add(new HitIndicator(hit));
            }
            if(!ParticlesEnabled) return;
            if((hit.Style&FeedbackStyle.Squares)!=0)
            {
                double edge=hit.Wide?22:11;
                Squares(hit,-edge);if(hit.Wide) Squares(hit,0);Squares(hit,edge);
            }
            if((hit.Style&FeedbackStyle.Diamonds)==0) return;
            if(!hit.Wide)
            {Diamonds(hit,-11,-.4,-1.3);Diamonds(hit,11,.4,-1.3);}
            else if(hit.Lane==0)
            {Diamonds(hit,0,-5,-.4);Diamonds(hit,22,-5,.4);}
            else if(hit.Lane==1)
            {Diamonds(hit,0,-5,-.4);Diamonds(hit,0,5,-.4);}
            else
            {Diamonds(hit,0,5,-.4);Diamonds(hit,-22,5,.4);}
        }
        public void SynchronizeAfterPause(RhythmSession session,int heldMask,double time)
        {
            // Resume can settle released tails or overdue units. Keep those score
            // changes, but don't replay them as new visible hits on the playfield.
            accepting=false;
            try {Clear();session.SynchronizeHeld(heldMask,time);}
            finally {Clear();accepting=true;}
        }
        void Squares(JudgementFeedback hit,double x)
        {
            // repeat(int(6 / op_bgparticles + 1)), normal density = 2.
            for(int i=0;i<4;i++) Add(new HitParticle(hit,false,x,
                (random.NextDouble()*2-1)*.75,(random.NextDouble()*2-1)*.4,(int)hit.Judgement));
        }
        void Diamonds(JudgementFeedback hit,double x,double vx,double vy)
        {
            // repeat(int(3 / op_bgparticles + 1)), normal density = 2.
            for(int i=0;i<2;i++) Add(new HitParticle(hit,true,x,
                random.NextDouble()*.5*vx,random.NextDouble()*.5*vy,random.Next(4)));
        }
        void Add(HitParticle particle)
        {
            if(particles.Count==MaxParticles) particles.RemoveAt(0);
            particles.Add(particle);
        }
        public void Prune(double now)
        {
            int count=0;
            for(int i=0;i<particles.Count;i++)
                if(now-particles[i].Born<particles[i].Lifetime) particles[count++]=particles[i];
            if(count<particles.Count) particles.RemoveRange(count,particles.Count-count);
            count=0;
            for(int i=0;i<indicators.Count;i++)
                if(now-indicators[i].Born<.5) indicators[count++]=indicators[i];
            if(count<indicators.Count) indicators.RemoveRange(count,indicators.Count-count);
        }
    }
}
