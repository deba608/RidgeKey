using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

namespace RidgeKey.App
{
    /// <summary>
    /// Borderless topmost lock screen shown on one monitor. The primary instance handles focus
    /// and owns the "Use Windows lock" action; every instance covers its full screen bounds.
    /// </summary>
    internal sealed class OverlayForm : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_APPWINDOW = 0x00040000;

        private readonly bool _primary;
        private readonly Timer _timer;
        private readonly SignButton _windowsLockButton;

        private Font _clockFont;
        private Font _dateFont;
        private Font _brandFont;
        private Font _statusFont;
        private Font _captionFont;
        private Font _noteFont;
        private Font _tagFont;
        private Font _bandBodyFont;

        private float _scale = 1f;
        private string _clockText = string.Empty;
        private string _dateText = string.Empty;
        private string _status = "Place your finger on the scanner";
        private StatusTone _tone = StatusTone.Normal;
        private bool _closing;
        private string _attempts;


        public event EventHandler UseWindowsLockRequested;

        public OverlayForm(bool primary, Screen screen)
        {
            _primary = primary;

            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            TopMost = true;
            KeyPreview = true;
            BackColor = UiTheme.Ground;
            ForeColor = UiTheme.TextPrimary;
            Text = "RidgeKey Lock";
            Padding = Padding.Empty;

            // Create child controls before setting Bounds: the resize fires OnResize -> LayoutControls.
            _windowsLockButton = new SignButton
            {
                Name = "WindowsLockButton",
                Text = "Use Windows lock",
                AccessibleName = "Use Windows lock",
                AccessibleDescription = "Locks Windows and closes the RidgeKey overlay.",
                Kind = SignButtonKind.Secondary
            };
            _windowsLockButton.Click += delegate
            {
                EventHandler handler = UseWindowsLockRequested;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            };
            Controls.Add(_windowsLockButton);

            _timer = new Timer();
            _timer.Interval = 1000;
            _timer.Tick += OnTimerTick;

            Bounds = screen.Bounds;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle = (cp.ExStyle | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
                return cp;
            }
        }

        public void SetStatus(string text, StatusTone tone)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<string, StatusTone>(SetStatus), text, tone);
                }
                catch
                {
                    // The overlay is closing.
                }

                return;
            }

            if (_status != text || _tone != tone)
            {
                _status = text ?? string.Empty;
                _tone = tone;
                Invalidate();
            }
        }

        /// <summary>Shows "failed/max" in the band's counter cell whenever the message carries none.</summary>
        public void SetAttempts(int failed, int max)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<int, int>(SetAttempts), failed, max);
                }
                catch
                {
                    // The overlay is closing.
                }

                return;
            }

            string text = max > 0 ? failed + "/" + max : null;
            if (text != _attempts)
            {
                _attempts = text;
                Invalidate();
            }
        }

        public void PrepareClose()
        {
            _closing = true;
            _timer.Stop();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            UpdateClock();
            RebuildFonts();
            LayoutControls();
            _timer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_primary)
            {
                ForceForeground();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RebuildFonts();
            LayoutControls();
            Invalidate();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (_primary && !_closing && Visible && !Disposing)
            {
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (_primary && !_closing && Visible && !IsDisposed && !ContainsFocus)
                        {
                            ForceForeground();
                        }
                    }));
                }
                catch
                {
                    // The overlay is closing.
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_closing && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                return;
            }

            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            _timer.Dispose();
            DisposeFonts();
            base.OnFormClosed(e);
        }

        private void DisposeFonts()
        {
            var fonts = new[] { _clockFont, _dateFont, _brandFont, _statusFont, _captionFont, _noteFont, _tagFont, _bandBodyFont };
            foreach (Font font in fonts)
            {
                if (font != null)
                {
                    font.Dispose();
                }
            }
        }

        private void RebuildFonts()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }

            float s = Math.Max(0.55f, Math.Min(ClientSize.Width / 1440f, ClientSize.Height / 900f));
            _scale = s;
            DisposeFonts();
            _clockFont = new Font("Segoe UI Light", 128f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _dateFont = new Font("Segoe UI", 19f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _brandFont = new Font("Segoe UI Semibold", 19f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _statusFont = new Font("Segoe UI Semibold", 25f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _bandBodyFont = new Font("Segoe UI", 16f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _captionFont = new Font("Segoe UI", 15f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _noteFont = new Font("Segoe UI", 13f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _tagFont = new Font("Segoe UI Semibold", 12.5f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            if (_windowsLockButton != null)
            {
                _windowsLockButton.Font = new Font("Segoe UI Semibold", Math.Max(9f, 12f * s), FontStyle.Regular, GraphicsUnit.Point);
            }
        }

        private void LayoutControls()
        {
            if (_windowsLockButton == null)
            {
                return;
            }

            float s = _scale;
            int bw = (int)Math.Round(232f * s);
            int bh = (int)Math.Round(46f * s);
            if (bw < 170)
            {
                bw = 170;
            }

            if (bh < 36)
            {
                bh = 36;
            }

            if (bw > ClientSize.Width - 24)
            {
                bw = Math.Max(120, ClientSize.Width - 24);
            }

            int x = (ClientSize.Width - bw) / 2;
            int y = (int)Math.Round(ClientSize.Height - 76f * s - bh);
            _windowsLockButton.Bounds = new Rectangle(x, y, bw, bh);
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            UpdateClock();
            if (!Visible || _closing)
            {
                return;
            }

            try
            {
                Native.SetWindowPos(
                    Handle,
                    Native.HWND_TOPMOST,
                    0,
                    0,
                    0,
                    0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);

                if (_primary && Form.ActiveForm != this)
                {
                    ForceForeground();
                }
            }
            catch
            {
                // Ignore transient window state errors.
            }

            Invalidate();
        }

        private void ForceForeground()
        {
            try
            {
                BringToFront();
                Activate();
                Native.SetForegroundWindow(Handle);
            }
            catch
            {
                // Focus stealing prevention can reject this briefly; the timer retries.
            }
        }

        private void UpdateClock()
        {
            DateTime now = DateTime.Now;
            _clockText = now.ToString("HH:mm", CultureInfo.CurrentCulture);
            _dateText = now.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 0 || h <= 0 || _clockFont == null)
            {
                return;
            }

            float s = _scale;
            g.Clear(UiTheme.Ground);
            float centerX = w / 2f;
            Color tone = UiTheme.LampColor(_tone);

            using (var center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                center.Trimming = StringTrimming.EllipsisCharacter;
                center.FormatFlags = StringFormatFlags.NoWrap;

                // Header: logo tile + wordmark (left), lamp + LOCKED (right), hairline rule below.
                float margin = 44f * s;
                float tile = 30f * s;
                UiTheme.DrawLogoTile(g, new RectangleF(margin, margin, tile, tile));
                using (var brandBrush = new SolidBrush(UiTheme.TextPrimary))
                using (var left = new StringFormat { LineAlignment = StringAlignment.Center })
                {
                    g.DrawString("RidgeKey", _brandFont, brandBrush, new RectangleF(margin + tile + 12f * s, margin, 300f * s, tile), left);
                }

                string tag = "LOCKED";
                SizeF tagSize = g.MeasureString(tag, _tagFont);
                float tagRight = w - margin;
                using (var tagBrush = new SolidBrush(UiTheme.TextMuted))
                using (var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(tag, _tagFont, tagBrush, new RectangleF(tagRight - 200f * s, margin, 200f * s, tile), right);
                }

                float lampD = 10f * s;
                using (var lamp = new SolidBrush(tone))
                {
                    g.FillEllipse(lamp, tagRight - tagSize.Width - 6f * s - lampD, margin + (tile - lampD) / 2f, lampD, lampD);
                }

                float ruleY = (float)Math.Round(margin + tile + 18f * s) + 0.5f;
                using (var rule = new Pen(UiTheme.Hairline, 1f))
                {
                    g.DrawLine(rule, margin, ruleY, w - margin, ruleY);
                }

                // Clock and date.
                float clockTop = ruleY + 18f * s;
                var clockRect = new RectangleF(0, clockTop, w, 150f * s);
                using (var clockBrush = new SolidBrush(UiTheme.TextPrimary))
                {
                    g.DrawString(_clockText, _clockFont, clockBrush, clockRect, center);
                }

                var dateRect = new RectangleF(0, clockRect.Bottom - 4f * s, w, 30f * s);
                using (var dateBrush = new SolidBrush(UiTheme.TextMuted))
                {
                    g.DrawString(_dateText, _dateFont, dateBrush, dateRect, center);
                }

                // Emblem in its lamp ring.
                float ringSize = 200f * s;
                float ringTop = dateRect.Bottom + 34f * s;
                UiTheme.DrawEmblemRing(g, new RectangleF(centerX - ringSize / 2f, ringTop, ringSize, ringSize), tone, s);

                // Status sign band (the signature): aspect ground, lamp, message, attempt counter.
                float bandH = 74f * s;
                float bandW = Math.Min(720f * s, w * 0.9f);
                float textH = UiTheme.MeasureStatusTextHeight(g, _status, _statusFont, bandW, bandH, s, _attempts != null);
                float lineH = _statusFont.GetHeight(g);
                float reservedH = Math.Max(bandH, lineH * 2f + 30f * s);
                bandH = Math.Max(bandH, textH + 30f * s);
                var band = new RectangleF(centerX - bandW / 2f, ringTop + ringSize + 36f * s, bandW, bandH);
                UiTheme.DrawStatusBand(g, band, _status, _tone, _statusFont, _bandBodyFont, s, _attempts);

                // Supporting caption.
                var captionRect = new RectangleF(w * 0.1f, band.Y + reservedH + 14f * s, w * 0.8f, 28f * s);
                using (var captionBrush = new SolidBrush(UiTheme.TextMuted))
                {
                    g.DrawString("Your fingerprint templates are encrypted for this Windows user.", _captionFont, captionBrush, captionRect, center);
                }

                // Bottom note.
                var noteRect = new RectangleF(0, h - 52f * s, w, 26f * s);
                using (var noteBrush = new SolidBrush(UiTheme.TextFaint))
                {
                    g.DrawString("Ctrl+Alt+Del always opens Windows security", _noteFont, noteBrush, noteRect, center);
                }
            }
        }
    }
}
