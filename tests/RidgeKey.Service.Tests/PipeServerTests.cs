using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Threading;
using RidgeKey.Service.Pipes;
using RidgeKey.Service.Protocol;
using Xunit;

namespace RidgeKey.Service.Tests
{
    /// <summary>Real named pipes in-process, with a current-user ACL and a fake scanner.</summary>
    public class PipeServerTests
    {
        private static PipeServer StartServer(IRequestHandler handler, IClientValidator validator, out string name, TimeSpan? idle = null)
        {
            name = "RidgeKey.Test." + Guid.NewGuid().ToString("N");
            var options = new PipeServerOptions
            {
                PipeName = name,
                Security = PipeAcl.CurrentUser,
                ClientValidator = validator,
                Handler = handler,
                MaxInstances = 2
            };
            if (idle.HasValue)
            {
                options.IdleTimeout = idle.Value;
            }

            var server = new PipeServer(options);
            server.Start();
            return server;
        }

        private static ServiceResponse Send(PipeClient client, ServiceRequest request)
        {
            return client.SendAsync(request).GetAwaiter().GetResult();
        }

        [Fact]
        public void Setup_pipe_runs_status_and_a_full_enrollment_on_one_connection()
        {
            var f = new EngineFixture();
            f.Device.Finger(4).Finger(4).Finger(4);
            string name;
            using (StartServer(new SetupRequestHandler(f.Engine), null, out name))
            using (PipeClient client = PipeClient.Connect(name, 3000))
            {
                ServiceResponse status = Send(client, new ServiceRequest { Op = Ops.Status });
                Assert.Equal(Results.Ok, status.Result);
                Assert.Equal("connected", status.Device);
                Assert.False(status.Enrolled);

                for (int i = 1; i <= 3; i++)
                {
                    ServiceResponse sample = Send(client, new ServiceRequest { Op = Ops.EnrollSample, TimeoutMs = 2000 });
                    Assert.Equal(Results.Ok, sample.Result);
                    Assert.Equal(i, sample.Samples);
                }

                Assert.Equal(Results.Ok, Send(client, new ServiceRequest { Op = Ops.EnrollCommit, Label = "Thumb" }).Result);
                Assert.True(Send(client, new ServiceRequest { Op = Ops.Status }).Enrolled);
            }

            Assert.Single(f.Templates.Store.Fingers);
        }

        [Fact]
        public void Enrollment_samples_belong_to_the_connection()
        {
            var f = new EngineFixture();
            f.Device.Finger(4).Finger(4);
            string name;
            using (StartServer(new SetupRequestHandler(f.Engine), null, out name))
            {
                using (PipeClient first = PipeClient.Connect(name, 3000))
                {
                    Send(first, new ServiceRequest { Op = Ops.EnrollSample });
                    Send(first, new ServiceRequest { Op = Ops.EnrollSample });
                }

                using (PipeClient second = PipeClient.Connect(name, 3000))
                {
                    ServiceResponse commit = Send(second, new ServiceRequest { Op = Ops.EnrollCommit });
                    Assert.Equal(Results.BadRequest, commit.Result);
                    Assert.Equal(0, commit.Samples);
                }
            }
        }

        [Fact]
        public void Verify_pipe_match_carries_credential_and_rejects_setup_ops()
        {
            var f = new EngineFixture().Enrolled(9).WithCredential();
            f.Device.Finger(9);
            string name;
            using (StartServer(new VerifyRequestHandler(f.Engine), null, out name))
            using (PipeClient client = PipeClient.Connect(name, 3000))
            {
                ServiceResponse match = Send(client, new ServiceRequest { Op = Ops.Verify, UserSid = EngineFixture.Sid, TimeoutMs = 2000 });
                Assert.Equal(Results.Match, match.Result);
                Assert.Equal("owner", match.UserName);
                Assert.Equal("pw-test-only", match.Password);

                Assert.Equal(Results.BadRequest, Send(client, new ServiceRequest { Op = Ops.SetCredential, UserSid = EngineFixture.Sid, UserName = "x", Password = "y" }).Result);
                Assert.Equal(Results.BadRequest, Send(client, new ServiceRequest { Op = Ops.EnrollSample }).Result);
                Assert.Equal(Results.BadRequest, Send(client, new ServiceRequest { Op = Ops.ListFingers }).Result);
                Assert.Equal(Results.BadRequest, Send(client, new ServiceRequest { Op = "nonsense" }).Result);
            }

            Assert.Equal("owner", f.Credentials.Credential.UserName);
        }

        [Fact]
        public void Setup_pipe_test_verify_never_returns_password()
        {
            var f = new EngineFixture().Enrolled(9).WithCredential();
            f.Device.Finger(9);
            string name;
            using (StartServer(new SetupRequestHandler(f.Engine), null, out name))
            using (PipeClient client = PipeClient.Connect(name, 3000))
            {
                Assert.Equal(Results.BadRequest, Send(client, new ServiceRequest { Op = Ops.Verify, UserSid = EngineFixture.Sid }).Result);
                ServiceResponse test = Send(client, new ServiceRequest { Op = Ops.TestVerify, TimeoutMs = 2000 });
                Assert.Equal(Results.Match, test.Result);
                Assert.Null(test.Password);
            }
        }

        [Fact]
        public void Cancel_on_a_second_connection_stops_a_running_verify()
        {
            var f = new EngineFixture().Enrolled(9).WithCredential();
            using (var started = new ManualResetEventSlim(false))
            {
                f.Device.Blocking(started);
                string name;
                using (StartServer(new VerifyRequestHandler(f.Engine), null, out name))
                using (PipeClient verifier = PipeClient.Connect(name, 3000))
                using (PipeClient canceler = PipeClient.Connect(name, 3000))
                {
                    var pending = verifier.SendAsync(new ServiceRequest { Op = Ops.Verify, UserSid = EngineFixture.Sid, TimeoutMs = 20000 });
                    Assert.True(started.Wait(5000));

                    Assert.Equal(Results.Ok, Send(canceler, new ServiceRequest { Op = Ops.Cancel }).Result);
                    Assert.True(pending.Wait(5000));
                    Assert.Equal(Results.Canceled, pending.Result.Result);
                }
            }
        }

        [Fact]
        public void Rejected_client_is_disconnected_without_a_response()
        {
            var f = new EngineFixture().Enrolled(9).WithCredential();
            var validator = new ImagePathClientValidator(@"C:\Windows\System32\LogonUI.exe", pid => @"C:\Tools\not-logonui.exe");
            string name;
            using (StartServer(new VerifyRequestHandler(f.Engine), validator, out name))
            using (PipeClient client = PipeClient.Connect(name, 3000))
            {
                Assert.ThrowsAny<IOException>(() => Send(client, new ServiceRequest { Op = Ops.Status }));
            }

            Assert.Equal(0, f.Device.OpenCount);
        }

        [Fact]
        public void Malformed_frame_gets_bad_request_and_the_pipe_closes()
        {
            var f = new EngineFixture();
            string name;
            using (StartServer(new SetupRequestHandler(f.Engine), null, out name))
            using (var raw = new NamedPipeClientStream(".", name, PipeDirection.InOut))
            {
                raw.Connect(3000);
                byte[] junk = System.Text.Encoding.UTF8.GetBytes("not json");
                raw.Write(BitConverter.GetBytes(junk.Length), 0, 4);
                raw.Write(junk, 0, junk.Length);
                raw.Flush();

                ServiceResponse response = MessageFraming.ReadAsync<ServiceResponse>(raw, CancellationToken.None).GetAwaiter().GetResult();
                Assert.Equal(Results.BadRequest, response.Result);
                Assert.Null(MessageFraming.ReadAsync<ServiceResponse>(raw, CancellationToken.None).GetAwaiter().GetResult());
            }
        }

        [Fact]
        public void Idle_client_is_dropped_and_the_slot_is_reused()
        {
            var f = new EngineFixture();
            string name;
            using (StartServer(new SetupRequestHandler(f.Engine), null, out name, TimeSpan.FromMilliseconds(300)))
            {
                using (PipeClient idle1 = PipeClient.Connect(name, 3000))
                using (PipeClient idle2 = PipeClient.Connect(name, 3000))
                {
                    Thread.Sleep(1000);
                    Assert.ThrowsAny<IOException>(() => Send(idle1, new ServiceRequest { Op = Ops.Status }));
                }

                using (PipeClient fresh = PipeClient.Connect(name, 3000))
                {
                    Assert.Equal(Results.Ok, Send(fresh, new ServiceRequest { Op = Ops.Status }).Result);
                }
            }
        }

        [Fact]
        public void Production_acls_allow_only_the_designed_principals_and_deny_network()
        {
            string verify = PipeAcl.SystemOnly().GetSecurityDescriptorSddlForm(AccessControlSections.Access);
            Assert.StartsWith("D:P", verify);
            Assert.Contains(";;;SY)", verify);
            Assert.Contains("(D;", verify);
            Assert.Contains(";;;NU)", verify);
            Assert.DoesNotContain(";;;BA)", verify);
            Assert.Equal(2, Count(verify, "("));

            string setup = PipeAcl.SystemAndAdministrators().GetSecurityDescriptorSddlForm(AccessControlSections.Access);
            Assert.Contains(";;;SY)", setup);
            Assert.Contains(";;;BA)", setup);
            Assert.Contains(";;;NU)", setup);
            Assert.Equal(3, Count(setup, "("));
        }

        [Fact]
        public void Image_validator_accepts_only_the_expected_path()
        {
            var validator = new ImagePathClientValidator(@"C:\Windows\System32\LogonUI.exe", pid =>
            {
                if (pid == 1) return @"c:\windows\system32\logonui.exe";
                if (pid == 2) return @"C:\Windows\SysWOW64\LogonUI.exe";
                throw new UnauthorizedAccessException();
            });

            string reason;
            Assert.True(validator.IsAllowed(1, out reason));
            Assert.False(validator.IsAllowed(2, out reason));
            Assert.False(validator.IsAllowed(3, out reason));
        }

        private static int Count(string text, string token)
        {
            int count = 0;
            for (int i = text.IndexOf(token, StringComparison.Ordinal); i >= 0; i = text.IndexOf(token, i + 1, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
        }
    }
}
