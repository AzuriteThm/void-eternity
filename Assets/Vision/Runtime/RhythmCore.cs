using System;
using System.Collections.Generic;
using System.Linq;

namespace VisionStarchasers
{
    // Keep the file-format IDs; runtime LaneNote IDs in the original are different.
    public static class NoteKinds
    {
        public const int Chip=0, Bumper=1, Hold=2, Mine=6, BumperMine=7, TimingBumper=8;
        public static bool IsBumper(int kind) => kind==Bumper || kind==BumperMine || kind==TimingBumper;
        public static bool IsMine(int kind) => kind==Mine || kind==BumperMine;
        public static bool IsSupported(int kind) => kind==Chip || kind==Hold || IsBumper(kind) || kind==Mine;
    }
    [Serializable] public sealed class NoteData
    {
        public int kind; // Original file IDs, see NoteKinds.
        public int lane;
        public float time;
        public float end;
        public double tickInterval;
        public int ticks;
        public bool sourceReverseHold;
    }
    [Serializable] public sealed class TempoData { public float time; public float bpm; }
    [Serializable] public sealed class TimingMarker {public int kind,lane;public float time;}
    [Serializable] public sealed class ChartData
    {
        public NoteData[] notes;
        public TempoData[] tempos;
        public TimingMarker[] timingMarkers;
        public string sourceSha256;
        public int sourceBytes;
        public int scoringNotes;
        public int ignoredRecordCount;
    }
    public enum Judgement { ACritical, Critical, Great, Good, Failed }
    [Flags] public enum FeedbackStyle
    {
        None=0, Indicator=1, Squares=2, Diamonds=4, Sound=8, Sustain=16,
        Hit=Indicator|Squares|Diamonds|Sound
    }
    public readonly struct JudgementFeedback
    {
        public readonly int Kind, Lane;
        public readonly Judgement Judgement;
        public readonly double Time, Error;
        public readonly FeedbackStyle Style;
        public bool Wide => NoteKinds.IsBumper(Kind);
        public JudgementFeedback(int kind,int lane,Judgement judgement,double time,double error,FeedbackStyle style)
        {Kind=kind;Lane=lane;Judgement=judgement;Time=time;Error=error;Style=style;}
    }
    public enum NoteState { Pending, Holding, Complete }
    public sealed class LiveNote
    {
        public readonly NoteData Data;
        public NoteState State;
        public bool TailBroken;
        public bool HeadHit, TailResolved;
        public int NextTick=1;
        public LiveNote(NoteData data) { Data = data; }
    }

    // Standard windows, score weights and hold cadence transcribed from the supplied
    // archive's cc_Create, cc_Step_2, LoadSong and obj_pressed_holds bytecode.
    // Modifiers and simultaneous chip/bumper arbitration remain separate work.
    public sealed class RhythmSession
    {
        public const double ACriticalWindow = .035;
        public const double CriticalWindow = .070;
        public const double GreatWindow = .110;
        public const double GoodWindow = .150;
        public const double HitWindow = .200;
        public const double ReleaseGrace = .150;
        public const double MineWindow = ACriticalWindow;
        public double TimingScale {get;set;}=1;
        readonly double[] gimmickWindows={ACriticalWindow,CriticalWindow,GreatWindow,GoodWindow,HitWindow};
        public readonly LiveNote[] Notes;
        public readonly int[] Counts = new int[5];
        public readonly bool Mirror;
        public readonly int TotalUnits;
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int Resolved { get; private set; }
        public int ExScore { get; private set; }
        public double LastError { get; private set; }
        public double LastJudgementTime { get; private set; } = -100;
        public Judgement LastJudgement { get; private set; }
        public bool LastWasMine { get; private set; }
        public int MinesHit { get; private set; }
        public int MinesAvoided { get; private set; }
        public int HitSoundEvents { get; private set; }
        public event Action<JudgementFeedback> Judged;
        public double LastTime { get; private set; } = -100;
        public double EndTime { get; private set; }
        private double earned;
        private static readonly double[] Weights = {1, 1.0/1.01, .75/1.01, .5/1.01, 0};
        private static readonly int[] ExWeights = {3, 2, 1, 0, 0};
        private readonly bool[] held = new bool[4];
        private readonly double[] heldSince = new double[4];
        public int Score => TotalUnits == 0 ? 0 : (int)Math.Round(1010000 * earned / TotalUnits);
        public int MaximumScore => TotalUnits==0?1010000
            :(int)Math.Round(1010000*(earned+TotalUnits-Resolved)/TotalUnits);
        public double Accuracy => Resolved==0?100
            :(100.0*(Counts[0]+Counts[1])+75.0*Counts[2]+50.0*Counts[3])/Resolved;
        public double XAccuracy => Resolved==0?100:100*earned/Resolved;
        public bool Finished => Resolved == TotalUnits;
        public bool AllCritical => Finished && Counts[2] + Counts[3] + Counts[4] == 0;
        public bool FullCombo => Finished && Counts[4] == 0;

        // Result projection only; this method performs no judgement.
        public void ImportPlaybackSnapshot(int acrit,int crit,int great,int good,int miss,int combo,int maxCombo,double time)
        {
            Counts[0]=acrit;Counts[1]=crit;Counts[2]=great;Counts[3]=good;Counts[4]=miss;
            Resolved=acrit+crit+great+good+miss;Combo=combo;MaxCombo=maxCombo;
            ExScore=acrit*3+crit*2+great;earned=acrit+crit/1.01+great*.75/1.01+good*.5/1.01;LastTime=time;
        }

        public RhythmSession(IEnumerable<NoteData> source, bool mirror = false)
        {
            Mirror = mirror;
            Notes = source.Select(n => {
                if (!NoteKinds.IsSupported(n.kind) || n.lane < 0 || n.lane > (NoteKinds.IsBumper(n.kind) ? 2 : 3)
                    || float.IsNaN(n.time) || float.IsInfinity(n.time) || n.time < 0
                    || (n.kind == 2 && (float.IsNaN(n.end) || float.IsInfinity(n.end) || (n.end < n.time && !n.sourceReverseHold))))
                    throw new ArgumentException("Unsupported note in chart");
                if(n.ticks<0 || (n.ticks>0 && (double.IsNaN(n.tickInterval) || double.IsInfinity(n.tickInterval) || n.tickInterval<=0)))
                    throw new ArgumentException("Invalid sustain timing");
                return new LiveNote(new NoteData { kind=n.kind,
                    lane=mirror ? (NoteKinds.IsBumper(n.kind) ? 2-n.lane : 3-n.lane) : n.lane,
                    time=n.time, end=n.end, ticks=n.ticks, tickInterval=n.tickInterval,sourceReverseHold=n.sourceReverseHold });
            }).OrderBy(n => n.Data.time).ToArray();
            TotalUnits = Notes.Sum(n => n.Data.kind == 2 ? 2+n.Data.ticks : 1);
            EndTime = Notes.Length == 0 ? 0 : Notes.Max(n => n.Data.kind == 2 ? Math.Max(n.Data.time,n.Data.end) : n.Data.time);
        }

        public bool IsHeld(int lane) => held[lane];
        public double JudgeWindow(int slot)=>gimmickWindows[Math.Max(0,Math.Min(4,slot))]*1000;
        public void SetJudgeWindow(int slot,double milliseconds)
        {if(!double.IsNaN(milliseconds) && !double.IsInfinity(milliseconds))gimmickWindows[Math.Max(0,Math.Min(4,slot))]=Math.Max(0,milliseconds)/1000;}
        public void ResetJudgeWindows()
        {double[] defaults={ACriticalWindow,CriticalWindow,GreatWindow,GoodWindow,HitWindow};Array.Copy(defaults,gimmickWindows,5);}
        public void AdjustJudgement(int type,int amount)
        {
            if(type<0 || type>=5)return;int delta=Math.Max(0,Counts[type]+amount)-Counts[type];
            Counts[type]+=delta;earned+=Weights[type]*delta;ExScore+=ExWeights[type]*delta;Resolved=Math.Max(0,Resolved+delta);
            if(type==4)Combo=delta>0?0:Math.Max(0,Combo-delta);else if(type!=3)Combo=Math.Max(0,Combo+delta);
            MaxCombo=Math.Max(MaxCombo,Combo);
        }
        public void SeekForGimmick(double time)
        {
            if(double.IsNaN(time) || double.IsInfinity(time))return;
            foreach(var n in Notes){n.State=n.Data.time<time-gimmickWindows[4]?NoteState.Complete:NoteState.Pending;n.NextTick=1;n.TailBroken=n.HeadHit=n.TailResolved=false;}
            Array.Clear(held,0,held.Length);Array.Clear(heldSince,0,heldSince.Length);Array.Clear(Counts,0,Counts.Length);
            Combo=MaxCombo=Resolved=ExScore=MinesHit=MinesAvoided=HitSoundEvents=0;earned=0;LastTime=time;LastJudgementTime=-100;
        }
        Judgement GimmickJudge(double error)
        {
            double e=Math.Abs(error);for(int i=0;i<4;i++)if(e<=gimmickWindows[i]+1e-9)return (Judgement)i;
            return e<=gimmickWindows[4]+1e-9 && error>0?Judgement.Good:Judgement.Failed;
        }
        public static Judgement Judge(double error)
        {
            double e = Math.Abs(error);
            if (e <= ACriticalWindow + 1e-9) return Judgement.ACritical;
            if (e <= CriticalWindow + 1e-9) return Judgement.Critical;
            if (e <= GreatWindow + 1e-9) return Judgement.Great;
            if (e <= GoodWindow + 1e-9) return Judgement.Good;
            // The original outer interval consumes early inputs as FAILED,
            // while inputs up to 200 ms late still receive GOOD.
            if (e <= HitWindow + 1e-9 && error>0) return Judgement.Good;
            return Judgement.Failed;
        }
        private void Award(LiveNote note, Judgement judgement, double time, double error=0, FeedbackStyle style=FeedbackStyle.None)
        {
            Counts[(int)judgement]++; Resolved++;
            earned += Weights[(int)judgement];
            ExScore += ExWeights[(int)judgement];
            if(judgement==Judgement.Failed) Combo=0;
            else if(judgement<=Judgement.Great) Combo++;
            MaxCombo = Math.Max(Combo, MaxCombo);
            LastJudgement = judgement; LastJudgementTime = time; LastError = error;
            LastWasMine=NoteKinds.IsMine(note.Data.kind);
            if((style&FeedbackStyle.Sound)!=0) HitSoundEvents++;
            // Emit every judgement, including chord members and sustain units.
            // Visuals are born when dispatched, even if a sustain tick was recovered late.
            Judged?.Invoke(new JudgementFeedback(note.Data.kind,note.Data.lane,judgement,LastTime,error,style));
        }
        private void StartHit(LiveNote n, double time)
        {
            Award(n,n.Data.kind==NoteKinds.Hold || n.Data.kind==NoteKinds.Bumper
                ? Judgement.ACritical : GimmickJudge((time-n.Data.time)/TimingScale), time, time-n.Data.time,FeedbackStyle.Hit);
            n.HeadHit=true;
            n.State = n.Data.kind == 2 ? NoteState.Holding : NoteState.Complete;
        }
        public bool Press(int lane, double time)
        {
            if (lane<0 || lane>3) throw new ArgumentOutOfRangeException(nameof(lane));
            return (InputFrame(1<<lane,0,time)&(1<<lane))!=0;
        }
        // Apply all four keys together before resolving mines. Per-key ticking could
        // incorrectly avoid the second lane's mine at the end of its window.
        public int InputFrame(int pressedMask, int releasedMask, double time)
        {
            if(((pressedMask|releasedMask)&~15)!=0) throw new ArgumentOutOfRangeException("input mask");
            for(int lane=0;lane<4;lane++)
                if((pressedMask&(1<<lane))!=0 && !held[lane])
                {held[lane]=true;heldSince[lane]=time;}
            Advance(time,false,releasedMask);
            int hits=0;
            for(int lane=0;lane<4;lane++)
                if((pressedMask&(1<<lane))!=0 && PressNote(lane,time)) hits|=1<<lane;
            for(int lane=0;lane<4;lane++)
                if((releasedMask&(1<<lane))!=0) ReleaseHeld(lane,time);
            return hits;
        }
        private bool PressNote(int lane, double time)
        {
            LiveNote candidate = null;
            foreach (var n in Notes)
            {
                if (n.Data.time > time + gimmickWindows[4]*TimingScale) break;
                if (n.State != NoteState.Pending || n.Data.time < time-gimmickWindows[4]*TimingScale || NoteKinds.IsMine(n.Data.kind)) continue;
                if(n.Data.kind==2 && Math.Abs(n.Data.time-time)>gimmickWindows[3]*TimingScale+1e-7) continue;
                bool matches = Covers(n.Data,lane);
                if (!matches) continue;
                if (candidate == null || n.Data.time < candidate.Data.time - .00001
                    || (Math.Abs(n.Data.time-candidate.Data.time)<.00001 && NoteKinds.IsBumper(candidate.Data.kind) && !NoteKinds.IsBumper(n.Data.kind)))
                    candidate = n;
            }
            if (candidate==null) return false;
            StartHit(candidate, time); return true;
        }
        public void Release(int lane, double time)
        {
            if (lane<0 || lane>3) throw new ArgumentOutOfRangeException(nameof(lane));
            InputFrame(0,1<<lane,time);
        }
        public void SynchronizeHeld(int heldMask, double time)
        {
            if((heldMask&~15)!=0) throw new ArgumentOutOfRangeException(nameof(heldMask));
            int releases=0;
            for(int lane=0;lane<4;lane++)
                if(held[lane] && (heldMask&(1<<lane))==0) releases|=1<<lane;
            for(int lane=0;lane<4;lane++)
                if((heldMask&(1<<lane))!=0 && !held[lane])
                {held[lane]=true;heldSince[lane]=time;}
            InputFrame(0,releases,time);
        }
        private void ReleaseHeld(int lane, double time)
        {
            held[lane] = false;
            foreach(var n in Notes)
                if(n.State==NoteState.Holding && n.Data.lane==lane && !n.TailResolved && n.HeadHit)
                {
                    bool valid = time >= n.Data.end - gimmickWindows[3]*TimingScale-1e-7;
                    Award(n,valid ? Judgement.ACritical : Judgement.Good, time,0,
                        valid?FeedbackStyle.Hit:FeedbackStyle.Indicator|FeedbackStyle.Sound);
                    n.TailBroken = !valid; n.TailResolved=true;
                    // Scoring the tail early does not remove the remaining ribbon.
                    // obj_pressed_holds keeps it until holdEnd and all sustain units end.
                    if(HoldEnded(n,time)) n.State=NoteState.Complete;
                }
        }
        private static bool Covers(NoteData note,int lane) => NoteKinds.IsBumper(note.kind)
            ? lane>=note.lane && lane<=note.lane+1 : lane==note.lane;
        private static bool HoldEnded(LiveNote note,double time) => note.TailResolved
            && note.NextTick>note.Data.ticks && time>=note.Data.end-1e-7;
        public void Tick(double time, bool autoPlay=false)
            => Advance(time,autoPlay,0);
        private void Advance(double time, bool autoPlay, int releasedMask)
        {
            LastTime = time;
            foreach(var n in Notes)
            {
                if (n.State==NoteState.Complete) continue;
                if(NoteKinds.IsMine(n.Data.kind))
                {
                    double start=n.Data.time-gimmickWindows[0]*TimingScale, end=n.Data.time+gimmickWindows[0]*TimingScale;
                    bool contact=false;
                    // Check the held interval, not just the current timestamp: a
                    // held key must still hit a mine when a frame skips its window.
                    if(!autoPlay)
                        for(int lane=0;lane<4;lane++)
                            if(Covers(n.Data,lane) && held[lane] && heldSince[lane]<=end+1e-9
                                && ((releasedMask&(1<<lane))!=0 ? time>start+1e-9 : time>=start-1e-9))
                                contact=true;
                    if(contact || time>=end-1e-9)
                    {
                        Award(n,contact?Judgement.Failed:Judgement.ACritical,time,0,
                            contact?FeedbackStyle.Indicator:FeedbackStyle.None);
                        if(contact) MinesHit++; else MinesAvoided++;
                        n.State=NoteState.Complete;
                    }
                    continue;
                }
                if (n.State==NoteState.Pending)
                {
                    if (autoPlay && time>=n.Data.time) StartHit(n,n.Data.time);
                    else if(time>n.Data.time+(n.Data.kind==2?gimmickWindows[3]:gimmickWindows[4])*TimingScale+1e-7)
                    {
                        Award(n,Judgement.Failed,time,0,FeedbackStyle.Indicator);
                        n.State=n.Data.kind==2 ? NoteState.Holding : NoteState.Complete;
                    }
                }
                if(n.State==NoteState.Holding)
                {
                    while(n.NextTick<=n.Data.ticks)
                    {
                        double tickTime=n.Data.time+n.NextTick*n.Data.tickInterval;
                        bool pressed=autoPlay || held[n.Data.lane];
                        if(pressed && time>=tickTime-1e-7) Award(n,Judgement.ACritical,tickTime,0,FeedbackStyle.Diamonds|FeedbackStyle.Sustain);
                        else if(!pressed && time>tickTime+gimmickWindows[4]*TimingScale+1e-7) Award(n,Judgement.Failed,tickTime+gimmickWindows[4]*TimingScale,0,FeedbackStyle.Indicator|FeedbackStyle.Sustain);
                        else break;
                        n.NextTick++;
                    }
                    if(!n.TailResolved && time>=n.Data.end-1e-7)
                    {
                        bool valid=autoPlay || (n.HeadHit && held[n.Data.lane]);
                        Award(n,valid ? Judgement.ACritical : Judgement.Failed,n.Data.end,0,
                            valid?FeedbackStyle.Hit:FeedbackStyle.Indicator);
                        n.TailResolved=true;n.TailBroken=!valid;
                    }
                    if(HoldEnded(n,time)) n.State=NoteState.Complete;
                }
            }
        }
    }
}
