using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using RidgeKey.Core;
using RidgeKey.Service.Protocol;
using RidgeKey.Service.Storage;

namespace RidgeKey.Service
{
    /// <summary>Opens the scanner for one operation. The service never keeps the SDK open while idle (ADR-005).</summary>
    public interface IDeviceProvider
    {
        IFingerprintDevice Open();
    }

    public sealed class Mfs100DeviceProvider : IDeviceProvider
    {
        public IFingerprintDevice Open()
        {
            return new Mfs100Device();
        }
    }

    public sealed class EngineOptions
    {
        public const int DefaultTimeoutMs = 10000;
        public const int MaxTimeoutMs = 30000;
        public const int MinTimeoutMs = 1000;

        public EngineOptions()
        {
            MatchThreshold = AppSettings.DefaultMatchThreshold;
            MinQuality = AppSettings.DefaultMinQuality;
            ReleaseCredential = true;
        }

        public int MatchThreshold { get; set; }

        public int MinQuality { get; set; }

        /// <summary>
        /// False in the console host: <c>verify</c> never returns a password and
        /// <c>set_credential</c> is refused (ADR-010).
        /// </summary>
        public bool ReleaseCredential { get; set; }
    }

    /// <summary>Enrollment samples held by one setup-pipe connection. Cleared when the connection ends.</summary>
    public sealed class EnrollmentSession : IDisposable
    {
        private readonly List<byte[]> _samples = new List<byte[]>();

        public int Count
        {
            get { return _samples.Count; }
        }

        internal List<byte[]> Samples
        {
            get { return _samples; }
        }

        public void Clear()
        {
            foreach (byte[] sample in _samples)
            {
                if (sample != null)
                {
                    Array.Clear(sample, 0, sample.Length);
                }
            }

            _samples.Clear();
        }

        public void Dispose()
        {
            Clear();
        }
    }

    /// <summary>
    /// All biometric and credential work of the service. Pipe-independent, so tests drive it with a
    /// fake <see cref="IFingerprintDevice"/>. Only one scanner operation runs at a time; a second
    /// one gets <c>busy</c>. Responses never contain templates, images or match scores.
    /// </summary>
    public sealed class BiometricEngine : IDisposable
    {
        private const int MaxLabelLength = 40;

        private readonly IDeviceProvider _devices;
        private readonly ILogonTemplateStore _templates;
        private readonly ICredentialStore _credentials;
        private readonly AttemptLimiter _limiter;
        private readonly EngineOptions _options;
        private readonly SemaphoreSlim _deviceGate = new SemaphoreSlim(1, 1);
        private readonly object _storeSync = new object();
        private readonly object _cancelSync = new object();
        private CancellationTokenSource _currentOperation;

        public BiometricEngine(
            IDeviceProvider devices,
            ILogonTemplateStore templates,
            ICredentialStore credentials,
            AttemptLimiter limiter,
            EngineOptions options)
        {
            if (devices == null)
            {
                throw new ArgumentNullException("devices");
            }

            if (templates == null)
            {
                throw new ArgumentNullException("templates");
            }

            if (credentials == null)
            {
                throw new ArgumentNullException("credentials");
            }

            _devices = devices;
            _templates = templates;
            _credentials = credentials;
            _limiter = limiter ?? new AttemptLimiter();
            _options = options ?? new EngineOptions();
        }

        public EngineOptions Options
        {
            get { return _options; }
        }

        public ServiceResponse Status()
        {
            var response = ServiceResponse.Of(Results.Ok);
            response.Enrolled = LoadTemplates().TemplateCount > 0;
            if (_options.ReleaseCredential)
            {
                StoredCredential credential = _credentials.Load();
                response.CredentialReady = credential != null && !credential.Stale;
            }

            if (!_deviceGate.Wait(0))
            {
                // A capture is running, so the scanner is attached.
                response.Device = "busy";
                return response;
            }

            try
            {
                using (IFingerprintDevice device = _devices.Open())
                {
                    response.Device = device.IsConnected ? "connected" : "disconnected";
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Service: status could not open the scanner (" + ex.GetType().Name + ").");
                response.Device = "disconnected";
            }
            finally
            {
                _deviceGate.Release();
            }

            return response;
        }

        /// <summary>
        /// Captures one finger and matches it against the logon templates.
        /// With <paramref name="releaseCredential"/> a match returns the stored account.
        /// </summary>
        public async Task<ServiceResponse> VerifyAsync(string userSid, int timeoutMs, bool releaseCredential, CancellationToken ct)
        {
            TimeSpan remaining;
            if (_limiter.IsLockedOut(out remaining))
            {
                return LockedOut(remaining);
            }

            EnrollmentStore store = LoadTemplates();
            if (store.TemplateCount == 0)
            {
                return ServiceResponse.Of(Results.NeedsSetup, "No fingerprint is enrolled for logon.");
            }

            StoredCredential credential = null;
            bool release = releaseCredential && _options.ReleaseCredential;
            if (release)
            {
                credential = _credentials.Load();
                if (credential == null || credential.Stale)
                {
                    return ServiceResponse.Of(Results.NeedsSetup, "Run RidgeKey setup to store the Windows password.");
                }

                if (!string.IsNullOrEmpty(userSid) && !string.Equals(userSid, credential.UserSid, StringComparison.OrdinalIgnoreCase))
                {
                    return ServiceResponse.Of(Results.NeedsSetup, "RidgeKey is set up for another account.");
                }
            }

            if (!_deviceGate.Wait(0))
            {
                return ServiceResponse.Of(Results.Busy, "The scanner is in use.");
            }

            CancellationTokenSource cts = BeginOperation(ct);
            try
            {
                using (IFingerprintDevice device = _devices.Open())
                {
                    if (!device.IsConnected)
                    {
                        return ServiceResponse.Of(Results.NoDevice, "Scanner not connected.");
                    }

                    CaptureAttempt attempt = await CaptureGoodSampleAsync(device, ClampTimeout(timeoutMs), false, cts.Token).ConfigureAwait(false);
                    if (attempt.Failure != null)
                    {
                        return attempt.Failure;
                    }

                    byte[] probe = attempt.Sample.IsoTemplate;
                    try
                    {
                        MatchEvaluation evaluation = new Matcher(device.MatchIso).Evaluate(probe, store, _options.MatchThreshold);
                        if (!evaluation.Matched)
                        {
                            bool lockedNow = _limiter.RecordFailure();
                            Log.Info("Service: verify no match" + (lockedNow ? "; lockout started." : "."));
                            if (lockedNow)
                            {
                                _limiter.IsLockedOut(out remaining);
                                return LockedOut(remaining);
                            }

                            return ServiceResponse.Of(Results.NoMatch);
                        }

                        _limiter.RecordSuccess();
                        Log.Info("Service: verify match" + (release ? "; credential released." : "."));
                        var response = ServiceResponse.Of(Results.Match);
                        if (release)
                        {
                            response.Domain = credential.Domain;
                            response.UserName = credential.UserName;
                            response.Password = credential.Password;
                        }

                        return response;
                    }
                    finally
                    {
                        if (probe != null)
                        {
                            Array.Clear(probe, 0, probe.Length);
                        }
                    }
                }
            }
            catch (FingerprintException ex)
            {
                Log.Warn("Service: verify scanner error " + ex.ErrorCode.ToString(CultureInfo.InvariantCulture) + ".");
                return ServiceResponse.Of(Results.NoDevice, "Scanner error.");
            }
            catch (Exception ex)
            {
                Log.Error("Service: verify failed.", ex);
                return ServiceResponse.Of(Results.Error, "Verification failed.");
            }
            finally
            {
                EndOperation(cts);
                _deviceGate.Release();
            }
        }

        /// <summary>Cancels the running capture, if any.</summary>
        public ServiceResponse Cancel()
        {
            lock (_cancelSync)
            {
                if (_currentOperation != null)
                {
                    _currentOperation.Cancel();
                }
            }

            return ServiceResponse.Of(Results.Ok);
        }

        /// <summary>Marks the stored credential stale after a logon failure (PHASE2-DESIGN.md §6).</summary>
        public ServiceResponse Invalidate()
        {
            lock (_storeSync)
            {
                StoredCredential credential = _credentials.Load();
                if (credential != null && !credential.Stale)
                {
                    credential.Stale = true;
                    _credentials.Save(credential);
                    Log.Warn("Service: stored credential marked stale; setup must run again.");
                }
            }

            return ServiceResponse.Of(Results.Ok);
        }

        /// <summary>Captures one enrollment sample into the connection's session.</summary>
        public async Task<ServiceResponse> CaptureEnrollSampleAsync(EnrollmentSession session, int timeoutMs, CancellationToken ct)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            if (session.Count >= TemplateStore.SamplesPerFinger)
            {
                var full = ServiceResponse.Of(Results.Full, "Three samples captured; commit or reset.");
                full.Samples = session.Count;
                return full;
            }

            if (!_deviceGate.Wait(0))
            {
                return ServiceResponse.Of(Results.Busy, "The scanner is in use.");
            }

            CancellationTokenSource cts = BeginOperation(ct);
            try
            {
                using (IFingerprintDevice device = _devices.Open())
                {
                    if (!device.IsConnected)
                    {
                        return ServiceResponse.Of(Results.NoDevice, "Scanner not connected.");
                    }

                    CaptureAttempt attempt = await CaptureGoodSampleAsync(device, ClampTimeout(timeoutMs), true, cts.Token).ConfigureAwait(false);
                    if (attempt.Failure != null)
                    {
                        attempt.Failure.Samples = session.Count;
                        return attempt.Failure;
                    }

                    CaptureResult capture = attempt.Sample;
                    session.Samples.Add(capture.IsoTemplate);
                    var response = ServiceResponse.Of(Results.Ok);
                    response.Samples = session.Count;
                    response.Quality = capture.Quality;
                    return response;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Service: enrollment capture failed.", ex);
                return ServiceResponse.Of(Results.Error, "Capture failed.");
            }
            finally
            {
                EndOperation(cts);
                _deviceGate.Release();
            }
        }

        /// <summary>Checks the three samples match each other and saves them as a new finger.</summary>
        public async Task<ServiceResponse> CommitEnrollmentAsync(EnrollmentSession session, string label)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            if (session.Count != TemplateStore.SamplesPerFinger)
            {
                var notReady = ServiceResponse.Of(Results.BadRequest, "Capture three samples first.");
                notReady.Samples = session.Count;
                return notReady;
            }

            if (!_deviceGate.Wait(0))
            {
                return ServiceResponse.Of(Results.Busy, "The scanner is in use.");
            }

            try
            {
                PairwiseEvaluation check;
                using (IFingerprintDevice device = _devices.Open())
                {
                    if (!device.IsConnected)
                    {
                        return ServiceResponse.Of(Results.NoDevice, "Scanner not connected.");
                    }

                    // MatchISO runs in the SDK; run it off the pipe thread like a capture.
                    check = await Task.Run(() => new Matcher(device.MatchIso).CheckPairwise(session.Samples, _options.MatchThreshold)).ConfigureAwait(false);
                }

                if (!check.AllMatched)
                {
                    session.Clear();
                    Log.Info("Service: enrollment samples did not match each other.");
                    return ServiceResponse.Of(Results.Mismatch, "The samples did not match. Start again with one finger.");
                }

                lock (_storeSync)
                {
                    EnrollmentStore store = LoadTemplates();
                    if (store.Fingers.Count >= TemplateStore.MaxFingers)
                    {
                        return ServiceResponse.Of(Results.Full, "Up to " + TemplateStore.MaxFingers + " fingers can be enrolled.");
                    }

                    var finger = new StoredFinger
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Label = CleanLabel(label, store.Fingers.Count + 1),
                        CreatedUtc = DateTime.UtcNow,
                        Templates = new List<byte[]>(session.Samples)
                    };
                    store.Fingers.Add(finger);
                    _templates.Save(store);
                    session.Samples.Clear(); // The store now owns the arrays.
                    Log.Info("Service: finger enrolled for logon (" + store.Fingers.Count.ToString(CultureInfo.InvariantCulture) + " total).");
                    var response = ServiceResponse.Of(Results.Ok);
                    response.Id = finger.Id;
                    return response;
                }
            }
            catch (FingerprintException ex)
            {
                Log.Warn("Service: enrollment check scanner error " + ex.ErrorCode.ToString(CultureInfo.InvariantCulture) + ".");
                return ServiceResponse.Of(Results.NoDevice, "Scanner error.");
            }
            catch (Exception ex)
            {
                Log.Error("Service: enrollment commit failed.", ex);
                return ServiceResponse.Of(Results.Error, "Enrollment failed.");
            }
            finally
            {
                _deviceGate.Release();
            }
        }

        public ServiceResponse ListFingers()
        {
            EnrollmentStore store = LoadTemplates();
            var response = ServiceResponse.Of(Results.Ok);
            response.Fingers = new List<FingerInfo>();
            foreach (StoredFinger finger in store.Fingers)
            {
                response.Fingers.Add(new FingerInfo
                {
                    Id = finger.Id,
                    Label = finger.Label,
                    CreatedUtc = finger.CreatedUtc.ToString("o", CultureInfo.InvariantCulture)
                });
            }

            return response;
        }

        public ServiceResponse DeleteFinger(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return ServiceResponse.Of(Results.BadRequest, "id is required.");
            }

            lock (_storeSync)
            {
                EnrollmentStore store = LoadTemplates();
                int removed = store.Fingers.RemoveAll(f => f != null && string.Equals(f.Id, id, StringComparison.Ordinal));
                if (removed == 0)
                {
                    return ServiceResponse.Of(Results.NotFound);
                }

                _templates.Save(store);
                Log.Info("Service: enrolled finger deleted.");
                return ServiceResponse.Of(Results.Ok);
            }
        }

        public ServiceResponse SetCredential(ServiceRequest request)
        {
            if (!_options.ReleaseCredential)
            {
                return ServiceResponse.Of(Results.NotAllowed, "The console host does not store credentials.");
            }

            if (request == null || string.IsNullOrEmpty(request.UserSid) || string.IsNullOrEmpty(request.UserName) || string.IsNullOrEmpty(request.Password))
            {
                return ServiceResponse.Of(Results.BadRequest, "user, userName and password are required.");
            }

            try
            {
                new SecurityIdentifier(request.UserSid);
            }
            catch (ArgumentException)
            {
                return ServiceResponse.Of(Results.BadRequest, "user must be a SID.");
            }

            lock (_storeSync)
            {
                _credentials.Save(new StoredCredential
                {
                    UserSid = request.UserSid,
                    Domain = request.Domain ?? string.Empty,
                    UserName = request.UserName,
                    Password = request.Password,
                    Stale = false
                });
            }

            Log.Info("Service: credential stored.");
            return ServiceResponse.Of(Results.Ok);
        }

        public ServiceResponse ClearCredential()
        {
            lock (_storeSync)
            {
                _credentials.Delete();
            }

            Log.Info("Service: credential removed.");
            return ServiceResponse.Of(Results.Ok);
        }

        public void Dispose()
        {
            Cancel();
        }

        internal static int ClampTimeout(int timeoutMs)
        {
            if (timeoutMs <= 0)
            {
                return EngineOptions.DefaultTimeoutMs;
            }

            return Math.Max(EngineOptions.MinTimeoutMs, Math.Min(EngineOptions.MaxTimeoutMs, timeoutMs));
        }

        /// <summary>
        /// Captures until a sample meets <see cref="EngineOptions.MinQuality"/> or the time runs out.
        /// Returns the good sample, or the response to send instead.
        /// For enrollment a low-quality sample is reported back so the user can place the finger again.
        /// </summary>
        private async Task<CaptureAttempt> CaptureGoodSampleAsync(IFingerprintDevice device, int timeoutMs, bool reportLowQuality, CancellationToken ct)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                int remainingMs = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                if (remainingMs <= 0)
                {
                    return CaptureAttempt.Fail(ServiceResponse.Of(Results.Timeout));
                }

                CaptureResult result = await device.CaptureAsync(remainingMs, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested || result.Outcome == CaptureOutcome.Canceled)
                {
                    Clear(result);
                    return CaptureAttempt.Fail(ServiceResponse.Of(Results.Canceled));
                }

                switch (result.Outcome)
                {
                    case CaptureOutcome.Success:
                        if (result.Quality >= _options.MinQuality)
                        {
                            return new CaptureAttempt { Sample = result };
                        }

                        Clear(result);
                        if (reportLowQuality)
                        {
                            var low = ServiceResponse.Of(Results.LowQuality, "Place the finger flat and press a little harder.");
                            low.Quality = result.Quality;
                            return CaptureAttempt.Fail(low);
                        }

                        continue;
                    case CaptureOutcome.LowQuality:
                    case CaptureOutcome.NoFinger:
                        if (reportLowQuality && result.Outcome == CaptureOutcome.LowQuality)
                        {
                            return CaptureAttempt.Fail(ServiceResponse.Of(Results.LowQuality, "Place the finger flat and press a little harder."));
                        }

                        continue;
                    case CaptureOutcome.Timeout:
                        return CaptureAttempt.Fail(ServiceResponse.Of(Results.Timeout));
                    case CaptureOutcome.Disconnected:
                        return CaptureAttempt.Fail(ServiceResponse.Of(Results.NoDevice, "Scanner not connected."));
                    default:
                        Log.Warn("Service: capture error " + result.ErrorCode.ToString(CultureInfo.InvariantCulture) + ".");
                        return CaptureAttempt.Fail(ServiceResponse.Of(Results.Error, "Capture failed."));
                }
            }
        }

        private sealed class CaptureAttempt
        {
            public CaptureResult Sample { get; set; }

            public ServiceResponse Failure { get; set; }

            public static CaptureAttempt Fail(ServiceResponse failure)
            {
                return new CaptureAttempt { Failure = failure };
            }
        }

        private static void Clear(CaptureResult result)
        {
            if (result != null && result.IsoTemplate != null)
            {
                Array.Clear(result.IsoTemplate, 0, result.IsoTemplate.Length);
            }
        }

        private EnrollmentStore LoadTemplates()
        {
            lock (_storeSync)
            {
                return _templates.Load() ?? new EnrollmentStore();
            }
        }

        private CancellationTokenSource BeginOperation(CancellationToken ct)
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            lock (_cancelSync)
            {
                _currentOperation = cts;
            }

            return cts;
        }

        private void EndOperation(CancellationTokenSource cts)
        {
            lock (_cancelSync)
            {
                if (ReferenceEquals(_currentOperation, cts))
                {
                    _currentOperation = null;
                }
            }

            cts.Dispose();
        }

        private static ServiceResponse LockedOut(TimeSpan remaining)
        {
            var response = ServiceResponse.Of(Results.LockedOut, "Too many attempts. Use your password or wait.");
            response.RetryAfterSeconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
            return response;
        }

        private static string CleanLabel(string label, int number)
        {
            string text = (label ?? string.Empty).Trim();
            var clean = new System.Text.StringBuilder();
            foreach (char c in text)
            {
                if (!char.IsControl(c))
                {
                    clean.Append(c);
                }

                if (clean.Length >= MaxLabelLength)
                {
                    break;
                }
            }

            return clean.Length == 0 ? "Finger " + number.ToString(CultureInfo.InvariantCulture) : clean.ToString();
        }
    }
}
