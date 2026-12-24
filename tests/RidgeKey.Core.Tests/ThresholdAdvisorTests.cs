using System.Collections.Generic;
using System.Linq;
using RidgeKey.Core;
using Xunit;

namespace RidgeKey.Core.Tests
{
    public sealed class ThresholdAdvisorTests
    {
        private static List<int> Repeat(int count, int start, int step)
        {
            return Enumerable.Range(0, count).Select(i => start + i * step).ToList();
        }

        [Fact]
        public void Recommend_PlacesThresholdAboveHighestImpostorWithMargin()
        {
            List<int> genuine = Repeat(30, 4000, 100);   // 4000..6900
            List<int> impostor = Repeat(60, 0, 10);      // 0..590

            ThresholdRecommendation r = ThresholdAdvisor.Recommend(genuine, impostor);

            Assert.True(r.Separable);
            Assert.Equal(590, r.MaxImpostor);
            Assert.Equal(800, r.Recommended);            // 590 + 200 = 790 -> 800
            Assert.Equal(0, r.AtRecommended.FalseAccepts);
            Assert.Equal(0, r.AtRecommended.FalseRejects);
        }

        [Fact]
        public void Recommend_UsesTenPercentMarginForHighImpostorScores()
        {
            List<int> genuine = Repeat(30, 6000, 50);
            List<int> impostor = Repeat(60, 1000, 30);   // max 2770

            ThresholdRecommendation r = ThresholdAdvisor.Recommend(genuine, impostor);

            Assert.Equal(3100, r.Recommended);           // 2770 + 277 = 3047 -> 3100
        }

        [Fact]
        public void Recommend_ClampsToSettingsMinimum()
        {
            ThresholdRecommendation r = ThresholdAdvisor.Recommend(Repeat(25, 3000, 10), Repeat(50, 0, 0));

            Assert.Equal(ThresholdAdvisor.MinThreshold, r.Recommended);
        }

        [Fact]
        public void Recommend_ReportsFalseRejectsWhenScoresOverlap()
        {
            List<int> genuine = Repeat(20, 500, 100);    // 500..2400
            List<int> impostor = Repeat(50, 0, 20);      // max 980 -> threshold 1200

            ThresholdRecommendation r = ThresholdAdvisor.Recommend(genuine, impostor);

            Assert.False(r.Separable);
            Assert.Equal(1200, r.Recommended);
            Assert.Equal(0, r.AtRecommended.FalseAccepts);
            Assert.Equal(7, r.AtRecommended.FalseRejects); // 500..1100
            Assert.Contains("10%", r.Note);
        }

        [Fact]
        public void Recommend_RefusesWithTooFewAttempts()
        {
            ThresholdRecommendation r = ThresholdAdvisor.Recommend(Repeat(5, 3000, 10), Repeat(10, 0, 10));

            Assert.Null(r.Recommended);
            Assert.Contains("Not enough data", r.Note);
        }

        [Fact]
        public void Evaluate_CountsAcceptsAtThresholdAsMatches()
        {
            ThresholdStats s = ThresholdAdvisor.Evaluate(new[] { 1399, 1400 }, new[] { 1400, 10 }, 1400);

            Assert.Equal(1, s.FalseAccepts);
            Assert.Equal(1, s.FalseRejects);
        }
    }
}
