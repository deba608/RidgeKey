using System;
using Xunit;

namespace RidgeKey.Service.Tests
{
    public class AttemptLimiterTests
    {
        [Fact]
        public void Defaults_match_the_design()
        {
            var limiter = new AttemptLimiter();
            Assert.Equal(5, limiter.MaxFailures);
            Assert.Equal(TimeSpan.FromMinutes(5), limiter.Window);
            Assert.Equal(TimeSpan.FromMinutes(15), limiter.LockoutDuration);
        }

        [Fact]
        public void Failures_outside_the_window_do_not_count()
        {
            var clock = new TestClock();
            var limiter = new AttemptLimiter(clock.Get);
            for (int i = 0; i < 4; i++)
            {
                Assert.False(limiter.RecordFailure());
            }

            clock.Now = clock.Now.AddMinutes(5).AddSeconds(1);
            Assert.False(limiter.RecordFailure());
            TimeSpan remaining;
            Assert.False(limiter.IsLockedOut(out remaining));
        }

        [Fact]
        public void Fifth_failure_in_window_locks_for_fifteen_minutes()
        {
            var clock = new TestClock();
            var limiter = new AttemptLimiter(clock.Get);
            for (int i = 0; i < 4; i++)
            {
                limiter.RecordFailure();
                clock.Now = clock.Now.AddMinutes(1);
            }

            Assert.True(limiter.RecordFailure());
            TimeSpan remaining;
            Assert.True(limiter.IsLockedOut(out remaining));
            Assert.Equal(TimeSpan.FromMinutes(15), remaining);

            clock.Now = clock.Now.AddMinutes(15);
            Assert.False(limiter.IsLockedOut(out remaining));

            // The count starts again after a lockout.
            Assert.False(limiter.RecordFailure());
        }

        [Fact]
        public void Success_resets_the_count()
        {
            var limiter = new AttemptLimiter(new TestClock().Get);
            for (int i = 0; i < 4; i++)
            {
                limiter.RecordFailure();
            }

            limiter.RecordSuccess();
            Assert.False(limiter.RecordFailure());
        }
    }
}
