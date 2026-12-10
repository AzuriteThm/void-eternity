// Adapted from Infinity Creating. Copyright (c) 2026 Frollsy. MIT.
// Full license: Assets/StreamingAssets/Notices/InfinityCreating-LICENSE.txt
using System;

namespace VisionStarchasers
{
    /// <summary>
    /// Note motion formulas. Ported from KuroakiGimmick's <c>NoteMotion</c> (the repository's
    /// author released it under the WTFPL), which reconstructs vivid/stasis 6.2.2.2's
    /// <c>csmNoteMods</c> / <c>gmlNoteModsY</c>.
    ///
    /// <para><c>distance</c> is the number of milliseconds until the note's judgement time
    /// (positive = still in the future). All values are in the game's 320x180 space, where the
    /// judge line is y = 144 and y grows downward.</para>
    /// </summary>
    public static class IcNoteMotion
    {
        static bool Finite(double value)=>!double.IsNaN(value) && !double.IsInfinity(value);
        public const int LaneCount = 7;

        /// <summary>Wave phase constant from the original: sin(distance * 0.006578947368421052).</summary>
        public const double WavePhasePerMs = 0.006578947368421052;

        /// <summary>Original scroll multiplier: scrollspeed × scrollind × velocity.</summary>
        public static double ScrollMultiplier(double scrollSpeed, double laneScroll, double velocity)
            => scrollSpeed * laneScroll * velocity;

        /// <summary>Original gmlNoteModsX: a two-beat lateral envelope plus xoffset.</summary>
        public static double XFromValues(double beatAtTime, double distance, double xOffset, double beatMotion)
        {
            if (beatMotion == 0 && Finite(beatAtTime) && Finite(distance))
                return xOffset;

            double beat = (beatAtTime + 0.3) % 2.0;
            double f = beat % 1.0;
            double amount = 0.0;
            if (f < 0.3)
            {
                amount = f / 0.3;
                amount *= amount;
            }
            else if (f < 0.7)
            {
                amount = 1.0 - (f - 0.3) / 0.4;
                amount = 1.0 - (1.0 - amount) * (1.0 - amount);
            }
            return xOffset + beatMotion / 100.0 * 11.0 * amount
                * (beat < 1.0 ? 1.0 : -1.0) * Math.Sin(distance / 60.0 + Math.PI / 2.0);
        }

        /// <summary>Player option "note speed" (1..20) → the game's scrollspeed modifier.</summary>
        public static double SpeedToScroll(double noteSpeed) => (noteSpeed / 5.0) + 1.0;

        /// <summary>
        /// The common scroll term. 144 is the judge line and 0.1 is the original ms→pixel factor;
        /// neither is a tunable parameter.
        /// </summary>
        public static double YFromScroll(double distance, double yOffset, double driven,
            double beatsPerSecond, double scroll, double wave)
        {
            return 144 - (((distance - yOffset) * 0.1) + driven * beatsPerSecond * 22) * scroll
                - (wave == 0 && Finite(distance) ? 0 : wave * 0.2 * Math.Sin(distance * WavePhasePerMs));
        }

        /// <summary>Full Y including the Custom Gimmicks boost term (only active when boost_distance != 0).</summary>
        public static double Y(double distance, double yOffset, double driven, double beatsPerSecond,
            double scroll, double wave, double boostTime, double boostDistance)
        {
            double y = YFromScroll(distance, yOffset, driven, beatsPerSecond, scroll, wave);
            if (boostDistance != 0)
            {
                y += -boostDistance + (distance < boostTime && boostTime > 0
                    ? boostDistance * Math.Pow((boostTime - distance) / boostTime, 3)
                    : 0);
            }
            return y;
        }

        /// <summary>
        /// Applies the two boost branches verified in csmNoteMods.gml / NoteMods.gml.
        /// Custom Gimmicks only applies a per-lane boost while the global distance is nonzero;
        /// the base path keeps the original zero-time fallback of -boostDistance.
        /// </summary>
        public static double ApplyBoost(double y, double distance, double boostTime, double boostDistance, bool custom)
        {
            if (custom)
            {
                if (boostDistance == 0) return y;
                if (distance < boostTime && boostTime > 0)
                    y += -boostDistance + boostDistance * Math.Pow((boostTime - distance) / boostTime, 3);
                else
                    y -= boostDistance;
                return y;
            }

            if (boostTime == 0) return y - boostDistance;
            double progress = Math.Max(0,Math.Min(1,(boostTime-distance)/boostTime));
            return y - boostDistance + boostDistance * Math.Pow(progress, 3);
        }

        /// <summary>
        /// Conservative forward cutoff (ms): the largest distance that can still be on screen.
        /// Used to stop iterating once notes are far above the field.
        /// </summary>
        public static double FutureDistance(double alignment, double yOffset, double driven, double beatsPerSecond,
            double scroll, double wave, double boostTime, double boostDistance)
        {
            if (scroll == 0) return double.PositiveInfinity;
            double center = alignment + 144 + yOffset * 0.1 * scroll - driven * beatsPerSecond * 22 * scroll;
            double radius = Math.Abs(wave * 0.2) + Math.Abs(boostDistance);
            double distance = (scroll > 0 ? center + 25 + radius : 205 - center + radius) / (0.1 * Math.Abs(scroll));
            distance = Math.Max(distance, boostDistance != 0 ? Math.Max(0, boostTime) : 0);
            return Finite(distance) ? distance + 1e-6 : double.PositiveInfinity;
        }
    }

}
