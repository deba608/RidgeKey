using System;
using System.Collections.Generic;

namespace RidgeKey.Service
{
    /// <summary>
    /// Verify rate limit (PHASE2-DESIGN.md §3, SECURITY.md T9): after <see cref="MaxFailures"/>
    /// non-matching fingers inside <see cref="Window"/>, every verify returns <c>locked_out</c>
    /// for <see cref="LockoutDuration"/>. Only real non-matches count; timeouts, cancels and
    /// device errors do not. State is in memory only, so a service restart clears it.
    /// </summary>
    public sealed class AttemptLimiter
    {
        public const int DefaultMaxFailures = 5;

        private readonly object _sync = new object();
        private readonly Queue<DateTime> _failures = new Queue<DateTime>();
        private readonly Func<DateTime> _clock;
        private DateTime _lockedUntilUtc = DateTime.MinValue;

        public AttemptLimiter(Func<DateTime> utcClock = null)
            : this(DefaultMaxFailures, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), utcClock)
        {
        }

        public AttemptLimiter(int maxFailures, TimeSpan window, TimeSpan lockoutDuration, Func<DateTime> utcClock = null)
        {
            if (maxFailures < 1)
            {
                throw new ArgumentOutOfRangeException("maxFailures");
            }

            MaxFailures = maxFailures;
            Window = window;
            LockoutDuration = lockoutDuration;
            _clock = utcClock ?? (() => DateTime.UtcNow);
        }

        public int MaxFailures { get; private set; }

        public TimeSpan Window { get; private set; }

        public TimeSpan LockoutDuration { get; private set; }

        /// <summary>True while locked out; <paramref name="remaining"/> is the time left.</summary>
        public bool IsLockedOut(out TimeSpan remaining)
        {
            lock (_sync)
            {
                DateTime now = _clock();
                if (now < _lockedUntilUtc)
                {
                    remaining = _lockedUntilUtc - now;
                    return true;
                }

                remaining = TimeSpan.Zero;
                return false;
            }
        }

        /// <summary>Records a non-match. Returns true if this failure started a lockout.</summary>
        public bool RecordFailure()
        {
            lock (_sync)
            {
                DateTime now = _clock();
                Prune(now);
                _failures.Enqueue(now);
                if (_failures.Count >= MaxFailures)
                {
                    _failures.Clear();
                    _lockedUntilUtc = now + LockoutDuration;
                    return true;
                }

                return false;
            }
        }

        public void RecordSuccess()
        {
            lock (_sync)
            {
                _failures.Clear();
            }
        }

        private void Prune(DateTime now)
        {
            while (_failures.Count > 0 && now - _failures.Peek() > Window)
            {
                _failures.Dequeue();
            }
        }
    }
}
