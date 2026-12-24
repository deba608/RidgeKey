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
    internal sealed class EnrollmentForm : Form
    {
        private readonly IFingerprintDevice _device;
        private readonly AppSettings _settings;
        private readonly EnrollmentStore _store;
        private readonly Matcher _matcher;
        private readonly SynchronizationContext _uiContext;

        private readonly FingerprintPanel _panel;
        private readonly Label _titleLabel;
        private readonly Label _promptLabel;
        private readonly SampleDots _dots;
        private readonly StatusBand _statusLabel;
        private readonly Label _noteLabel;
        private readonly SignButton _actionButton;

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

            Text = "RidgeKey — Enroll Fingerprint";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            UiTheme.StyleDialog(this);
            ClientSize = new Size(580, 536);
            KeyPreview = true;

            _panel = new FingerprintPanel
            {
                Bounds = new Rectangle(220, 28, 140, 140)
            };
            Controls.Add(_panel);

            _titleLabel = new Label
            {
                Text = "Enroll Fingerprint",
                Font = UiTheme.Semibold(16f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(24, 184, 532, 34)
            };
            Controls.Add(_titleLabel);

            _promptLabel = new Label
            {
                Text = "Place the same finger on the scanner three times.\r\nEach read must meet the quality bar.",
                Font = UiTheme.Font(10f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(40, 220, 500, 44)
            };
            Controls.Add(_promptLabel);

            _dots = new SampleDots
            {
                Bounds = new Rectangle(170, 280, 240, 30)
            };
            Controls.Add(_dots);

            _statusLabel = new StatusBand
            {
                Text = "Starting…",
                ForeColor = UiTheme.TextPrimary,
                Bounds = new Rectangle(40, 328, 500, 76)
            };
            Controls.Add(_statusLabel);

            _noteLabel = new Label
            {
                Text = "Samples are checked against each other before the encrypted template is saved.",
                Font = UiTheme.Font(9f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(30, 414, 520, 26)
            };
            Controls.Add(_noteLabel);

            Controls.Add(UiTheme.Rule(0, 460, 580));

            _actionButton = new SignButton
            {
                Text = "Cancel",
                Kind = SignButtonKind.Secondary,
                Bounds = new Rectangle(200, 478, 180, 40)
            };
            _actionButton.Click += OnActionClicked;
            Controls.Add(_actionButton);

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
            _panel.Tone = UiTheme.Accent;
            _dots.Completed = 0;
            _dots.Failed = false;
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

                        SetStatus(
                            "Sample " + sampleNumber + " of 3 — place your finger on the scanner",
                            UiTheme.TextPrimary,
                            UiTheme.Accent);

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
                        ShowFailure("Samples did not match consistently.\r\nClean the scanner, use the same finger, and try again.");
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
                        ShowFailure("Could not save the encrypted template.\r\n" + ex.Message);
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
                    _dots.Failed = false;
                    _dots.Invalidate();
                    _statusLabel.ForeColor = UiTheme.Success;
                    _statusLabel.Text = "Fingerprint enrolled successfully.\r\nChoose Lock Now from the tray menu or press your RidgeKey hotkey to use it.";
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
                    ShowFailure("Enrollment failed: " + ex.Message);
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
                OnActionClicked(this, EventArgs.Empty);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    /// <summary>Three numbered sample cells; filled cyan when accepted, red when the set failed.</summary>
    internal sealed class SampleDots : Control
    {
        private int _completed;
        private bool _failed;

        public int Completed
        {
            get { return _completed; }
            set { _completed = Math.Max(0, Math.Min(3, value)); }
        }

        public bool Failed
        {
            get { return _failed; }
            set { _failed = value; }
        }

        public SampleDots()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = UiTheme.Ground;
            Font = UiTheme.Semibold(9.5f);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            const int cellW = 64;
            const int gap = 12;
            int cellH = Height - 2;
            int total = 3 * cellW + 2 * gap;
            int startX = (Width - total) / 2;

            for (int i = 0; i < 3; i++)
            {
                var rect = new RectangleF(startX + i * (cellW + gap) + 0.5f, 0.5f, cellW - 1f, cellH);
                bool done = i < _completed;
                bool current = !done && i == _completed && !_failed;

                // Current sample = the enamel plate (strongest); done = quiet plate with a clear-aspect tick;
                // failed set = stop-aspect outline with a cross; pending = hairline with a faint numeral.
                Color fill = current ? UiTheme.Enamel : (done ? UiTheme.Panel : UiTheme.Ground);
                Color border = current ? UiTheme.Enamel : (done ? (_failed ? UiTheme.Danger : UiTheme.HairlineStrong) : UiTheme.Hairline);
                using (GraphicsPath path = UiTheme.RoundedRect(rect, UiTheme.CornerRadius))
                using (var brush = new SolidBrush(fill))
                using (var pen = new Pen(border, 1f))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }

                if (done)
                {
                    float cx = rect.X + rect.Width / 2f;
                    float cy = rect.Y + rect.Height / 2f;
                    float u = rect.Height * 0.55f;
                    using (var mark = new Pen(_failed ? UiTheme.Danger : UiTheme.Success, 2f))
                    {
                        mark.StartCap = LineCap.Round;
                        mark.EndCap = LineCap.Round;
                        mark.LineJoin = LineJoin.Round;
                        if (_failed)
                        {
                            g.DrawLine(mark, cx - u * 0.3f, cy - u * 0.3f, cx + u * 0.3f, cy + u * 0.3f);
                            g.DrawLine(mark, cx + u * 0.3f, cy - u * 0.3f, cx - u * 0.3f, cy + u * 0.3f);
                        }
                        else
                        {
                            g.DrawLines(mark, new[]
                            {
                                new PointF(cx - u * 0.38f, cy + u * 0.02f),
                                new PointF(cx - u * 0.1f, cy + u * 0.3f),
                                new PointF(cx + u * 0.4f, cy - u * 0.28f)
                            });
                        }
                    }
                }
                else
                {
                    TextRenderer.DrawText(
                        g,
                        (i + 1).ToString(),
                        Font,
                        Rectangle.Round(rect),
                        current ? UiTheme.Ink : UiTheme.TextFaint,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }

            AccessibleName = _completed + " of 3 samples captured";
        }
    }
}
