using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>
    /// Modal fingerprint check used before sensitive tray actions (Exit, Settings, Manage, Enroll)
    /// when at least one fingerprint is already enrolled.
    /// </summary>
    internal sealed class VerifyFingerprintForm : Form
    {
        private readonly IFingerprintDevice _device;
        private readonly AppSettings _settings;
        private readonly EnrollmentStore _store;
        private readonly Matcher _matcher;
        private readonly SynchronizationContext _uiContext;

        private readonly FingerprintPanel _panel;
        private readonly Label _titleLabel;
        private readonly Label _promptLabel;
        private readonly Label _statusLabel;
        private readonly PillButton _cancelButton;

        private CancellationTokenSource _cts;
        private Task _task;
        private bool _running;
        private bool _finished;
        private bool _closeRequested;
        private bool _allowClose;

        public VerifyFingerprintForm(IFingerprintDevice device, AppSettings settings, EnrollmentStore store, string title, string prompt)
        {
            _device = device;
            _settings = settings;
            _store = store;
            _matcher = new Matcher((probe, gallery) => _device.MatchIso(probe, gallery));
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            Text = title ?? "Verify fingerprint";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = UiTheme.BackgroundTop;
            ForeColor = UiTheme.TextPrimary;
            ClientSize = new Size(560, 500);
            KeyPreview = true;

            _panel = new FingerprintPanel
            {
                BackColor = UiTheme.BackgroundTop,
                Bounds = new Rectangle(190, 32, 180, 180)
            };
            Controls.Add(_panel);

            _titleLabel = new Label
            {
                Text = title ?? "Verify fingerprint",
                Font = UiTheme.Font(17f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(24, 226, 512, 36)
            };
            Controls.Add(_titleLabel);

            _promptLabel = new Label
            {
                Text = prompt ?? "Place an enrolled finger on the scanner to continue.",
                Font = UiTheme.Font(10.5f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(40, 264, 480, 44)
            };
            Controls.Add(_promptLabel);

            _statusLabel = new Label
            {
                Text = "Place your finger on the scanner",
                Font = UiTheme.Font(12f, FontStyle.Bold),
                ForeColor = UiTheme.Accent,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(24, 316, 512, 54)
            };
            Controls.Add(_statusLabel);

            _cancelButton = new PillButton
            {
                Text = "Cancel",
                Bounds = new Rectangle(205, 420, 150, 42),
                CanvasColor = UiTheme.BackgroundTop,
                FillColor = UiTheme.DeepNavy,
                HoverColor = Color.FromArgb(23, 42, 71),
                BorderColor = UiTheme.SurfaceBorder,
                TextColor = UiTheme.TextPrimary
            };
            _cancelButton.Click += OnCancelClicked;
            Controls.Add(_cancelButton);

            Shown += delegate { StartVerification(); };
            FormClosing += OnFormClosing;
            FormClosed += OnFormClosed;
        }

        private void StartVerification()
        {
            if (_running || _finished)
            {
                return;
            }

            _running = true;
            _cancelButton.Enabled = true;
            _cancelButton.Text = "Cancel";
            SetStatus("Place your finger on the scanner", UiTheme.Accent, UiTheme.Accent);
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            _task = Task.Run(() => RunVerifyLoopAsync(token));
        }

        private async Task RunVerifyLoopAsync(CancellationToken ct)
        {
            int failed = 0;
            int maxFailures = Math.Max(1, _settings.MaxFailedAttempts);
            int timeoutMs = Math.Max(2000, _settings.CaptureTimeoutSeconds * 1000);

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    if (!_device.IsConnected)
                    {
                        SetStatus("Scanner not connected — plug in the MFS100 scanner", UiTheme.Warning, UiTheme.Warning);
                        await Task.Delay(600, ct).ConfigureAwait(false);
                        continue;
                    }

                    SetStatus("Place your finger on the scanner", UiTheme.TextPrimary, UiTheme.Accent);

                    CaptureResult result = await _device.CaptureAsync(timeoutMs, ct).ConfigureAwait(false);
                    if (ct.IsCancellationRequested)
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
                            await Task.Delay(100, ct).ConfigureAwait(false);
                            continue;
                        }

                        if (result.Outcome == CaptureOutcome.LowQuality)
                        {
                            SetStatus("Low-quality read — place your finger flat and cover the scanner", UiTheme.Warning, UiTheme.Warning);
                            await Task.Delay(200, ct).ConfigureAwait(false);
                            continue;
                        }

                        SetStatus(
                            result.Outcome == CaptureOutcome.Disconnected
                                ? "Scanner disconnected — reconnect the MFS100"
                                : "Scanner error — reconnect the MFS100",
                            UiTheme.Warning,
                            UiTheme.Warning);
                        await Task.Delay(500, ct).ConfigureAwait(false);
                        continue;
                    }

                    if (result.Quality < _settings.MinQuality)
                    {
                        SetStatus("Low-quality read — press firmly and try again", UiTheme.Warning, UiTheme.Warning);
                        await Task.Delay(200, ct).ConfigureAwait(false);
                        continue;
                    }

                    bool matched;
                    try
                    {
                        matched = _matcher.Evaluate(result.IsoTemplate, _store, _settings.MatchThreshold).Matched;
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("Verification match error: " + ex.GetType().Name + ": " + ex.Message);
                        SetStatus("Scanner error — reconnect the MFS100", UiTheme.Warning, UiTheme.Warning);
                        await Task.Delay(400, ct).ConfigureAwait(false);
                        continue;
                    }

                    if (matched)
                    {
                        Log.Info("Fingerprint verification succeeded for: " + (Text ?? "action"));
                        PostToUi(delegate
                        {
                            _finished = true;
                            _running = false;
                            _panel.Tone = UiTheme.Success;
                            _statusLabel.ForeColor = UiTheme.Success;
                            _statusLabel.Text = "Fingerprint verified.";
                            _allowClose = true;
                            DialogResult = DialogResult.OK;
                            Close();
                        });
                        return;
                    }

                    failed++;
                    Log.Info("Fingerprint verification did not match (" + failed + "/" + maxFailures + ").");
                    if (failed >= maxFailures)
                    {
                        PostToUi(delegate
                        {
                            _finished = true;
                            _running = false;
                            _panel.Tone = UiTheme.Danger;
                            _statusLabel.ForeColor = UiTheme.Danger;
                            _statusLabel.Text = "Too many failed attempts. Close this dialog and try again.";
                            _cancelButton.Text = "Close";
                            _cancelButton.Enabled = true;
                        });
                        return;
                    }

                    SetStatus(
                        "Fingerprint not recognized — try again (" + failed + "/" + maxFailures + ")",
                        UiTheme.Danger,
                        UiTheme.Danger);
                    await Task.Delay(300, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Expected when the user cancels.
            }
            catch (Exception ex)
            {
                Log.Error("Verification loop failed", ex);
                PostToUi(delegate
                {
                    _finished = true;
                    _running = false;
                    _statusLabel.ForeColor = UiTheme.Danger;
                    _statusLabel.Text = "Verification failed — scanner error.";
                    _cancelButton.Text = "Close";
                    _cancelButton.Enabled = true;
                });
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
                    _cancelButton.Enabled = true;
                }
            });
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

        private void OnCancelClicked(object sender, EventArgs e)
        {
            if (!_running)
            {
                if (_finished)
                {
                    _allowClose = true;
                    Close();
                }

                return;
            }

            _closeRequested = true;
            _cancelButton.Enabled = false;
            _cancelButton.Text = "Cancelling…";
            _statusLabel.ForeColor = UiTheme.TextMuted;
            _statusLabel.Text = "Cancelling…";
            CancelWork();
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

            // User tried to close mid-verification: cancel and close once the capture call returns.
            e.Cancel = true;
            if (_running)
            {
                _closeRequested = true;
                _cancelButton.Enabled = false;
                _cancelButton.Text = "Cancelling…";
                _statusLabel.Text = "Cancelling…";
                CancelWork();
            }
            else
            {
                _allowClose = true;
                Close();
            }
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            CancelWork();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                OnCancelClicked(this, EventArgs.Empty);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
