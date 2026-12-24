using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using RidgeKey.Core;
using RidgeKey.Service.Pipes;
using RidgeKey.Service.Protocol;
using RidgeKey.Setup;
using Xunit;

namespace RidgeKey.Service.Tests
{
    /// <summary>The setup tool's steps against the real engine and real pipes, with a fake scanner.</summary>
    public class SetupClientTests
    {
        private static readonly SessionUser Local = new SessionUser { Sid = EngineFixture.Sid, Domain = "LAPTOP", Name = "owner" };

        private sealed class FakeChecker : IPasswordChecker
        {
            public PasswordCheck Result { get; set; } = new PasswordCheck { Domain = "LAPTOP", UserName = "owner" };

            public PasswordCheck Check(SessionUser user, string password)
            {
                return Result;
            }
        }

        private sealed class CountingHandler : IRequestHandler
        {
            private readonly IRequestHandler _inner;

            public CountingHandler(IRequestHandler inner)
            {
                _inner = inner;
            }

            public int Calls { get; private set; }

            public Task<ServiceResponse> HandleAsync(ServiceRequest request, ConnectionContext connection, CancellationToken ct)
            {
                Calls++;
                return _inner.HandleAsync(request, connection, ct);
            }
        }

        private static PipeServer Serve(IRequestHandler handler, out SetupClient client, bool trusted = true)
        {
            string name = "RidgeKey.Test." + Guid.NewGuid().ToString("N");
            var server = new PipeServer(new PipeServerOptions
            {
                PipeName = name,
                Security = PipeAcl.CurrentUser,
                ClientValidator = new AnyClientValidator(),
                Handler = handler
            });
            server.Start();
            int me = Process.GetCurrentProcess().Id;
            client = new SetupClient(name, pid => trusted && pid == me) { LiftDelayMs = 1, RetryDelayMs = 1 };
            return server;
        }

        [Fact]
        public async Task Enroll_reports_progress_and_saves_one_finger()
        {
            var f = new EngineFixture();
            f.Device.Finger(4).Finger(4, 20).Outcome(CaptureOutcome.Disconnected).Finger(4).Finger(4);
            var seen = new List<ScanProgress>();
            SetupClient client;
            using (Serve(new SetupRequestHandler(f.Engine), out client))
            {
                await client.EnrollAsync(seen.Add, CancellationToken.None);
                Assert.Equal(1, await client.FingerCountAsync());
            }

            Assert.Contains(seen, p => p.Hint == ScanHint.LowQuality && p.Samples == 1);
            Assert.Contains(seen, p => p.Hint == ScanHint.NoScanner && p.Samples == 1);
            Assert.Equal(ScanHint.Checking, seen.Last().Hint);
            Assert.Equal(3, seen.Last().Samples);
        }

        [Fact]
        public async Task Enroll_rejects_different_fingers()
        {
            var f = new EngineFixture();
            f.Device.Finger(4).Finger(5).Finger(4);
            SetupClient client;
            using (Serve(new SetupRequestHandler(f.Engine), out client))
            {
                var ex = await Assert.ThrowsAsync<SetupException>(() => client.EnrollAsync(p => { }, CancellationToken.None));
                Assert.Contains("did not match", ex.Message);
            }

            Assert.Empty(f.Templates.Store.Fingers);
        }

        [Fact]
        public async Task Cancel_stops_the_scan_in_the_service()
        {
            var f = new EngineFixture();
            var started = new ManualResetEventSlim();
            f.Device.Blocking(started).Finger(4);
            SetupClient client;
            using (Serve(new SetupRequestHandler(f.Engine), out client))
            using (var cts = new CancellationTokenSource())
            {
                Task enroll = client.EnrollAsync(p => { }, cts.Token);
                Assert.True(started.Wait(3000));
                cts.Cancel();
                Assert.Same(enroll, await Task.WhenAny(enroll, Task.Delay(3000)));
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => enroll);

                // The scanner is free again.
                Assert.Equal("connected", (await client.StatusAsync()).Device);
            }
        }

        [Fact]
        public async Task Password_is_stored_only_after_windows_accepts_it()
        {
            var f = new EngineFixture();
            var checker = new FakeChecker { Result = new PasswordCheck { Problem = "no", WrongPassword = true } };
            SetupClient client;
            using (Serve(new SetupRequestHandler(f.Engine), out client))
            {
                Assert.False((await client.SavePasswordAsync(checker, Local, "pw-test-only")).Ok);
                Assert.Null(f.Credentials.Credential);

                checker.Result = new PasswordCheck { Domain = "MicrosoftAccount", UserName = "owner@example.com" };
                Assert.True((await client.SavePasswordAsync(checker, Local, "pw-test-only\"\\\u00e9\ud83d\ude00")).Ok);
                Assert.True((await client.StatusAsync()).CredentialReady);
            }

            Assert.Equal(EngineFixture.Sid, f.Credentials.Credential.UserSid);
            Assert.Equal("MicrosoftAccount", f.Credentials.Credential.Domain);
            Assert.Equal("owner@example.com", f.Credentials.Credential.UserName);
            Assert.Equal("pw-test-only\"\\\u00e9\ud83d\ude00", f.Credentials.Credential.Password);
        }

        [Fact]
        public async Task Service_refusal_to_store_is_an_error()
        {
            var f = new EngineFixture(releaseCredential: false);
            SetupClient client;
            using (Serve(new SetupRequestHandler(f.Engine), out client))
            {
                await Assert.ThrowsAsync<SetupException>(() => client.SavePasswordAsync(new FakeChecker(), Local, "pw-test-only"));
            }
        }

        [Fact]
        public async Task Untrusted_server_never_receives_a_request()
        {
            var f = new EngineFixture();
            var handler = new CountingHandler(new SetupRequestHandler(f.Engine));
            SetupClient client;
            using (Serve(handler, out client, trusted: false))
            {
                await Assert.ThrowsAsync<SetupException>(() => client.SavePasswordAsync(new FakeChecker(), Local, "pw-test-only"));
            }

            Assert.Equal(0, handler.Calls);
            Assert.False(ServiceProcess.IsRidgeKeyService(Process.GetCurrentProcess().Id));
        }

        [Fact]
        public async Task Test_scan_never_returns_the_password()
        {
            EngineFixture f = new EngineFixture().Enrolled(7).WithCredential();
            f.Device.Finger(7).Finger(9);
            SetupClient client;
            using (Serve(new SetupRequestHandler(f.Engine), out client))
            {
                ServiceResponse match = await client.TestAsync(CancellationToken.None);
                Assert.Equal(Results.Match, match.Result);
                Assert.Null(match.Password);
                Assert.Equal(Results.NoMatch, (await client.TestAsync(CancellationToken.None)).Result);
            }
        }

        [Fact]
        public async Task Remove_all_clears_password_and_fingers()
        {
            EngineFixture f = new EngineFixture().Enrolled(7).WithCredential();
            SetupClient client;
            using (Serve(new SetupRequestHandler(f.Engine), out client))
            {
                await client.RemoveAllAsync();
            }

            Assert.Null(f.Credentials.Credential);
            Assert.Empty(f.Templates.Store.Fingers);
        }

        [Fact]
        public async Task Missing_service_gives_a_clear_message()
        {
            var client = new SetupClient("RidgeKey.Test.Missing", pid => true);
            var ex = await Assert.ThrowsAsync<SetupException>(() => client.StatusAsync());
            Assert.Contains("not running", ex.Message);
        }

        [Fact]
        public void Microsoft_account_name_is_tried_first()
        {
            Assert.Equal(new[] { "LAPTOP\\owner" }, LogonUserChecker.NamesToTry(Local).Select(n => n.Key + "\\" + n.Value));
            var ms = new SessionUser { Domain = "LAPTOP", Name = "owner", MicrosoftAccount = "owner@example.com" };
            Assert.Equal(
                new[] { "MicrosoftAccount\\owner@example.com", "LAPTOP\\owner" },
                LogonUserChecker.NamesToTry(ms).Select(n => n.Key + "\\" + n.Value));
        }

        /// <summary>Real LogonUser call with an account that does not exist, so nothing can be locked out.</summary>
        [Fact]
        public void Windows_rejects_an_unknown_account()
        {
            var nobody = new SessionUser { Sid = EngineFixture.Sid, Domain = ".", Name = "ridgekey-no-such-user" };
            PasswordCheck check = new LogonUserChecker().Check(nobody, "pw-test-only");
            Assert.True(check.WrongPassword);
            Assert.Null(check.UserName);
        }

        [Fact]
        public void Session_user_is_the_signed_in_user()
        {
            using (WindowsIdentity me = WindowsIdentity.GetCurrent())
            {
                Assert.Equal(me.User.Value, SessionUser.Current().Sid);
            }
        }
    }
}
