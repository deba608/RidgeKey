using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using RidgeKey.Core;
using RidgeKey.Service;
using RidgeKey.Service.Pipes;
using RidgeKey.Service.Protocol;

namespace RidgeKey.Setup
{
    /// <summary>A problem with a message that can be shown to the user as it is.</summary>
    internal sealed class SetupException : Exception
    {
        public SetupException(string message)
            : base(message)
        {
        }
    }

    internal enum ScanHint
    {
        PlaceFinger,
        LiftFinger,
        LowQuality,
        NoScanner,
        Busy,
        Checking
    }

    internal struct ScanProgress
    {
        public int Samples;
        public ScanHint Hint;
    }

    /// <summary>
    /// Setup steps on top of the service's setup pipe (ADR-008). Every connection first checks that
    /// the pipe belongs to the service, because the password goes through it.
    /// </summary>
    internal sealed class SetupClient
    {
        private const int CallDeadlineMs = 10000;
        private const int ScanTimeoutMs = 10000;

        private readonly string _pipeName;
        private readonly Func<int, bool> _isService;

        public SetupClient()
            : this(PipeNames.Setup, ServiceProcess.IsRidgeKeyService)
        {
        }

        internal SetupClient(string pipeName, Func<int, bool> isService)
        {
            _pipeName = pipeName;
            _isService = isService;
        }

        /// <summary>Pause after a captured sample, so the user can lift the finger.</summary>
        internal int LiftDelayMs { get; set; } = 1200;

        /// <summary>Pause before retrying when the scanner is missing or busy.</summary>
        internal int RetryDelayMs { get; set; } = 1000;

        public Task<ServiceResponse> StatusAsync()
        {
            return CallAsync(new ServiceRequest { Op = Ops.Status });
        }

        /// <summary>Captures three samples of one finger and saves it. Throws when canceled.</summary>
        public async Task EnrollAsync(Action<ScanProgress> progress, CancellationToken ct)
        {
            using (PipeClient pipe = await OpenAsync().ConfigureAwait(false))
            {
                int samples = 0;
                progress(new ScanProgress { Hint = ScanHint.PlaceFinger });
                while (samples < TemplateStore.SamplesPerFinger)
                {
                    ct.ThrowIfCancellationRequested();
                    ServiceResponse r = await ScanAsync(pipe, Ops.EnrollSample, ct).ConfigureAwait(false);
                    switch (r.Result)
                    {
                        case Results.Ok:
                            samples = r.Samples ?? samples + 1;
                            if (samples < TemplateStore.SamplesPerFinger)
                            {
                                progress(new ScanProgress { Samples = samples, Hint = ScanHint.LiftFinger });
                                await Task.Delay(LiftDelayMs, ct).ConfigureAwait(false);
                                progress(new ScanProgress { Samples = samples, Hint = ScanHint.PlaceFinger });
                            }

                            break;
                        case Results.LowQuality:
                            progress(new ScanProgress { Samples = samples, Hint = ScanHint.LowQuality });
                            break;
                        case Results.Timeout:
                            progress(new ScanProgress { Samples = samples, Hint = ScanHint.PlaceFinger });
                            break;
                        case Results.NoDevice:
                        case Results.Busy:
                            progress(new ScanProgress { Samples = samples, Hint = r.Result == Results.Busy ? ScanHint.Busy : ScanHint.NoScanner });
                            await Task.Delay(RetryDelayMs, ct).ConfigureAwait(false);
                            break;
                        default:
                            ct.ThrowIfCancellationRequested();
                            throw new SetupException("The scan failed. Try again.");
                    }
                }

                ct.ThrowIfCancellationRequested();
                progress(new ScanProgress { Samples = samples, Hint = ScanHint.Checking });
                ServiceResponse commit = await SendAsync(pipe, new ServiceRequest { Op = Ops.EnrollCommit }, CallDeadlineMs).ConfigureAwait(false);
                switch (commit.Result)
                {
                    case Results.Ok:
                        return;
                    case Results.Mismatch:
                        throw new SetupException("The three scans did not match. Use the same finger each time.");
                    case Results.Full:
                        throw new SetupException("All " + TemplateStore.MaxFingers + " fingerprints are already in use.");
                    default:
                        throw new SetupException("The fingerprint could not be saved. Try again.");
                }
            }
        }

        /// <summary>Scans one finger against the saved ones. Never returns the password.</summary>
        public async Task<ServiceResponse> TestAsync(CancellationToken ct)
        {
            using (PipeClient pipe = await OpenAsync().ConfigureAwait(false))
            {
                ServiceResponse r = await ScanAsync(pipe, Ops.TestVerify, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                return r;
            }
        }

        /// <summary>Checks the password with Windows, then stores it. Returns the failed check, if any.</summary>
        public async Task<PasswordCheck> SavePasswordAsync(IPasswordChecker checker, SessionUser user, string password)
        {
            PasswordCheck check = await Task.Run(() => checker.Check(user, password)).ConfigureAwait(false);
            if (!check.Ok)
            {
                return check;
            }

            ServiceResponse r = await CallAsync(new ServiceRequest
            {
                Op = Ops.SetCredential,
                UserSid = user.Sid,
                Domain = check.Domain,
                UserName = check.UserName,
                Password = password
            }).ConfigureAwait(false);
            Require(r, "The password could not be saved.");
            return check;
        }

        /// <summary>Deletes the stored password first, then every fingerprint.</summary>
        public async Task RemoveAllAsync()
        {
            Require(await CallAsync(new ServiceRequest { Op = Ops.ClearCredential }).ConfigureAwait(false), "The stored password could not be removed.");
            ServiceResponse list = await CallAsync(new ServiceRequest { Op = Ops.ListFingers }).ConfigureAwait(false);
            Require(list, "The fingerprints could not be read.");
            foreach (FingerInfo finger in list.Fingers ?? new List<FingerInfo>())
            {
                Require(await CallAsync(new ServiceRequest { Op = Ops.DeleteFinger, Id = finger.Id }).ConfigureAwait(false), "A fingerprint could not be removed.");
            }
        }

        public async Task<int> FingerCountAsync()
        {
            ServiceResponse list = await CallAsync(new ServiceRequest { Op = Ops.ListFingers }).ConfigureAwait(false);
            Require(list, "The fingerprints could not be read.");
            return list.Fingers == null ? 0 : list.Fingers.Count;
        }

        private static void Require(ServiceResponse response, string problem)
        {
            if (response.Result != Results.Ok)
            {
                throw new SetupException(problem);
            }
        }

        private async Task<ServiceResponse> CallAsync(ServiceRequest request)
        {
            using (PipeClient pipe = await OpenAsync().ConfigureAwait(false))
            {
                return await SendAsync(pipe, request, CallDeadlineMs).ConfigureAwait(false);
            }
        }

        private Task<PipeClient> OpenAsync()
        {
            return Task.Run(delegate
            {
                PipeClient pipe;
                try
                {
                    pipe = PipeClient.Connect(_pipeName, 3000);
                }
                catch (UnauthorizedAccessException)
                {
                    throw new SetupException("Run RidgeKey Setup as an administrator.");
                }
                catch (Exception ex) when (ex is TimeoutException || ex is IOException)
                {
                    throw new SetupException("The RidgeKey service is not running.");
                }

                bool trusted = false;
                try
                {
                    trusted = _isService(pipe.ServerProcessId);
                }
                catch (Exception ex)
                {
                    Log.Warn("Setup: could not check the pipe server (" + ex.GetType().Name + ").");
                }

                if (!trusted)
                {
                    pipe.Dispose();
                    Log.Warn("Setup: the setup pipe is not served by RidgeKeyService; refused.");
                    throw new SetupException("Another program is posing as the RidgeKey service.");
                }

                return pipe;
            });
        }

        /// <summary>
        /// A scan that stops when <paramref name="ct"/> is canceled. Closing the pipe does not stop a
        /// capture in the service, so <c>cancel</c> goes over a second connection. It is repeated in
        /// case the first one arrives before the capture has started.
        /// </summary>
        private async Task<ServiceResponse> ScanAsync(PipeClient pipe, string op, CancellationToken ct)
        {
            Task<ServiceResponse> scan = SendAsync(pipe, new ServiceRequest { Op = op, TimeoutMs = ScanTimeoutMs }, ScanTimeoutMs + 5000);
            while (await Task.WhenAny(scan, Task.Delay(100)).ConfigureAwait(false) != scan)
            {
                if (ct.IsCancellationRequested)
                {
                    try
                    {
                        await CallAsync(new ServiceRequest { Op = Ops.Cancel }).ConfigureAwait(false);
                    }
                    catch (SetupException)
                    {
                        // The scan ends by itself at its deadline.
                    }
                }
            }

            return await scan.ConfigureAwait(false);
        }

        private static async Task<ServiceResponse> SendAsync(PipeClient pipe, ServiceRequest request, int deadlineMs)
        {
            Task<ServiceResponse> call = pipe.SendAsync(request);
            using (var stopTimer = new CancellationTokenSource())
            {
                if (await Task.WhenAny(call, Task.Delay(deadlineMs, stopTimer.Token)).ConfigureAwait(false) != call)
                {
                    // Pipe reads ignore cancellation in .NET Framework; closing the pipe ends them.
                    pipe.Dispose();
                    Ignore(call);
                    throw new SetupException("The RidgeKey service did not answer.");
                }

                stopTimer.Cancel();
            }

            try
            {
                return await call.ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException)
            {
                throw new SetupException("The connection to the RidgeKey service was lost.");
            }
        }

        private static void Ignore(Task task)
        {
            task.ContinueWith(t => { AggregateException seen = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        }
    }

    internal static class ServiceProcess
    {
        /// <summary>True when the process is the running RidgeKeyService, according to Windows.</summary>
        public static bool IsRidgeKeyService(int processId)
        {
            if (processId == 0)
            {
                return false;
            }

            IntPtr manager = OpenSCManager(null, null, ScManagerConnect);
            if (manager == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                IntPtr service = OpenService(manager, RidgeKeyWindowsService.Name, ServiceQueryStatus);
                if (service == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    ServiceStatusProcess status;
                    int needed;
                    return QueryServiceStatusEx(service, 0, out status, Marshal.SizeOf(typeof(ServiceStatusProcess)), out needed) &&
                        status.CurrentState == ServiceRunning &&
                        status.ProcessId == processId;
                }
                finally
                {
                    CloseServiceHandle(service);
                }
            }
            finally
            {
                CloseServiceHandle(manager);
            }
        }

        private const int ScManagerConnect = 0x0001;
        private const int ServiceQueryStatus = 0x0004;
        private const int ServiceRunning = 4;

        [StructLayout(LayoutKind.Sequential)]
        private struct ServiceStatusProcess
        {
            public int ServiceType;
            public int CurrentState;
            public int ControlsAccepted;
            public int Win32ExitCode;
            public int ServiceSpecificExitCode;
            public int CheckPoint;
            public int WaitHint;
            public int ProcessId;
            public int ServiceFlags;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "OpenSCManagerW")]
        private static extern IntPtr OpenSCManager(string machine, string database, int access);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "OpenServiceW")]
        private static extern IntPtr OpenService(IntPtr manager, string name, int access);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool QueryServiceStatusEx(IntPtr service, int infoLevel, out ServiceStatusProcess status, int size, out int needed);

        [DllImport("advapi32.dll")]
        private static extern bool CloseServiceHandle(IntPtr handle);
    }
}
