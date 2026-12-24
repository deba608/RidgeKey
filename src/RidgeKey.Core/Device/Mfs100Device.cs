using System;
using System.Threading;
using System.Threading.Tasks;
using MANTRA;

namespace RidgeKey.Core
{
    /// <summary>
    /// Wraps the x86 .NET Framework MANTRA MFS100 SDK behind a thread-safe device API.
    /// All SDK calls are serialized through one gate; capture runs on a dedicated worker thread.
    /// </summary>
    public sealed class Mfs100Device : IFingerprintDevice
    {
        private const int ErrSuccess = 0;
        private const int ErrNotGoodImage = -1115;
        private const int ErrBlankImage = -1114;
        private const int ErrTimeout = -1140;
        private const int ErrNoDevice = -1307;
        private const int ErrNotInitialized = -1309;
        private const int ErrBadQuality = -1318;
        private const int ErrCapturingStopped = -1319;
        private const int ErrLatentFinger = -1320;
        private const int ErrNoFingerPlacement = -1324;
        private const int ErrCorruptSerial = -1314;
        private const int ErrUnknownSensor = -1142;
        private const int ErrFirmwareLoad = -1317;
        private const int ErrSyncProblem = -1139;

        private readonly object _gate = new object();
        private readonly MANTRA.MFS100 _sdk;
        private bool _initialized;
        private bool _disposed;
        private bool _initFailureLogged;
        private volatile bool _connected;

        // Set when the scanner is unplugged or reports "not initialized": the SDK session is
        // stale after a replug, so the next refresh calls Uninit() + Init() again.
        private volatile bool _reinitRequired;
        private volatile bool _resetting;
        private volatile ScannerInfo _info = new ScannerInfo { Make = "MANTRA", Model = "MFS100" };

        public Mfs100Device()
        {
            _sdk = new MANTRA.MFS100();
            _sdk.OnMFS100Attached += HandleSdkAttached;
            _sdk.OnMFS100Detached += HandleSdkDetached;
        }

        public event EventHandler Attached;

        public event EventHandler Detached;

        public ScannerInfo Info
        {
            get { return _info; }
        }

        /// <summary>
        /// Never blocks an active capture. Acquires the gate only when the scanner is idle, so a
        /// UI poll during capture returns the last known connection state immediately.
        /// </summary>
        public bool IsConnected
        {
            get
            {
                if (_disposed)
                {
                    return false;
                }

                if (!Monitor.TryEnter(_gate))
                {
                    return _connected;
                }

                try
                {
                    return RefreshConnectionLocked();
                }
                finally
                {
                    Monitor.Exit(_gate);
                }
            }
        }

        public Task<CaptureResult> CaptureAsync(int timeoutMs, CancellationToken ct)
        {
            if (_disposed)
            {
                return Task.FromResult(CaptureResult.Fail(CaptureOutcome.Error, 0, "Scanner has been closed."));
            }

            if (timeoutMs < 500)
            {
                timeoutMs = 500;
            }

            return Task.Factory.StartNew(
                () => CaptureCore(timeoutMs, ct),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }

        public int MatchIso(byte[] probeIso, byte[] galleryIso)
        {
            if (probeIso == null || probeIso.Length == 0)
            {
                throw new ArgumentException("Probe template is empty.", "probeIso");
            }

            if (galleryIso == null || galleryIso.Length == 0)
            {
                throw new ArgumentException("Gallery template is empty.", "galleryIso");
            }

            lock (_gate)
            {
                if (_disposed)
                {
                    throw new FingerprintException("Scanner has been closed.", ErrNotInitialized);
                }

                if (!RefreshConnectionLocked())
                {
                    throw new FingerprintException("Scanner not connected.", ErrNoDevice);
                }

                try
                {
                    int score = 0;
                    int rc = _sdk.MatchISO(probeIso, galleryIso, ref score);
                    if (rc != ErrSuccess)
                    {
                        throw new FingerprintException(SafeError(rc), rc);
                    }

                    return score;
                }
                catch (FingerprintException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw new FingerprintException("Fingerprint match failed: " + ex.Message, -1);
                }
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _connected = false;
                try
                {
                    _sdk.OnMFS100Attached -= HandleSdkAttached;
                    _sdk.OnMFS100Detached -= HandleSdkDetached;
                }
                catch
                {
                    // Best effort.
                }

                if (_initialized)
                {
                    try
                    {
                        _sdk.Uninit();
                    }
                    catch
                    {
                        // Best effort.
                    }

                    _initialized = false;
                }

                try
                {
                    _sdk.Dispose();
                }
                catch
                {
                    // Best effort.
                }
            }
        }

        private bool RefreshConnectionLocked()
        {
            if (_disposed)
            {
                return false;
            }

            if (_reinitRequired)
            {
                _reinitRequired = false;
                if (_initialized)
                {
                    _resetting = true;
                    try
                    {
                        _sdk.Uninit();
                    }
                    catch
                    {
                        // The device may already be gone; Init below decides the state.
                    }
                    finally
                    {
                        _resetting = false;
                    }

                    _initialized = false;
                    Log.Info("MFS100 session reset; re-initializing the SDK.");
                }
            }

            if (!_initialized)
            {
                int rc;
                try
                {
                    rc = _sdk.Init();
                }
                catch (Exception ex)
                {
                    if (!_initFailureLogged)
                    {
                        _initFailureLogged = true;
                        Log.Warn("MFS100 SDK Init threw " + ex.GetType().Name + ": " + ex.Message);
                    }

                    _connected = false;
                    return false;
                }

                if (rc != ErrSuccess)
                {
                    if (!_initFailureLogged)
                    {
                        _initFailureLogged = true;
                        Log.Warn("MFS100 not ready: " + SafeError(rc) + " (" + rc + ")");
                    }

                    _connected = false;
                    return false;
                }

                _initialized = true;
                _initFailureLogged = false;
                try
                {
                    Log.Info("MFS100 SDK initialized (v" + _sdk.GetSDKVersion() + ")");
                }
                catch
                {
                    // Version is informational only.
                }
            }

            bool connected;
            try
            {
                connected = _sdk.IsConnected();
            }
            catch
            {
                connected = false;
            }

            _connected = connected;
            if (connected)
            {
                UpdateInfoLocked();
            }

            return connected;
        }

        private void UpdateInfoLocked()
        {
            try
            {
                DeviceInfo di = _sdk.GetDeviceInfo();
                if (di == null)
                {
                    return;
                }

                _info = new ScannerInfo
                {
                    Make = di.Make,
                    Model = di.Model,
                    SerialNo = di.SerialNo,
                    Width = di.Width,
                    Height = di.Height
                };
            }
            catch
            {
                // Keep the last known device info.
            }
        }

        private CaptureResult CaptureCore(int timeoutMs, CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
            {
                return CaptureResult.Canceled();
            }

            lock (_gate)
            {
                if (_disposed)
                {
                    return CaptureResult.Fail(CaptureOutcome.Error, 0, "Scanner has been closed.");
                }

                if (!RefreshConnectionLocked())
                {
                    return CaptureResult.Fail(CaptureOutcome.Disconnected, ErrNoDevice, "Scanner not connected.");
                }

                try
                {
                    FingerData data = null;
                    int rc = _sdk.AutoCapture(ref data, timeoutMs, false, true);
                    _connected = SafeIsConnected();

                    if (ct.IsCancellationRequested)
                    {
                        return CaptureResult.Canceled();
                    }

                    if (rc != ErrSuccess)
                    {
                        return ClassifyCaptureError(rc);
                    }

                    if (data == null || data.ISOTemplate == null || data.ISOTemplate.Length == 0)
                    {
                        return CaptureResult.Fail(CaptureOutcome.Error, rc, "The scanner returned no fingerprint template.");
                    }

                    byte[] iso = (byte[])data.ISOTemplate.Clone();
                    return CaptureResult.Ok(iso, data.Quality, data.Nfiq);
                }
                catch (Exception ex)
                {
                    _connected = SafeIsConnected();
                    Log.Error("MFS100 AutoCapture failed", ex);
                    return CaptureResult.Fail(CaptureOutcome.Error, -1, ex.Message);
                }
            }
        }

        private bool SafeIsConnected()
        {
            try
            {
                return _sdk.IsConnected();
            }
            catch
            {
                return false;
            }
        }

        private CaptureResult ClassifyCaptureError(int rc)
        {
            if (rc == ErrTimeout)
            {
                return CaptureResult.Fail(CaptureOutcome.Timeout, rc, "No finger was detected before the timeout.");
            }

            if (rc == ErrNoFingerPlacement)
            {
                return CaptureResult.Fail(CaptureOutcome.NoFinger, rc, "Place the fingertip flat and fully on the scanner.");
            }

            if (rc == ErrNotGoodImage || rc == ErrBlankImage || rc == ErrBadQuality || rc == ErrLatentFinger)
            {
                return CaptureResult.Fail(CaptureOutcome.LowQuality, rc, "The fingerprint image quality was too low.");
            }

            if (rc == ErrCapturingStopped)
            {
                return CaptureResult.Fail(CaptureOutcome.Canceled, rc, "Capture stopped.");
            }

            if (rc == ErrNoDevice || rc == ErrNotInitialized || rc == ErrSyncProblem)
            {
                _connected = false;
                _reinitRequired = true;
                return CaptureResult.Fail(CaptureOutcome.Disconnected, rc, "Scanner disconnected.");
            }

            if (rc == ErrCorruptSerial || rc == ErrUnknownSensor || rc == ErrFirmwareLoad)
            {
                return CaptureResult.Fail(CaptureOutcome.Error, rc, SafeError(rc));
            }

            return CaptureResult.Fail(CaptureOutcome.Error, rc, SafeError(rc));
        }

        private string SafeError(int rc)
        {
            try
            {
                string message = _sdk.GetErrorMsg(rc);
                if (!string.IsNullOrEmpty(message) && !message.Contains("not evaulated"))
                {
                    return message;
                }
            }
            catch
            {
                // Fall through to the generic text.
            }

            return "Scanner error (" + rc + ").";
        }

        private void HandleSdkAttached()
        {
            if (_disposed)
            {
                return;
            }

            _connected = true;
            EventHandler handler = Attached;
            if (handler != null)
            {
                try
                {
                    handler(this, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    Log.Warn("Attached handler failed: " + ex.Message);
                }
            }
        }

        private void HandleSdkDetached()
        {
            if (_disposed)
            {
                return;
            }

            _connected = false;
            if (!_resetting)
            {
                _reinitRequired = true;
            }

            EventHandler handler = Detached;
            if (handler != null)
            {
                try
                {
                    handler(this, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    Log.Warn("Detached handler failed: " + ex.Message);
                }
            }
        }
    }
}
