using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>
    /// Three-sample enrollment wizard. All three samples must pass pairwise MatchISO at the
    /// configured threshold before the DPAPI-encrypted template file is written.
    /// </summary>
    internal sealed class EnrollmentForm : MacWindow
    {
        private const string Instructions = "Place the same finger on the scanner three times,\r\nlifting it between reads.";

        private readonly IFingerprintDevice _device;
        private readonly AppSettings _settings;
        private readonly EnrollmentStore _store;
        private readonly Matcher _matcher;
        private readonly SynchronizationContext _uiContext;

        private readonly SensorRing _panel;
        private readonly Label _titleLabel;
        private readonly Label _promptLabel;
        private readonly SampleDots _dots;
        private readonly StatusChip _statusLabel;
        private readonly Label _noteLabel;
        private readonly SignButton _actionButton;
        private readonly SignButton _dismissButton;

        private readonly List<byte[]> _samples = new List<byte[]>();
        private CancellationTokenSource _cts;
        private Task _task;
        private bool _running;
        private bool _finished;
        private bool _saved;
        private bool _closeRequested;
        private bool _allowClose;

        public EnrollmentForm(IFingerprintDevice device, AppSettings settings, EnrollmentStore store)
        {
            _device = device;
            _settings = settings;
            _store = store;
            _matcher = new Matcher((probe, gallery) => _device.MatchIso(probe, gallery));
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            Text = "Enroll Fingerprint";
            TopMost = true;
            SetContentSize(460, 466);

            _panel = new SensorRing
            {
                Bounds = UiTheme.Box(144, 22, 172, 132),
                AccessibleName = "Fingerprint scanner status"
            };
            Content.Controls.Add(_panel);

            _titleLabel = UiTheme.MakeLabel("Enroll Fingerprint", UiTheme.Heading(20f), UiTheme.TextPrimary, 24, 168, 412, 30, ContentAlignment.MiddleCenter);
            Content.Controls.Add(_titleLabel);

            _promptLabel = UiTheme.MakeLabel(
                Instructions,
                UiTheme.Text(13f),
                UiTheme.TextMuted,
                24,
                200,
                412,
                40,
                ContentAlignment.TopCenter);
            Content.Controls.Add(_promptLabel);

            _dots = new SampleDots
            {
                Bounds = UiTheme.Box(130, 248, 200, 16)
            };
            Content.Controls.Add(_dots);

            _statusLabel = new StatusChip
            {
                Text = "Starting…",
                ForeColor = UiTheme.TextPrimary,
                Bounds = UiTheme.Box(24, 272, 412, 72)
            };
            Content.Controls.Add(_statusLabel);

            _noteLabel = UiTheme.MakeLabel(
                "Samples are checked against each other before the encrypted template is saved.",
                UiTheme.Text(11.5f),
                UiTheme.TextMuted,
                60,
                354,
                340,
                34,
                ContentAlignment.TopCenter);
            Content.Controls.Add(_noteLabel);

            Content.Controls.Add(UiTheme.Rule(0, 404, 460));

            _actionButton = new SignButton
            {
                Text = "Cancel",
                Kind = SignButtonKind.Secondary,
                Bounds = UiTheme.Box(329, 417, 110, 36)
            };
            _actionButton.Click += OnActionClicked;
            Content.Controls.Add(_actionButton);

            _dismissButton = new SignButton
            {
                Text = "Cancel",
                Kind = SignButtonKind.Secondary,
                Bounds = UiTheme.Box(213, 417, 110, 36),
                Visible = false
            };
            _dismissButton.Click += delegate { CloseNow(); };
            Content.Controls.Add(_dismissButton);

            Shown += delegate { StartEnrollment(); };
            FormClosing += OnFormClosing;
            FormClosed += OnFormClosed;
        }

        private void StartEnrollment()
        {
            if (_running)
            {
                return;
            }

            _samples.Clear();
            _running = true;
            _finished = false;
            _saved = false;
            _closeRequested = false;
            _actionButton.Enabled = true;
            _actionButton.Text = "Cancel";
            _actionButton.Kind = SignButtonKind.Secondary;
            _dismissButton.Visible = false;
            _titleLabel.Text = "Enroll Fingerprint";
            _promptLabel.Text = Instructions;
            _noteLabel.Visible = true;
            _panel.Tone = UiTheme.Accent;
            _dots.Completed = 0;
            _dots.Failed = false;
            _panel.Progress = 0f;
            _dots.Invalidate();
            SetStatus("Sample 1 of 3 — place your finger on the scanner", UiTheme.TextPrimary, UiTheme.Accent);

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            _task = Task.Run(() => RunEnrollmentAsync(token));
        }

        private async Task RunEnrollmentAsync(CancellationToken ct)
        {
            int minQuality = Math.Max(0, _settings.MinQuality);
            int timeoutMs = Math.Max(2000, _settings.CaptureTimeoutSeconds * 1000);

            try
            {
                for (int sampleIndex = 0; sampleIndex < TemplateStore.SamplesPerFinger; sampleIndex++)
                {
                    int sampleNumber = sampleIndex + 1;
                    bool gotSample = false;
                    int capturedQuality = 0;

                    // A "low quality" hint stays up until the next read instead of flashing past.
                    bool keepMessage = false;

                    while (!gotSample)
                    {
                        ct.ThrowIfCancellationRequested();

                        if (!_device.IsConnected)
                        {
                            SetStatus(
                                "Sample " + sampleNumber + " of 3 — scanner not connected\r\nPlug in the MFS100 scanner to continue.",
                                UiTheme.Warning,
                                UiTheme.Warning);
                            await Task.Delay(600, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (!keepMessage)
                        {
                            SetStatus(
                                "Sample " + sampleNumber + " of 3 — place your finger on the scanner",
                                UiTheme.TextPrimary,
                                UiTheme.Accent);
                        }

                        keepMessage = false;

                        CaptureResult result = await _device.CaptureAsync(timeoutMs, ct).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();

                        if (!result.Success)
                        {
                            if (result.Outcome == CaptureOutcome.Timeout || result.Outcome == CaptureOutcome.NoFinger)
                            {
                                await Task.Delay(120, ct).ConfigureAwait(false);
                                continue;
                            }

                            if (result.Outcome == CaptureOutcome.LowQuality)
                            {
                                SetStatus(
                                    "Sample " + sampleNumber + " of 3 — low-quality read\r\nPlace your finger flat and cover the scanner.",
                                    UiTheme.Warning,
                                    UiTheme.Warning);
                                keepMessage = true;
                                await Task.Delay(220, ct).ConfigureAwait(false);
                                continue;
                            }

                            SetStatus(
                                result.Outcome == CaptureOutcome.Disconnected
                                    ? "Sample " + sampleNumber + " of 3 — scanner disconnected\r\nReconnect the MFS100 scanner to continue."
                                    : "Sample " + sampleNumber + " of 3 — scanner error\r\nReconnect the MFS100 scanner to continue.",
                                UiTheme.Warning,
                                UiTheme.Warning);
                            await Task.Delay(500, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (result.Quality < minQuality)
                        {
                            SetStatus(
                                "Sample " + sampleNumber + " of 3 — quality " + result.Quality + " is below " + minQuality +
                                "\r\nPress firmly and cover the scanner glass, then try again.",
                                UiTheme.Warning,
                                UiTheme.Warning);
                            keepMessage = true;
                            await Task.Delay(220, ct).ConfigureAwait(false);
                            continue;
                        }

                        _samples.Add(result.IsoTemplate);
                        capturedQuality = result.Quality;
                        gotSample = true;
                    }

                    int completed = sampleIndex + 1;
                    PostToUi(delegate
                    {
                        _dots.Completed = completed;
                        _dots.Invalidate();
                        _panel.Progress = completed / (float)TemplateStore.SamplesPerFinger;
                    });

                    if (sampleIndex < TemplateStore.SamplesPerFinger - 1)
                    {
                        SetStatus(
                            "Sample " + completed + " captured (quality " + capturedQuality + ")\r\nLift your finger, then place the same finger again.",
                            UiTheme.Success,
                            UiTheme.Success);
                        await Task.Delay(1200, ct).ConfigureAwait(false);
                    }
                }

                SetStatus("Checking that the three samples match…", UiTheme.TextPrimary, UiTheme.Accent);

                PairwiseEvaluation check = _matcher.CheckPairwise(_samples, _settings.MatchThreshold);
                if (!check.AllMatched)
                {
                    Log.Warn("Enrollment rejected: samples did not match consistently.");
                    PostToUi(delegate
                    {
                        ShowFailure("Samples did not match consistently\r\nClean the scanner, use the same finger, and try again.");
                    });
                    return;
                }

                var finger = new StoredFinger
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Label = NextLabel(_store),
                    CreatedUtc = DateTime.UtcNow,
                    Templates = new List<byte[]>(_samples)
                };

                _store.Fingers.Add(finger);
                try
                {
                    TemplateStore.Save(_store);
                }
                catch (Exception ex)
                {
                    _store.Fingers.Remove(finger);
                    Log.Error("Enrollment save failed", ex);
                    PostToUi(delegate
                    {
                        ShowFailure("Could not save the encrypted template\r\n" + ex.Message);
                    });
                    return;
                }

                Log.Info("Fingerprint enrolled (" + finger.Label + "); enrolled fingers=" + _store.Fingers.Count + ".");

                PostToUi(delegate
                {
                    _running = false;
                    _finished = true;
                    _saved = true;
                    _panel.Tone = UiTheme.Success;
                    _dots.Completed = TemplateStore.SamplesPerFinger;
                    _panel.Progress = 1f;
                    _dots.Failed = false;
                    _dots.Invalidate();
                    _statusLabel.ForeColor = UiTheme.Success;
                    _titleLabel.Text = "Fingerprint Enrolled";
                    _promptLabel.Text = "You can now unlock RidgeKey with this finger.";
                    _noteLabel.Visible = false;
                    _statusLabel.Text = "Ready to use\r\nChoose Lock Now from the tray menu or press your RidgeKey hotkey to use it.";
                    _actionButton.Text = "Done";
                    _actionButton.Kind = SignButtonKind.Primary;
                    _actionButton.Enabled = true;
                });
                return;
            }
            catch (OperationCanceledException)
            {
                // Fall through to the cancellation cleanup below.
            }
            catch (Exception ex)
            {
                Log.Error("Enrollment failed", ex);
                PostToUi(delegate
                {
                    ShowFailure("Enrollment failed\r\n" + ex.Message);
                });
                return;
            }

            PostToUi(delegate
            {
                _running = false;
                if (_closeRequested)
                {
                    CloseNow();
                }
                else if (!_finished)
                {
                    _actionButton.Enabled = true;
                    _actionButton.Text = "Close";
                }
            });
        }

        private string NextLabel(EnrollmentStore store)
        {
            for (int n = 1; n <= TemplateStore.MaxFingers; n++)
            {
                string candidate = "Fingerprint " + n;
                bool used = false;
                if (store.Fingers != null)
                {
                    foreach (StoredFinger existing in store.Fingers)
                    {
                        if (existing != null && string.Equals(existing.Label, candidate, StringComparison.OrdinalIgnoreCase))
                        {
                            used = true;
                            break;
                        }
                    }
                }

                if (!used)
                {
                    return candidate;
                }
            }

            return "Fingerprint " + (store.Fingers.Count + 1);
        }

        private void ShowFailure(string message)
        {
            _running = false;
            _finished = true;
            _saved = false;
            _panel.Tone = UiTheme.Danger;
            _dots.Failed = true;
            _dots.Invalidate();
            _statusLabel.ForeColor = UiTheme.Danger;
            _statusLabel.Text = message;
            _promptLabel.Text = "Nothing was saved. You can try again now.";
            _noteLabel.Visible = false;
            _dismissButton.Visible = true;
            _actionButton.Text = "Try Again";
            _actionButton.Kind = SignButtonKind.Primary;
            _actionButton.Enabled = true;
        }

        private void SetStatus(string text, Color textColor, Color tone)
        {
            PostToUi(delegate
            {
                if (IsDisposed)
                {
                    return;
                }

                _statusLabel.Text = text;
                _statusLabel.ForeColor = textColor;
                _panel.Tone = tone;
            });
        }

        private void PostToUi(Action action)
        {
            try
            {
                _uiContext.Post(delegate
                {
                    if (IsDisposed)
                    {
                        return;
                    }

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
            catch
            {
                // Form is closing.
            }
        }

        private void OnActionClicked(object sender, EventArgs e)
        {
            if (_running)
            {
                _closeRequested = true;
                _actionButton.Enabled = false;
                _actionButton.Text = "Cancelling…";
                _statusLabel.ForeColor = UiTheme.TextMuted;
                _statusLabel.Text = "Cancelling…";
                CancelWork();
                return;
            }

            if (_saved)
            {
                _allowClose = true;
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            if (_finished)
            {
                StartEnrollment();
                return;
            }

            _allowClose = true;
            Close();
        }

        private void CancelWork()
        {
            CancellationTokenSource cts = _cts;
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
        }

        private void CloseNow()
        {
            _allowClose = true;
            Close();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_allowClose)
            {
                return;
            }

            if (_running)
            {
                e.Cancel = true;
                _closeRequested = true;
                _actionButton.Enabled = false;
                _actionButton.Text = "Cancelling…";
                _statusLabel.ForeColor = UiTheme.TextMuted;
                _statusLabel.Text = "Cancelling…";
                CancelWork();
                return;
            }

            _allowClose = true;
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            CancelWork();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                if (_finished && !_saved)
                {
                    // After a failure Esc leaves; only the Try Again button starts over.
                    CloseNow();
                    return true;
                }

                OnActionClicked(this, EventArgs.Empty);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
