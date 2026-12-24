using System;
using System.Collections.Generic;
using System.Linq;

namespace RidgeKey.Core
{
    public sealed class ThresholdStats
    {
        public int Threshold { get; set; }

        /// <summary>Impostor attempts at or above the threshold (false accepts).</summary>
        public int FalseAccepts { get; set; }

        /// <summary>Genuine attempts below the threshold (false rejects).</summary>
        public int FalseRejects { get; set; }

        public int GenuineCount { get; set; }

        public int ImpostorCount { get; set; }

        public double FalseRejectRate
        {
            get { return GenuineCount == 0 ? 0 : (double)FalseRejects / GenuineCount; }
        }
    }

    public sealed class ThresholdRecommendation
    {
        public int MinGenuine { get; set; }
        public int MaxGenuine { get; set; }
        public int MaxImpostor { get; set; }

        /// <summary>Suggested threshold, or null when there is not enough data.</summary>
        public int? Recommended { get; set; }

        public ThresholdStats AtRecommended { get; set; }

        /// <summary>True when every genuine attempt scored above every impostor attempt.</summary>
        public bool Separable { get; set; }

        public string Note { get; set; }
    }

    /// <summary>
    /// Picks a match threshold from recorded calibration scores. Zero false accepts wins over
    /// false rejects (SECURITY.md T3): the threshold sits above the highest impostor score plus a
    /// safety margin, rounded up to the Settings step and clamped to the Settings range.
    /// </summary>
    public static class ThresholdAdvisor
    {
        public const int MinThreshold = 500;
        public const int MaxThreshold = 9000;
        public const int Step = 100;
        public const int MinimumGenuine = 20;
        public const int MinimumImpostor = 50;

        public static ThresholdStats Evaluate(IList<int> genuine, IList<int> impostor, int threshold)
        {
            if (genuine == null)
            {
                throw new ArgumentNullException("genuine");
            }

            if (impostor == null)
            {
                throw new ArgumentNullException("impostor");
            }

            return new ThresholdStats
            {
                Threshold = threshold,
                FalseAccepts = impostor.Count(s => s >= threshold),
                FalseRejects = genuine.Count(s => s < threshold),
                GenuineCount = genuine.Count,
                ImpostorCount = impostor.Count
            };
        }

        public static ThresholdRecommendation Recommend(IList<int> genuine, IList<int> impostor)
        {
            if (genuine == null)
            {
                throw new ArgumentNullException("genuine");
            }

            if (impostor == null)
            {
                throw new ArgumentNullException("impostor");
            }

            var result = new ThresholdRecommendation
            {
                MinGenuine = genuine.Count == 0 ? 0 : genuine.Min(),
                MaxGenuine = genuine.Count == 0 ? 0 : genuine.Max(),
                MaxImpostor = impostor.Count == 0 ? 0 : impostor.Max()
            };

            if (genuine.Count < MinimumGenuine || impostor.Count < MinimumImpostor)
            {
                result.Note = "Not enough data: need at least " + MinimumGenuine + " genuine and " +
                              MinimumImpostor + " impostor attempts.";
                return result;
            }

            result.Separable = result.MinGenuine > result.MaxImpostor;

            int margin = Math.Max(Step * 2, result.MaxImpostor / 10);
            int threshold = RoundUp(result.MaxImpostor + margin);
            threshold = Math.Max(MinThreshold, Math.Min(MaxThreshold, threshold));

            result.Recommended = threshold;
            result.AtRecommended = Evaluate(genuine, impostor, threshold);

            if (result.AtRecommended.FalseAccepts > 0)
            {
                result.Note = "Impostor scores reach the maximum threshold; the scanner cannot safely separate these fingers.";
            }
            else if (result.AtRecommended.FalseRejectRate > 0.10)
            {
                result.Note = "Zero false accepts, but more than 10% of genuine attempts are rejected. " +
                              "Re-enroll with cleaner samples or accept more retries.";
            }
            else
            {
                result.Note = "Zero false accepts and false-reject rate within the 10% target.";
            }

            return result;
        }

        private static int RoundUp(int value)
        {
            return ((value + Step - 1) / Step) * Step;
        }
    }
}
