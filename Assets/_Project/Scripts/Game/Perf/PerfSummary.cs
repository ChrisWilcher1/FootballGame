using System;
using System.Collections.Generic;

namespace FootballGame.Game.Perf
{
    /// <summary>Frame times boiled down to the few numbers that say how smooth a run was. Plain C#, so it is tested without Unity.</summary>
    [Serializable]
    public sealed class PerfSummary
    {
        public int Frames;
        public double Seconds, AverageFps, MedianMs, P95Ms, P99Ms, WorstMs;
        /// <summary>Frames that took over one and a half times the target, which the eye sees as a stutter.</summary>
        public int LateFrames;
        public double LatePercent;

        public static PerfSummary Of(IReadOnlyList<float> frameMs, double targetFps)
        {
            var s = new PerfSummary { Frames = frameMs.Count };
            if (frameMs.Count == 0) return s;
            var sorted = new float[frameMs.Count];
            double sum = 0, late = 1500.0 / targetFps;
            for (int i = 0; i < sorted.Length; i++)
            {
                sorted[i] = frameMs[i];
                sum += frameMs[i];
                if (frameMs[i] > late) s.LateFrames++;
            }
            Array.Sort(sorted);
            s.Seconds = sum / 1000;
            s.AverageFps = sum > 0 ? frameMs.Count * 1000.0 / sum : 0;
            s.MedianMs = At(sorted, 0.50);
            s.P95Ms = At(sorted, 0.95);
            s.P99Ms = At(sorted, 0.99);
            s.WorstMs = sorted[sorted.Length - 1];
            s.LatePercent = 100.0 * s.LateFrames / s.Frames;
            return s;
        }

        /// <summary>The smallest frame time that this share of the frames stayed within.</summary>
        static double At(float[] sorted, double share) =>
            sorted[Math.Max(0, Math.Min(sorted.Length - 1, (int)Math.Ceiling(share * sorted.Length) - 1))];
    }
}
