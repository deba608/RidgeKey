using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RidgeKey.Core;
using RidgeKey.Service;
using RidgeKey.Service.Storage;

namespace RidgeKey.Service.Tests
{
    /// <summary>
    /// Scripted scanner. Templates are 100 bytes filled with one "finger" byte; two templates score
    /// 5000 when their finger byte is equal and 100 otherwise.
    /// </summary>
    internal sealed class FakeDevice : IFingerprintDevice
    {
        private readonly Queue<Func<CancellationToken, Task<CaptureResult>>> _captures = new Queue<Func<CancellationToken, Task<CaptureResult>>>();

        public bool Connected { get; set; } = true;

        public int CaptureCalls { get; private set; }

        public int OpenCount { get; set; }

        public bool IsConnected
        {
            get { return Connected; }
        }

        public ScannerInfo Info
        {
            get { return new ScannerInfo { Make = "Fake", Model = "Scanner" }; }
        }

        public event EventHandler Attached
        {
            add { }
            remove { }
        }

        public event EventHandler Detached
        {
            add { }
            remove { }
        }

        public static byte[] Template(byte finger)
        {
            var bytes = new byte[100];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = finger;
            }

            return bytes;
        }

        public FakeDevice Finger(byte finger, int quality = 90)
        {
            _captures.Enqueue(ct => Task.FromResult(CaptureResult.Ok(Template(finger), quality, 1)));
            return this;
        }

        public FakeDevice Outcome(CaptureOutcome outcome)
        {
            _captures.Enqueue(ct => Task.FromResult(CaptureResult.Fail(outcome)));
            return this;
        }

        /// <summary>A capture that waits until it is canceled; <paramref name="started"/> is set when it begins.</summary>
        public FakeDevice Blocking(ManualResetEventSlim started)
        {
            _captures.Enqueue(async ct =>
            {
                started.Set();
                try
                {
                    await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }

                return CaptureResult.Canceled();
            });
            return this;
        }

        public Task<CaptureResult> CaptureAsync(int timeoutMs, CancellationToken ct)
        {
            CaptureCalls++;
            if (_captures.Count == 0)
            {
                return Task.FromResult(CaptureResult.Fail(CaptureOutcome.Timeout));
            }

            return _captures.Dequeue()(ct);
        }

        public int MatchIso(byte[] probeIso, byte[] galleryIso)
        {
            return probeIso[0] == galleryIso[0] ? 5000 : 100;
        }

        public void Dispose()
        {
            // The provider hands out the same fake each time.
        }
    }

    internal sealed class FakeDeviceProvider : IDeviceProvider
    {
        public FakeDeviceProvider(FakeDevice device)
        {
            Device = device;
        }

        public FakeDevice Device { get; private set; }

        public IFingerprintDevice Open()
        {
            Device.OpenCount++;
            return Device;
        }
    }

    internal sealed class MemoryTemplateStore : ILogonTemplateStore
    {
        public EnrollmentStore Store { get; set; } = new EnrollmentStore();

        public int Saves { get; private set; }

        public EnrollmentStore Load()
        {
            // Copy the list like a reload from disk would.
            var copy = new EnrollmentStore();
            copy.Fingers.AddRange(Store.Fingers);
            return copy;
        }

        public void Save(EnrollmentStore store)
        {
            Saves++;
            Store = store;
        }

        public MemoryTemplateStore WithFinger(byte finger)
        {
            Store.Fingers.Add(new StoredFinger
            {
                Id = Guid.NewGuid().ToString("N"),
                Label = "Finger " + finger,
                CreatedUtc = DateTime.UtcNow,
                Templates = new List<byte[]> { FakeDevice.Template(finger), FakeDevice.Template(finger), FakeDevice.Template(finger) }
            });
            return this;
        }
    }

    internal sealed class MemoryCredentialStore : ICredentialStore
    {
        public StoredCredential Credential { get; set; }

        public StoredCredential Load()
        {
            if (Credential == null)
            {
                return null;
            }

            return new StoredCredential
            {
                UserSid = Credential.UserSid,
                Domain = Credential.Domain,
                UserName = Credential.UserName,
                Password = Credential.Password,
                Stale = Credential.Stale
            };
        }

        public void Save(StoredCredential credential)
        {
            Credential = credential;
        }

        public void Delete()
        {
            Credential = null;
        }
    }

    internal sealed class TestClock
    {
        public DateTime Now { get; set; } = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);

        public DateTime Get()
        {
            return Now;
        }
    }

    internal sealed class EngineFixture
    {
        public const string Sid = "S-1-5-21-1000-2000-3000-1001";

        public EngineFixture(bool releaseCredential = true)
        {
            Device = new FakeDevice();
            Templates = new MemoryTemplateStore();
            Credentials = new MemoryCredentialStore();
            Clock = new TestClock();
            Limiter = new AttemptLimiter(Clock.Get);
            Engine = new BiometricEngine(
                new FakeDeviceProvider(Device),
                Templates,
                Credentials,
                Limiter,
                new EngineOptions { MatchThreshold = 1400, MinQuality = 60, ReleaseCredential = releaseCredential });
        }

        public FakeDevice Device { get; private set; }

        public MemoryTemplateStore Templates { get; private set; }

        public MemoryCredentialStore Credentials { get; private set; }

        public TestClock Clock { get; private set; }

        public AttemptLimiter Limiter { get; private set; }

        public BiometricEngine Engine { get; private set; }

        public EngineFixture Enrolled(byte finger = 7)
        {
            Templates.WithFinger(finger);
            return this;
        }

        public EngineFixture WithCredential(bool stale = false)
        {
            Credentials.Credential = new StoredCredential
            {
                UserSid = Sid,
                Domain = "LAPTOP",
                UserName = "owner",
                Password = "pw-test-only",
                Stale = stale
            };
            return this;
        }
    }
}
