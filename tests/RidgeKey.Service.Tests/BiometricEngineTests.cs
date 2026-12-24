using System.Threading;
using System.Threading.Tasks;
using RidgeKey.Core;
using RidgeKey.Service.Protocol;
using Xunit;

namespace RidgeKey.Service.Tests
{
    public class BiometricEngineTests
    {
        private static ServiceResponse Verify(EngineFixture f, string sid = EngineFixture.Sid, bool release = true)
        {
            return f.Engine.VerifyAsync(sid, 5000, release, CancellationToken.None).GetAwaiter().GetResult();
        }

        [Fact]
        public void Verify_without_templates_needs_setup_and_does_not_open_scanner()
        {
            var f = new EngineFixture().WithCredential();
            f.Device.Finger(7);

            ServiceResponse r = Verify(f);

            Assert.Equal(Results.NeedsSetup, r.Result);
            Assert.Equal(0, f.Device.CaptureCalls);
        }

        [Fact]
        public void Verify_without_credential_needs_setup()
        {
            var f = new EngineFixture().Enrolled();
            Assert.Equal(Results.NeedsSetup, Verify(f).Result);
        }

        [Fact]
        public void Verify_with_stale_credential_needs_setup()
        {
            var f = new EngineFixture().Enrolled().WithCredential(stale: true);
            Assert.Equal(Results.NeedsSetup, Verify(f).Result);
        }

        [Fact]
        public void Verify_for_another_sid_needs_setup()
        {
            var f = new EngineFixture().Enrolled().WithCredential();
            f.Device.Finger(7);
            Assert.Equal(Results.NeedsSetup, Verify(f, "S-1-5-21-1-2-3-500").Result);
            Assert.Equal(0, f.Device.CaptureCalls);
        }

        [Fact]
        public void Verify_match_releases_stored_credential()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            f.Device.Finger(7);

            ServiceResponse r = Verify(f);

            Assert.Equal(Results.Match, r.Result);
            Assert.Equal("LAPTOP", r.Domain);
            Assert.Equal("owner", r.UserName);
            Assert.Equal("pw-test-only", r.Password);
        }

        [Fact]
        public void Verify_no_match_returns_no_credential()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            f.Device.Finger(3);

            ServiceResponse r = Verify(f);

            Assert.Equal(Results.NoMatch, r.Result);
            Assert.Null(r.Password);
            Assert.Null(r.UserName);
        }

        [Fact]
        public void Five_non_matches_lock_out_without_using_the_scanner()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            for (int i = 0; i < 5; i++)
            {
                f.Device.Finger(3);
            }

            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(Results.NoMatch, Verify(f).Result);
            }

            ServiceResponse fifth = Verify(f);
            Assert.Equal(Results.LockedOut, fifth.Result);
            Assert.Equal(15 * 60, fifth.RetryAfterSeconds);

            int calls = f.Device.CaptureCalls;
            f.Device.Finger(7);
            Assert.Equal(Results.LockedOut, Verify(f).Result);
            Assert.Equal(calls, f.Device.CaptureCalls);

            f.Clock.Now = f.Clock.Now.AddMinutes(15).AddSeconds(1);
            f.Device.Finger(7);
            Assert.Equal(Results.Match, Verify(f).Result);
        }

        [Fact]
        public void Test_verify_counts_toward_lockout()
        {
            var f = new EngineFixture().Enrolled(7);
            for (int i = 0; i < 5; i++)
            {
                f.Device.Finger(3);
                f.Engine.VerifyAsync(null, 5000, false, CancellationToken.None).GetAwaiter().GetResult();
            }

            f.Device.Finger(7);
            Assert.Equal(Results.LockedOut, f.Engine.VerifyAsync(null, 5000, false, CancellationToken.None).GetAwaiter().GetResult().Result);
        }

        [Fact]
        public void Timeouts_do_not_count_as_failures()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            for (int i = 0; i < 6; i++)
            {
                f.Device.Outcome(CaptureOutcome.Timeout);
                Assert.Equal(Results.Timeout, Verify(f).Result);
            }

            f.Device.Finger(7);
            Assert.Equal(Results.Match, Verify(f).Result);
        }

        [Fact]
        public void Disconnected_scanner_reports_nodevice()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            f.Device.Connected = false;
            Assert.Equal(Results.NoDevice, Verify(f).Result);
        }

        [Fact]
        public void Low_quality_and_no_finger_are_retried_until_a_good_sample()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            f.Device.Finger(7, quality: 20).Outcome(CaptureOutcome.NoFinger).Outcome(CaptureOutcome.LowQuality).Finger(7, quality: 80);

            Assert.Equal(Results.Match, Verify(f).Result);
            Assert.Equal(4, f.Device.CaptureCalls);
        }

        [Fact]
        public void Test_verify_never_releases_the_credential()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            f.Device.Finger(7);

            ServiceResponse r = Verify(f, null, release: false);

            Assert.Equal(Results.Match, r.Result);
            Assert.Null(r.Password);
        }

        [Fact]
        public void Console_mode_verifies_without_credential_and_refuses_to_store_one()
        {
            var f = new EngineFixture(releaseCredential: false).Enrolled(7);
            f.Device.Finger(7);

            ServiceResponse r = Verify(f);
            Assert.Equal(Results.Match, r.Result);
            Assert.Null(r.Password);

            ServiceResponse set = f.Engine.SetCredential(new ServiceRequest { Op = Ops.SetCredential, UserSid = EngineFixture.Sid, UserName = "owner", Password = "x" });
            Assert.Equal(Results.NotAllowed, set.Result);
            Assert.Null(f.Credentials.Credential);
        }

        [Fact]
        public void Second_operation_while_scanning_is_busy_and_cancel_stops_the_first()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            using (var started = new ManualResetEventSlim(false))
            {
                f.Device.Blocking(started);
                Task<ServiceResponse> first = f.Engine.VerifyAsync(EngineFixture.Sid, 20000, true, CancellationToken.None);
                Assert.True(started.Wait(5000));

                Assert.Equal(Results.Busy, Verify(f).Result);
                Assert.Equal("busy", f.Engine.Status().Device);

                f.Engine.Cancel();
                Assert.True(first.Wait(5000));
                Assert.Equal(Results.Canceled, first.Result.Result);
            }

            f.Device.Finger(7);
            Assert.Equal(Results.Match, Verify(f).Result);
        }

        [Fact]
        public void Status_reports_device_enrollment_and_credential()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            ServiceResponse r = f.Engine.Status();
            Assert.Equal("connected", r.Device);
            Assert.True(r.Enrolled);
            Assert.True(r.CredentialReady);

            f.Device.Connected = false;
            f.Credentials.Credential = null;
            r = f.Engine.Status();
            Assert.Equal("disconnected", r.Device);
            Assert.False(r.CredentialReady);
        }

        [Fact]
        public void Invalidate_marks_credential_stale()
        {
            var f = new EngineFixture().Enrolled(7).WithCredential();
            Assert.Equal(Results.Ok, f.Engine.Invalidate().Result);
            Assert.True(f.Credentials.Credential.Stale);

            f.Device.Finger(7);
            Assert.Equal(Results.NeedsSetup, Verify(f).Result);
        }

        [Fact]
        public void Set_credential_validates_sid_and_stores_fresh_credential()
        {
            var f = new EngineFixture().WithCredential(stale: true);

            Assert.Equal(Results.BadRequest, f.Engine.SetCredential(new ServiceRequest { UserSid = "not-a-sid", UserName = "u", Password = "p" }).Result);
            Assert.Equal(Results.BadRequest, f.Engine.SetCredential(new ServiceRequest { UserSid = EngineFixture.Sid, UserName = "u" }).Result);

            ServiceResponse ok = f.Engine.SetCredential(new ServiceRequest { UserSid = EngineFixture.Sid, Domain = "D", UserName = "u", Password = "p" });
            Assert.Equal(Results.Ok, ok.Result);
            Assert.False(f.Credentials.Credential.Stale);
            Assert.Equal("u", f.Credentials.Credential.UserName);

            Assert.Equal(Results.Ok, f.Engine.ClearCredential().Result);
            Assert.Null(f.Credentials.Credential);
        }

        [Fact]
        public void Enrollment_of_three_matching_samples_saves_a_finger()
        {
            var f = new EngineFixture();
            f.Device.Finger(5).Finger(5, quality: 30).Finger(5).Finger(5);
            using (var session = new EnrollmentSession())
            {
                Assert.Equal(Results.Ok, Sample(f, session).Result);
                ServiceResponse low = Sample(f, session);
                Assert.Equal(Results.LowQuality, low.Result);
                Assert.Equal(30, low.Quality);
                Assert.Equal(1, low.Samples);
                Assert.Equal(Results.Ok, Sample(f, session).Result);
                ServiceResponse third = Sample(f, session);
                Assert.Equal(Results.Ok, third.Result);
                Assert.Equal(3, third.Samples);
                Assert.Equal(Results.Full, Sample(f, session).Result);

                ServiceResponse commit = f.Engine.CommitEnrollmentAsync(session, "Right index").GetAwaiter().GetResult();
                Assert.Equal(Results.Ok, commit.Result);
                Assert.Equal(0, session.Count);

                StoredFinger saved = Assert.Single(f.Templates.Store.Fingers);
                Assert.Equal(commit.Id, saved.Id);
                Assert.Equal("Right index", saved.Label);
                Assert.Equal(3, saved.Templates.Count);
            }

            ServiceResponse list = f.Engine.ListFingers();
            FingerInfo info = Assert.Single(list.Fingers);
            Assert.Equal("Right index", info.Label);

            Assert.Equal(Results.NotFound, f.Engine.DeleteFinger("nope").Result);
            Assert.Equal(Results.Ok, f.Engine.DeleteFinger(info.Id).Result);
            Assert.Empty(f.Templates.Store.Fingers);
        }

        [Fact]
        public void Enrollment_with_different_fingers_is_rejected_and_reset()
        {
            var f = new EngineFixture();
            f.Device.Finger(5).Finger(5).Finger(6);
            using (var session = new EnrollmentSession())
            {
                Sample(f, session);
                Sample(f, session);
                Sample(f, session);

                Assert.Equal(Results.Mismatch, f.Engine.CommitEnrollmentAsync(session, null).GetAwaiter().GetResult().Result);
                Assert.Equal(0, session.Count);
                Assert.Empty(f.Templates.Store.Fingers);
            }
        }

        [Fact]
        public void Commit_before_three_samples_is_a_bad_request()
        {
            var f = new EngineFixture();
            f.Device.Finger(5);
            using (var session = new EnrollmentSession())
            {
                Sample(f, session);
                Assert.Equal(Results.BadRequest, f.Engine.CommitEnrollmentAsync(session, null).GetAwaiter().GetResult().Result);
            }
        }

        [Fact]
        public void Enrollment_refuses_a_fourth_finger()
        {
            var f = new EngineFixture().Enrolled(1).Enrolled(2).Enrolled(3);
            f.Device.Finger(5).Finger(5).Finger(5);
            using (var session = new EnrollmentSession())
            {
                Sample(f, session);
                Sample(f, session);
                Sample(f, session);
                Assert.Equal(Results.Full, f.Engine.CommitEnrollmentAsync(session, null).GetAwaiter().GetResult().Result);
            }
        }

        [Fact]
        public void Default_label_and_control_characters_are_cleaned()
        {
            var f = new EngineFixture();
            f.Device.Finger(5).Finger(5).Finger(5);
            using (var session = new EnrollmentSession())
            {
                Sample(f, session);
                Sample(f, session);
                Sample(f, session);
                f.Engine.CommitEnrollmentAsync(session, " \r\n ").GetAwaiter().GetResult();
            }

            Assert.Equal("Finger 1", f.Templates.Store.Fingers[0].Label);
        }

        [Theory]
        [InlineData(0, EngineOptions.DefaultTimeoutMs)]
        [InlineData(-5, EngineOptions.DefaultTimeoutMs)]
        [InlineData(10, EngineOptions.MinTimeoutMs)]
        [InlineData(999999, EngineOptions.MaxTimeoutMs)]
        [InlineData(12000, 12000)]
        public void Timeouts_are_clamped(int requested, int expected)
        {
            Assert.Equal(expected, BiometricEngine.ClampTimeout(requested));
        }

        private static ServiceResponse Sample(EngineFixture f, EnrollmentSession session)
        {
            return f.Engine.CaptureEnrollSampleAsync(session, 5000, CancellationToken.None).GetAwaiter().GetResult();
        }
    }
}
