using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>Easing curves (t in 0..1).</summary>
    internal static class Ease
    {
        /// <summary>Exponential-style ease-out: fast start, gentle settle.</summary>
        public static float OutCubic(float t)
        {
            float u = 1f - Clamp(t);
            return 1f - u * u * u;
        }

        public static float OutQuint(float t)
        {
            float u = 1f - Clamp(t);
            return 1f - u * u * u * u * u;
        }

        public static float InOutCubic(float t)
        {
            t = Clamp(t);
            return t < 0.5f ? 4f * t * t * t : 1f - (float)Math.Pow(-2f * t + 2f, 3) / 2f;
        }

        /// <summary>Ease-out with a small overshoot, for a pop.</summary>
        public static float OutBack(float t)
        {
            t = Clamp(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * (float)Math.Pow(t - 1f, 3) + c1 * (float)Math.Pow(t - 1f, 2);
        }

        /// <summary>Damped side-to-side offset for a "no" shake, in units of amplitude.</summary>
        public static float Shake(float t)
        {
            t = Clamp(t);
            return (float)(Math.Sin(t * Math.PI * 5.0) * (1.0 - t));
        }

        public static float Clamp(float t)
        {
            return t < 0f ? 0f : (t > 1f ? 1f : t);
        }
    }

    /// <summary>
    /// One shared UI-thread timer driving short animations. Each animation reports progress 0..1
    /// through its callback; when Windows animation effects are turned off, animations jump to
    /// their end state.
    /// </summary>
    internal static class Animator
    {
        private static readonly List<Animation> Running = new List<Animation>();
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static Timer _timer;

        /// <summary>False when the user turned off "Animation effects" in Windows settings.</summary>
        public static bool MotionEnabled
        {
            get
            {
                try
                {
                    bool enabled;
                    if (SystemParametersInfo(0x1042 /* SPI_GETCLIENTAREAANIMATION */, 0, out enabled, 0))
                    {
                        return enabled;
                    }
                }
                catch
                {
                    // Assume enabled.
                }

                return true;
            }
        }

        /// <summary>Seconds since the process started; used by looping animations.</summary>
        public static double Now
        {
            get { return Clock.Elapsed.TotalSeconds; }
        }

        /// <summary>
        /// Runs <paramref name="update"/> with progress 0..1 over <paramref name="durationMs"/>.
        /// The animation stops early if <paramref name="owner"/> is disposed.
        /// </summary>
        public static Animation Start(Control owner, int durationMs, Action<float> update, Action done = null, int delayMs = 0)
        {
            var anim = new Animation(owner, durationMs, delayMs, update, done);
            if (!MotionEnabled || durationMs <= 0)
            {
                anim.Finish();
                return anim;
            }

            anim.StartedAt = Now;
            Running.Add(anim);
            EnsureTimer();
            return anim;
        }

        /// <summary>Calls <paramref name="tick"/> every frame until it returns false or the owner is disposed.</summary>
        public static Animation Loop(Control owner, Func<double, bool> tick)
        {
            var anim = new Animation(owner, tick);
            if (!MotionEnabled)
            {
                return anim;
            }

            anim.StartedAt = Now;
            Running.Add(anim);
            EnsureTimer();
            return anim;
        }

        private static void EnsureTimer()
        {
            if (_timer == null)
            {
                _timer = new Timer { Interval = 15 };
                _timer.Tick += OnTick;
            }

            if (!_timer.Enabled)
            {
                _timer.Start();
            }
        }

        private static void OnTick(object sender, EventArgs e)
        {
            double now = Now;
            Animation[] snapshot = Running.ToArray();
            foreach (Animation anim in snapshot)
            {
                if (anim.Stopped || anim.Owner == null || anim.Owner.IsDisposed)
                {
                    Running.Remove(anim);
                    continue;
                }

                try
                {
                    if (anim.LoopTick != null)
                    {
                        if (!anim.LoopTick(now - anim.StartedAt))
                        {
                            anim.Stopped = true;
                            Running.Remove(anim);
                        }

                        continue;
                    }

                    double elapsed = (now - anim.StartedAt) * 1000.0 - anim.DelayMs;
                    if (elapsed < 0)
                    {
                        continue;
                    }

                    float t = (float)Math.Min(1.0, elapsed / anim.DurationMs);
                    anim.Update(t);
                    if (t >= 1f)
                    {
                        Running.Remove(anim);
                        anim.Stopped = true;
                        if (anim.Done != null)
                        {
                            anim.Done();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Running.Remove(anim);
                    anim.Stopped = true;
                    Log.Warn("Animation stopped: " + ex.Message);
                }
            }

            if (Running.Count == 0)
            {
                _timer.Stop();
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(int action, int param, out bool value, int winIni);
    }

    /// <summary>A running animation; call <see cref="Stop"/> to cancel it.</summary>
    internal sealed class Animation
    {
        internal readonly Control Owner;
        internal readonly int DurationMs;
        internal readonly int DelayMs;
        internal readonly Action<float> Update;
        internal readonly Action Done;
        internal readonly Func<double, bool> LoopTick;
        internal double StartedAt;
        internal bool Stopped;

        internal Animation(Control owner, int durationMs, int delayMs, Action<float> update, Action done)
        {
            Owner = owner;
            DurationMs = Math.Max(1, durationMs);
            DelayMs = Math.Max(0, delayMs);
            Update = update;
            Done = done;
        }

        internal Animation(Control owner, Func<double, bool> loopTick)
        {
            Owner = owner;
            LoopTick = loopTick;
            DurationMs = 1;
        }

        public bool IsRunning
        {
            get { return !Stopped; }
        }

        public void Stop()
        {
            Stopped = true;
        }

        internal void Finish()
        {
            Stopped = true;
            if (Owner != null && Owner.IsDisposed)
            {
                return;
            }

            if (Update != null)
            {
                Update(1f);
            }

            if (Done != null)
            {
                Done();
            }
        }
    }
}
