using System;
using System.Collections.Generic;

namespace RidgeKey.Core
{
    public sealed class MatchEvaluation
    {
        public bool Matched { get; set; }
        public int BestScore { get; set; }
        public StoredFinger BestFinger { get; set; }
    }

    public sealed class PairwiseEvaluation
    {
        public bool AllMatched { get; set; }
        public int PairCount { get; set; }
        public int MinimumScore { get; set; }
        public int MaximumScore { get; set; }
    }

    /// <summary>
    /// Applies threshold rules on top of the scanner's MatchISO score function.
    /// A probe matches if any enrolled template (across all enrolled fingers) reaches the threshold.
    /// </summary>
    public sealed class Matcher
    {
        private readonly Func<byte[], byte[], int> _score;

        public Matcher(Func<byte[], byte[], int> score)
        {
            if (score == null)
            {
                throw new ArgumentNullException("score");
            }

            _score = score;
        }

        public MatchEvaluation Evaluate(byte[] probeIso, EnrollmentStore store, int threshold)
        {
            if (probeIso == null || probeIso.Length == 0)
            {
                throw new ArgumentException("Probe template is empty.", "probeIso");
            }

            if (store == null)
            {
                throw new ArgumentNullException("store");
            }

            var result = new MatchEvaluation();
            if (store.Fingers == null)
            {
                return result;
            }

            foreach (StoredFinger finger in store.Fingers)
            {
                if (finger == null || finger.Templates == null)
                {
                    continue;
                }

                foreach (byte[] template in finger.Templates)
                {
                    if (template == null || template.Length == 0)
                    {
                        continue;
                    }

                    int score = _score(probeIso, template);
                    if (score > result.BestScore)
                    {
                        result.BestScore = score;
                        result.BestFinger = finger;
                    }

                    if (score >= threshold)
                    {
                        result.Matched = true;
                    }
                }
            }

            return result;
        }

        public PairwiseEvaluation CheckPairwise(IList<byte[]> samples, int threshold)
        {
            if (samples == null)
            {
                throw new ArgumentNullException("samples");
            }

            var result = new PairwiseEvaluation
            {
                AllMatched = samples.Count > 1,
                PairCount = 0,
                MinimumScore = int.MaxValue,
                MaximumScore = 0
            };

            if (samples.Count < 2)
            {
                result.AllMatched = false;
                result.MinimumScore = 0;
                return result;
            }

            for (int i = 0; i < samples.Count; i++)
            {
                for (int j = i + 1; j < samples.Count; j++)
                {
                    int score = _score(samples[i], samples[j]);
                    result.PairCount++;
                    if (score < result.MinimumScore)
                    {
                        result.MinimumScore = score;
                    }

                    if (score > result.MaximumScore)
                    {
                        result.MaximumScore = score;
                    }

                    if (score < threshold)
                    {
                        result.AllMatched = false;
                    }
                }
            }

            return result;
        }
    }
}
