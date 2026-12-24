using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RidgeKey.App;
using RidgeKey.Core;
using RidgeKey.Service.Protocol;

namespace RidgeKey.Setup
{
    internal enum ScanMode
    {
        Enroll,
        Test
    }

    /// <summary>Adds a sign-in fingerprint, or tests one, through the service.</summary>
    internal sealed class ScanForm : MacWindow
    {
        private readonly SetupClient _client;
        private readonly bool _enroll;
        private readonly SensorRing _ring;
        private readonly SampleDots _dots;
        private readonly StatusChip _status;
        private readonly SignButton _retryButton;
        private readonly SignButton _closeButton;
        private CancellationTokenSource _cts;
        private bool _closeWhenStopped;
        private bool _succeeded;

        public ScanForm(SetupClient client, ScanMode mode)
        {
            _client = client;
            _enroll = mode == ScanMode.Enroll;

            Text = _enroll ? "Add Fingerprint" : "Test Fingerprint";
            StartPosition = FormStartPosition.CenterParent;
            SetContentSize(420, 392);

            _ring = new SensorRing { Bounds = UiTheme.Box(124, 22, 172, 132), AccessibleName = "Fingerprint scanner status" };
            Content.Controls.Add(_ring);
            Content.Controls.Add(UiTheme.MakeLabel(
                _enroll ? "Scan the same finger three times,\r\nlifting it between scans." : "Scan a finger you added.\r\nThis does not sign you in.",
                UiTheme.Text(13f),
                UiTheme.TextMuted,
                24,
                168,
                372,
                40,
                ContentAlignment.TopCenter));
            _dots = new SampleDots { Bounds = UiTheme.Box(110, 216, 200, 16), Visible = _enroll };
            Content.Controls.Add(_dots);
            _status = new StatusChip { ForeColor = UiTheme.TextPrimary, Bounds = UiTheme.Box(24, 242, 372, 72) };
            Content.Controls.Add(_status);

            Content.Controls.Add(UiTheme.Rule(0, 330, 420));
            _retryButton = new SignButton { Text = "Try Again", Kind = SignButtonKind.Primary, Bounds = UiTheme.Box(289, 343, 110, 36), Visible = false };
            _retryButton.Click += async delegate { await RunAsync(); };
            Content.Controls.Add(_retryButton);
            _closeButton = new SignButton { Text = "Cancel", Kind = SignButtonKind.Secondary, Bounds = UiTheme.Box(289, 343, 110, 36) };
            _closeButton.Click += delegate { Close(); };
            Content.Controls.Add(_closeButton);
            CancelButton = _closeButton;

            Shown += async delegate { await RunAsync(); };
        }

        private async Task RunAsync()
        {
            if (_cts != null)
            {
                return;
            }

            _retryButton.Visible = false;
            _closeButton.Left = UiTheme.Px(289);
            _dots.Failed = false;
            _dots.Completed = 0;
            _dots.Invalidate();
            _ring.Progress = 0f;
            Show("Place your finger on the scanner", null, UiTheme.TextPrimary, UiTheme.Accent);

            string failure = null;
            using (_cts = new CancellationTokenSource())
            {
                try
                {
                    if (_enroll)
                    {
                        var ui = SynchronizationContext.Current;
                        await _client.EnrollAsync(p => ui.Post(delegate { OnProgress(p); }, null), _cts.Token);
                    }
                    else
                    {
                        failure = DescribeTest(await _client.TestAsync(_cts.Token));
                    }

                    _succeeded = failure == null;
                }
                catch (OperationCanceledException)
                {
                    _closeWhenStopped = true;
                }
                catch (SetupException ex)
                {
                    failure = ex.Message;
                }
                catch (Exception ex)
                {
                    Log.Error("Setup: scan failed", ex);
                    failure = "The scan failed. Try again.";
                }
            }

            _cts = null;
            if (_closeWhenStopped)
            {
                Close();
                return;
            }

            if (_succeeded)
            {
                _dots.Completed = TemplateStore.SamplesPerFinger;
                _ring.Progress = 1f;
                Show(_enroll ? "Fingerprint added" : "Fingerprint recognized", null, UiTheme.Success, UiTheme.Success);
                _closeButton.Text = "Done";
                _closeButton.Kind = SignButtonKind.Primary;
                AcceptButton = _closeButton;
                return;
            }

            _dots.Failed = true;
            _dots.Invalidate();
            Show(failure, null, UiTheme.Danger, UiTheme.Danger);
            _closeButton.Left = UiTheme.Px(173);
            _retryButton.Visible = true;
            _retryButton.Focus();
        }

        private static string DescribeTest(ServiceResponse r)
        {
            switch (r.Result)
            {
                case Results.Match:
                    return null;
                case Results.NoMatch:
                    return "Fingerprint not recognized";
                case Results.Timeout:
                    return "No finger was detected";
                case Results.NoDevice:
                    return "Scanner not found. Plug it in and try again.";
                case Results.Busy:
                    return "The scanner is in use. Try again.";
                case Results.LockedOut:
                    return "Too many wrong scans. Try again in " + (((r.RetryAfterSeconds ?? 0) + 59) / 60) + " min.";
                default:
                    return "The test failed. Try again.";
            }
        }

        private void OnProgress(ScanProgress p)
        {
            if (IsDisposed || _cts == null || _cts.IsCancellationRequested)
            {
                return;
            }

            _dots.Completed = p.Samples;
            _dots.Invalidate();
            _ring.Progress = p.Samples / (float)TemplateStore.SamplesPerFinger;
            switch (p.Hint)
            {
                case ScanHint.PlaceFinger:
                    Show("Scan " + (p.Samples + 1) + " of 3", "Place your finger on the scanner.", UiTheme.TextPrimary, UiTheme.Accent);
                    break;
                case ScanHint.LiftFinger:
                    Show("Scan " + p.Samples + " of 3 done", "Lift your finger.", UiTheme.Success, UiTheme.Success);
                    break;
                case ScanHint.LowQuality:
                    Show("That scan was not clear", "Lay your finger flat and press a little harder.", UiTheme.Warning, UiTheme.Warning);
                    break;
                case ScanHint.NoScanner:
                    Show("Scanner not found", "Plug it in, or exit RidgeKey in the tray.", UiTheme.Warning, UiTheme.Warning);
                    break;
                case ScanHint.Busy:
                    Show("The scanner is in use", "Waiting for it to be free.", UiTheme.Warning, UiTheme.Warning);
                    break;
                default:
                    Show("Checking the three scans\u2026", null, UiTheme.TextPrimary, UiTheme.Accent);
                    break;
            }
        }

        private void Show(string title, string detail, Color color, Color tone)
        {
            _status.ForeColor = color;
            _status.Text = detail == null ? title : title + "\r\n" + detail;
            _ring.Tone = tone;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_cts != null)
            {
                // Close once the service has stopped the scanner.
                e.Cancel = true;
                _closeWhenStopped = true;
                _closeButton.Enabled = false;
                Show("Cancelling\u2026", null, UiTheme.TextMuted, UiTheme.Accent);
                _cts.Cancel();
            }
            else
            {
                DialogResult = _succeeded ? DialogResult.OK : DialogResult.Cancel;
            }

            base.OnFormClosing(e);
        }
    }
}
