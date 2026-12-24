using System;
using System.Collections.Generic;
using RidgeKey.Core;
using Xunit;

namespace RidgeKey.Core.Tests
{
    public sealed class MatcherTests
    {
        private static byte[] Template(byte id, int length = 240)
        {
            var data = new byte[length];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (byte)((id + i) % 251);
            }

            return data;
        }

        private static StoredFinger Finger(string id, params byte[] sampleIds)
        {
            var finger = new StoredFinger { Id = id, Label = id, CreatedUtc = DateTime.UtcNow };
            foreach (byte sampleId in sampleIds)
            {
                finger.Templates.Add(Template(sampleId));
            }

            return finger;
        }

        [Fact]
        public void Evaluate_Matches_WhenAnyEnrolledTemplateReachesThreshold()
        {
            var store = new EnrollmentStore();
            store.Fingers.Add(Finger("a", 1, 2, 3));
            store.Fingers.Add(Finger("b", 4, 5, 6));

            Func<byte[], byte[], int> score = (probe, gallery) =>
                probe[0] == 5 && gallery[0] == 5 ? 1400 : 900;
            var matcher = new Matcher(score);

            MatchEvaluation result = matcher.Evaluate(Template(5), store, 1400);

            Assert.True(result.Matched);
            Assert.Equal(1400, result.BestScore);
            Assert.Equal("b", result.BestFinger.Id);
        }

        [Fact]
        public void Evaluate_DoesNotMatch_BelowThreshold()
        {
            var store = new EnrollmentStore();
            store.Fingers.Add(Finger("a", 1, 2, 3));
            var matcher = new Matcher((probe, gallery) => 1399);

            MatchEvaluation result = matcher.Evaluate(Template(1), store, 1400);

            Assert.False(result.Matched);
            Assert.Equal(1399, result.BestScore);
        }

        [Fact]
        public void Evaluate_WithNoEnrolledFingers_IsUnmatched()
        {
            var matcher = new Matcher((probe, gallery) => 10000);

            MatchEvaluation result = matcher.Evaluate(Template(1), new EnrollmentStore(), 1400);

            Assert.False(result.Matched);
            Assert.Equal(0, result.BestScore);
            Assert.Null(result.BestFinger);
        }

        [Fact]
        public void Evaluate_RejectsEmptyProbe()
        {
            var matcher = new Matcher((probe, gallery) => 10000);

            Assert.Throws<ArgumentException>(() => matcher.Evaluate(new byte[0], new EnrollmentStore(), 1400));
        }

        [Fact]
        public void CheckPairwise_ThreeMatchingSamples_Passes()
        {
            var matcher = new Matcher((probe, gallery) =>
                probe[0] == gallery[0] ? 2000 : 500);
            IList<byte[]> samples = new List<byte[]> { Template(1), Template(1), Template(1) };

            PairwiseEvaluation result = matcher.CheckPairwise(samples, 1400);

            Assert.True(result.AllMatched);
            Assert.Equal(3, result.PairCount);
            Assert.Equal(2000, result.MinimumScore);
            Assert.Equal(2000, result.MaximumScore);
        }

        [Fact]
        public void CheckPairwise_OneMismatchedSample_Fails()
        {
            var matcher = new Matcher((probe, gallery) =>
            {
                bool probeA = probe[0] == 1;
                bool galleryA = gallery[0] == 1;
                return probeA == galleryA ? 2000 : 500;
            });
            IList<byte[]> samples = new List<byte[]> { Template(1), Template(1), Template(2) };

            PairwiseEvaluation result = matcher.CheckPairwise(samples, 1400);

            Assert.False(result.AllMatched);
            Assert.Equal(3, result.PairCount);
            Assert.Equal(500, result.MinimumScore);
            Assert.Equal(2000, result.MaximumScore);
        }

        [Fact]
        public void CheckPairwise_RejectsSingleSample()
        {
            var matcher = new Matcher((probe, gallery) => 2000);
            PairwiseEvaluation result = matcher.CheckPairwise(new List<byte[]> { Template(1) }, 1400);

            Assert.False(result.AllMatched);
            Assert.Equal(0, result.PairCount);
        }
    }
}
