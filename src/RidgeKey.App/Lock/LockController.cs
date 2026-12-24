using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>
    /// Owns the Phase 1 lock session: overlays on every monitor, keyboard hook, capture/match loop,
    /// retry counting, and fallback to the real Windows lock screen.
    /// </summary>
    internal sealed class LockController : IDisposable
    {
        private readonly IFingerprintDevice _device;
        private readonly AppSettings _settings;
        private readonly Func<EnrollmentStore> _getStore;
        private readonly SynchronizationContext _uiContext;
        private readonly List<OverlayForm> _overlays = new List<OverlayForm>();
        private readonly object _stateSync = new object();

        private KeyboardHook _hook;
        private CancellationTokenSource _cts;
        private Task _loopTask;
        private bool _locked;
        private long _generation;
        private bool _displayHandlerAttached;
        private bool _disposed;
        private string _lastStatusText = string.Empty;
        private StatusTone _lastTone = StatusTone.Normal;
        private int _lastFailedAttempts;

        public LockController(IFingerprintDevice device, AppSettings settings, Func<EnrollmentStore> getStore)
        {
            _device = device;
            _settings = settings;
            _getStore = getStore;
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            _device.Attached += OnDeviceAttached;
            _device.Detached += OnDeviceDetached;
        }

        public bool IsLocked
        {
            get
            {
                lock (_stateSync)
                {
                    return _locked;
                }
            }
        }

        public event EventHandler Locked;

        public event EventHandler Unlocked;

        /// <summary>Call on the UI thread. Returns false when already locked or nothing is enrolled.</summary>
        public bool Lock()
        {
            if (IsLocked)
            {
                return false;
            }

            EnrollmentStore store = _getStore();
            if (store == null || store.Fingers == null || store.Fingers.Count == 0 || store.TemplateCount == 0)
            {
                return false;
            }

            EnrollmentStore snapshot = CloneStore(store);
            long generation;
            lock (_stateSync)
            {
                if (_locked)
                {
                    return false;
                }

                _locked = true;
                _generation++;
                generation = _generation;
            }

            try
            {
                bool connected = false;
                try
                {
                    connected = _device.IsConnected;
                }
                catch (Exception ex)
                {
                    Log.Warn("Scanner state check failed: " + ex.Message);
                }

                _lastStatusText = connected
                    ? "Place your finger on the scanner"
                    : "Scanner not connected — plug in the MFS100 scanner";
                _lastTone = connected ? StatusTone.Normal : StatusTone.Warning;

                CreateOverlays();

                _hook = new KeyboardHook();
                _hook.Install();

                if (!_displayHandlerAttached)
                {
                    SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
                    _displayHandlerAttached = true;
                }

                _cts = new CancellationTokenSource();
                CancellationToken token = _cts.Token;

                Log.Info("Lock engaged (" + store.Fingers.Count + " enrolled finger(s), " + store.TemplateCount + " template(s)).");

                _loopTask = Task.Run(() => CaptureLoopAsync(generation, snapshot, token));

                EventHandler handler = Locked;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }

                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Could not engage lock", ex);
                StopLock("Lock failed", true);
                return false;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _device.Attached -= OnDeviceAttached;
            _device.Detached -= OnDeviceDetached;
            StopLock("Application exiting", true);
        }

        private static EnrollmentStore CloneStore(EnrollmentStore source)
        {
            var copy = new EnrollmentStore();
            if (source.Fingers == null)
            {
                return copy;
            }

            foreach (StoredFinger finger in source.Fingers)
            {
                if (finger == null)
                {
                    continue;
                }

                var clone = new StoredFinger
                {
                    Id = finger.Id,
                    Label = finger.Label,
                    CreatedUtc = finger.CreatedUtc
                };

                if (finger.Templates != null)
                {
                    foreach (byte[] template in finger.Templates)
                    {
                        if (template != null)
                        {
                            clone.Templates.Add((byte[])template.Clone());
                        }
                    }
                }

                copy.Fingers.Add(clone);
            }

            return copy;
        }

        private void CreateOverlays()
        {
            Screen[] screens = Screen.AllScreens;
            Screen primary = Screen.PrimaryScreen;
            var created = new List<OverlayForm>();
            OverlayForm primaryForm = null;

            try
            {
                foreach (Screen screen in screens)
                {
                    bool isPrimary = primary == null || string.Equals(screen.DeviceName, primary.DeviceName, StringComparison.OrdinalIgnoreCase);
                    var form = new OverlayForm(isPrimary, screen);
                    form.UseWindowsLockRequested += OnUseWindowsLockRequested;
                    form.SetStatus(_lastStatusText, _lastTone);
                    form.SetAttempts(_lastFailedAttempts, Math.Max(1, _settings.MaxFailedAttempts));
                    created.Add(form);
                    if (isPrimary)
                    {
                        primaryForm = form;
                    }
                }
            }
            catch (Exception ex)
            {
                foreach (OverlayForm form in created)
                {
                    try
                    {
                        form.Dispose();
                    }
                    catch
                    {
                        // Best effort.
                    }
                }

                throw new InvalidOperationException("Could not create the lock overlay.", ex);
            }

            _overlays.AddRange(created);

            // Show secondary monitors first so the primary overlay ends up active.
            foreach (OverlayForm form in created)
            {
                if (!ReferenceEquals(form, primaryForm))
                {
                    form.Show();
                }
            }

            if (primaryForm != null)
            {
                primaryForm.Show();
                primaryForm.Activate();
                primaryForm.BringToFront();
            }
        }

        private void RebuildOverlays()
        {
            if (!IsLocked || _disposed)
            {
                return;
            }

            Log.Info("Display layout changed; rebuilding lock overlays.");
            foreach (OverlayForm form in _overlays)
            {
                try
                {
                    form.UseWindowsLockRequested -= OnUseWindowsLockRequested;
                    form.PrepareClose();
                    form.Close();
                    form.Dispose();
                }
                catch (Exception ex)
                {
                    Log.Warn("Overlay close failed: " + ex.Message);
                }
            }

            _overlays.Clear();

            try
            {
                CreateOverlays();
            }
            catch (Exception ex)
            {
                Log.Error("Could not rebuild lock overlays", ex);
            }
        }

        private async Task CaptureLoopAsync(long generation, EnrollmentStore snapshot, CancellationToken ct)
        {
            var matcher = new Matcher((probe, gallery) => _device.MatchIso(probe, gallery));
            int timeoutMs = Math.Max(2000, _settings.CaptureTimeoutSeconds * 1000);
            int maxFailures = Math.Max(1, _settings.MaxFailedAttempts);
            int failedAttempts = 0;
            SetAttempts(0, maxFailures);
            bool scannerErrorLogged = false;
            string lastText = null;
            StatusTone lastTone = StatusTone.Normal;

            // The result of a rejected read stays up until the next read instead of flashing past.
            bool keepMessage = false;

            try
            {
                while (!ct.IsCancellationRequested && IsGenerationActive(generation))
                {
                    if (!_device.IsConnected)
                    {
                        SetLoopStatus(ref lastText, ref lastTone, "Scanner not connected — plug in the MFS100 scanner", StatusTone.Warning);
                        await Task.Delay(600, ct).ConfigureAwait(false);
                        continue;
                    }

                    if (!keepMessage)
                    {
                        SetLoopStatus(ref lastText, ref lastTone, "Place your finger on the scanner", StatusTone.Normal);
                    }

                    keepMessage = false;

                    CaptureResult result;
                    try
                    {
                        result = await _device.CaptureAsync(timeoutMs, ct).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("Capture call failed: " + ex.GetType().Name + ": " + ex.Message);
                        result = CaptureResult.Fail(CaptureOutcome.Error, -1, ex.Message);
                    }

                    if (ct.IsCancellationRequested || !IsGenerationActive(generation))
                    {
                        break;
                    }

                    if (!result.Success)
                    {
                        if (result.Outcome == CaptureOutcome.Canceled)
                        {
                            break;
                        }

                        if (result.Outcome == CaptureOutcome.Timeout || result.Outcome == CaptureOutcome.NoFinger)
                        {
                            SetLoopStatus(ref lastText, ref lastTone, "Place your finger on the scanner", StatusTone.Normal);
                            await Task.Delay(100, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (result.Outcome == CaptureOutcome.LowQuality)
                        {
                            SetLoopStatus(ref lastText, ref lastTone, "Low-quality read — place your finger flat and cover the scanner", StatusTone.Warning);
                            keepMessage = true;
                            await Task.Delay(200, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (result.Outcome == CaptureOutcome.Disconnected)
                        {
                            SetLoopStatus(ref lastText, ref lastTone, "Scanner disconnected — reconnect the MFS100 or use Windows lock", StatusTone.Warning);
                            await Task.Delay(500, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (!scannerErrorLogged)
                        {
                            scannerErrorLogged = true;
                            Log.Warn("Scanner capture error: " + result.ErrorMessage + " (code " + result.ErrorCode + ").");
                        }

                        SetLoopStatus(ref lastText, ref lastTone, "Scanner error — reconnect the MFS100 or use Windows lock", StatusTone.Warning);
                        await Task.Delay(500, ct).ConfigureAwait(false);
                        continue;
                    }

                    scannerErrorLogged = false;

                    if (result.Quality < _settings.MinQuality)
                    {
                        SetLoopStatus(ref lastText, ref lastTone, "Low-quality read — press firmly and try again", StatusTone.Warning);
                        keepMessage = true;
                        await Task.Delay(200, ct).ConfigureAwait(false);
                        continue;
                    }

                    MatchEvaluation evaluation;
                    try
                    {
                        evaluation = matcher.Evaluate(result.IsoTemplate, snapshot, _settings.MatchThreshold);
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("Fingerprint match error: " + ex.GetType().Name + ": " + ex.Message);
                        SetLoopStatus(ref lastText, ref lastTone, "Scanner error — reconnect the MFS100 or use Windows lock", StatusTone.Warning);
                        await Task.Delay(400, ct).ConfigureAwait(false);
                        continue;
                    }

                    if (evaluation.Matched)
                    {
                        PostToUi(delegate { UnlockFromMatch(generation); });
                        return;
                    }

                    failedAttempts++;
                    SetAttempts(failedAttempts, maxFailures);
                    Log.Info("Fingerprint did not match (" + failedAttempts + "/" + maxFailures + ").");

                    if (failedAttempts >= maxFailures)
                    {
                        Log.Warn("Maximum failed fingerprint attempts reached; falling back to Windows lock.");
                        PostToUi(delegate { FallbackToWindowsLock(generation, "Too many failed fingerprint attempts"); });
                        return;
                    }

                    SetLoopStatus(
                        ref lastText,
                        ref lastTone,
                        "Fingerprint not recognized — try again (" + failedAttempts + "/" + maxFailures + ")",
                        StatusTone.Error);
                    keepMessage = true;
                    await Task.Delay(300, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Expected when the lock session ends.
            }
            catch (Exception ex)
            {
                Log.Error("Capture loop failed", ex);
                PostToUi(delegate { FallbackToWindowsLock(generation, "Capture loop error"); });
            }
        }

        private bool IsGenerationActive(long generation)
        {
            lock (_stateSync)
            {
                return _locked && _generation == generation;
            }
        }

        private void SetLoopStatus(ref string lastText, ref StatusTone lastTone, string text, StatusTone tone)
        {
            if (string.Equals(lastText, text, StringComparison.Ordinal) && lastTone == tone)
            {
                return;
            }

            lastText = text;
            lastTone = tone;
            SetStatus(text, tone);
        }

        private void SetAttempts(int failed, int max)
        {
            PostToUi(delegate
            {
                _lastFailedAttempts = failed;
                foreach (OverlayForm form in _overlays)
                {
                    try
                    {
                        form.SetAttempts(failed, max);
                    }
                    catch
                    {
                        // Overlay is closing.
                    }
                }
            });
        }

        private void SetStatus(string text, StatusTone tone)
        {
            PostToUi(delegate
            {
                if (!IsLocked)
                {
                    return;
                }

                _lastStatusText = text;
                _lastTone = tone;
                foreach (OverlayForm form in _overlays)
                {
                    if (!form.IsDisposed)
                    {
                        form.SetStatus(text, tone);
                    }
                }
            });
        }

        private void PostToUi(Action action)
        {
            _uiContext.Post(delegate
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Log.Error("UI callback failed", ex);
                }
            }, null);
        }

        private void UnlockFromMatch(long generation)
        {
            if (!IsLocked || !IsGenerationActive(generation))
            {
                return;
            }

            Log.Info("Unlocked with fingerprint.");

            // Show the green tick for a moment before the overlay closes. The lock stays fully
            // in force during the pause; it ends only if this same lock session is still active.
            SetStatus("Fingerprint recognized", StatusTone.Success);
            var pause = new System.Windows.Forms.Timer { Interval = Animator.MotionEnabled ? 520 : 1 };
            pause.Tick += delegate
            {
                pause.Stop();
                pause.Dispose();
                if (IsLocked && IsGenerationActive(generation))
                {
                    StopLock("Fingerprint matched", false);
                }
            };
            pause.Start();
        }

        private void FallbackToWindowsLock(long generation, string reason)
        {
            if (!IsLocked || !IsGenerationActive(generation))
            {
                return;
            }

            Log.Info("Falling back to Windows lock: " + reason + ".");
            StopLock("Fallback to Windows lock (" + reason + ")", false);
            try
            {
                Native.LockWorkStation();
            }
            catch (Exception ex)
            {
                Log.Error("LockWorkStation failed", ex);
            }
        }

        private void OnUseWindowsLockRequested(object sender, EventArgs e)
        {
            if (!IsLocked)
            {
                return;
            }

            long generation;
            lock (_stateSync)
            {
                generation = _generation;
            }

            FallbackToWindowsLock(generation, "Use Windows lock button");
        }

        private void StopLock(string reason, bool silent)
        {
            bool wasLocked;
            lock (_stateSync)
            {
                wasLocked = _locked;
                _locked = false;
                _generation++;
            }

            if (!wasLocked && _overlays.Count == 0 && _hook == null)
            {
                return;
            }

            try
            {
                if (_hook != null)
                {
                    _hook.Uninstall();
                    _hook.Dispose();
                    _hook = null;
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Keyboard hook cleanup failed: " + ex.Message);
            }

            try
            {
                if (_displayHandlerAttached)
                {
                    SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                    _displayHandlerAttached = false;
                }
            }
            catch
            {
                // Best effort.
            }

            CancellationTokenSource cts = _cts;
            _cts = null;
            if (cts != null)
            {
                try
                {
                    cts.Cancel();
                }
                catch
                {
                    // Best effort.
                }
            }

            foreach (OverlayForm form in _overlays)
            {
                try
                {
                    form.UseWindowsLockRequested -= OnUseWindowsLockRequested;
                    form.PrepareClose();
                    form.Close();
                    form.Dispose();
                }
                catch (Exception ex)
                {
                    Log.Warn("Overlay close failed: " + ex.Message);
                }
            }

            _overlays.Clear();
            _lastStatusText = string.Empty;

            if (wasLocked)
            {
                if (!silent)
                {
                    Log.Info("Lock released: " + reason + ".");
                }

                EventHandler handler = Unlocked;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (!IsLocked)
            {
                return;
            }

            PostToUi(RebuildOverlays);
        }

        private void OnDeviceAttached(object sender, EventArgs e)
        {
            if (IsLocked)
            {
                SetStatus("Scanner reconnected — place your finger on the scanner", StatusTone.Normal);
            }
        }

        private void OnDeviceDetached(object sender, EventArgs e)
        {
            if (IsLocked)
            {
                SetStatus("Scanner disconnected — reconnect the MFS100 or use Windows lock", StatusTone.Warning);
            }
        }
    }
}
