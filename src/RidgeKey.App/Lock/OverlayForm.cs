using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

namespace RidgeKey.App
{
    internal enum StatusTone
    {
        Normal,
        Warning,
        Error,
        Success
    }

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
        private readonly PillButton _windowsLockButton;

        private Font _clockFont;
        private Font _dateFont;
        private Font _brandFont;
        private Font _statusFont;
        private Font _captionFont;
        private Font _noteFont;
        private Font _tagFont;

        private float _scale = 1f;
        private string _clockText = string.Empty;
        private string _dateText = string.Empty;
        private string _status = "Place your finger on the scanner";
        private StatusTone _tone = StatusTone.Normal;
        private bool _closing;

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
            BackColor = UiTheme.BackgroundTop;
            ForeColor = UiTheme.TextPrimary;
            Text = "RidgeKey Lock";
            Padding = Padding.Empty;

            // Create child controls before setting Bounds: the resize fires OnResize -> LayoutControls.
            _windowsLockButton = new PillButton
            {
                Name = "WindowsLockButton",
                Text = "Use Windows lock",
                AccessibleName = "Use Windows lock",
                AccessibleDescription = "Locks Windows and closes the RidgeKey overlay.",
                CanvasColor = UiTheme.DeepNavy,
                FillColor = Color.FromArgb(15, 36, 64),
                HoverColor = Color.FromArgb(23, 55, 93),
                BorderColor = Color.FromArgb(69, 108, 157),
                TextColor = UiTheme.TextPrimary,
                CornerRadius = 20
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
            var fonts = new[] { _clockFont, _dateFont, _brandFont, _statusFont, _captionFont, _noteFont, _tagFont };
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
            _clockFont = new Font("Segoe UI Light", 92f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _dateFont = new Font("Segoe UI", 19f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _brandFont = new Font("Segoe UI Semibold", 19f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _statusFont = new Font("Segoe UI Semibold", 26f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _captionFont = new Font("Segoe UI", 14.5f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _noteFont = new Font("Segoe UI", 12.5f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            _tagFont = new Font("Segoe UI Semibold", 12.5f * s, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        private void LayoutControls()
        {
            if (_windowsLockButton == null)
            {
                return;
            }

            float s = _scale;
            int bw = (int)Math.Round(214f * s);
            int bh = (int)Math.Round(44f * s);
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
            int y = (int)Math.Round(ClientSize.Height - 102f * s);
            _windowsLockButton.Bounds = new Rectangle(x, y, bw, bh);
            _windowsLockButton.CornerRadius = Math.Max(14, bh / 2);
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

        private Color ToneColor(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Warning:
                    return UiTheme.Warning;
                case StatusTone.Error:
                    return UiTheme.Danger;
                case StatusTone.Success:
                    return UiTheme.Success;
                default:
                    return UiTheme.TextPrimary;
            }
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
            using (var bg = new LinearGradientBrush(
                new Rectangle(0, 0, w, h),
                UiTheme.BackgroundTop,
                UiTheme.BackgroundBottom,
                90f))
            {
                g.FillRectangle(bg, 0, 0, w, h);
            }

            // Soft ambient glow behind the sensor area.
            float centerX = w / 2f;
            float fgSize = 166f * s;
            float fgCenterY = h * 0.425f;
            using (var glowPath = new GraphicsPath())
            {
                float gr = fgSize * 1.15f;
                glowPath.AddEllipse(centerX - gr, fgCenterY - gr, gr * 2f, gr * 2f);
                using (var glow = new PathGradientBrush(glowPath))
                {
                    Color accent = ToneAccent();
                    glow.CenterColor = Color.FromArgb(32, accent);
                    glow.SurroundColors = new[] { Color.FromArgb(0, accent) };
                    g.FillEllipse(glow, centerX - gr, fgCenterY - gr, gr * 2f, gr * 2f);
                }
            }

            using (var center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                center.Trimming = StringTrimming.EllipsisCharacter;
                center.FormatFlags = StringFormatFlags.NoWrap;

                // Brand mark (top-left).
                float margin = 42f * s;
                var mark = new RectangleF(margin, margin - 2f * s, 32f * s, 32f * s);
                UiTheme.DrawFingerprint(g, mark, UiTheme.Accent, Math.Max(1.5f, 2.3f * s));
                using (var brandBrush = new SolidBrush(UiTheme.TextPrimary))
                {
                    g.DrawString("RidgeKey", _brandFont, brandBrush, margin + 42f * s, margin + 3f * s);
                }

                // Locked tag (top-right).
                string tag = "LOCKED";
                SizeF tagSize = g.MeasureString(tag, _tagFont);
                float tagPadX = 12f * s;
                float tagPadY = 6f * s;
                var tagRect = new RectangleF(
                    w - margin - tagSize.Width - tagPadX * 2f,
                    margin,
                    tagSize.Width + tagPadX * 2f,
                    tagSize.Height + tagPadY * 2f);
                using (GraphicsPath tagPath = UiTheme.RoundedRect(tagRect, tagRect.Height / 2f))
                using (var tagFill = new SolidBrush(Color.FromArgb(26, 60, 95)))
                using (var tagPen = new Pen(Color.FromArgb(150, 51, 102, 148), 1.2f * s))
                using (var tagBrush = new SolidBrush(UiTheme.AccentBright))
                {
                    g.FillPath(tagFill, tagPath);
                    g.DrawPath(tagPen, tagPath);
                    g.DrawString(tag, _tagFont, tagBrush, tagRect, center);
                }

                // Clock and date.
                var clockRect = new RectangleF(0, h * 0.095f, w, 112f * s);
                using (var clockBrush = new SolidBrush(UiTheme.TextPrimary))
                {
                    g.DrawString(_clockText, _clockFont, clockBrush, clockRect, center);
                }

                var dateRect = new RectangleF(0, h * 0.095f + 106f * s, w, 32f * s);
                using (var dateBrush = new SolidBrush(UiTheme.TextMuted))
                {
                    g.DrawString(_dateText, _dateFont, dateBrush, dateRect, center);
                }

                // Fingerprint emblem.
                var fgRect = new RectangleF(centerX - fgSize / 2f, fgCenterY - fgSize / 2f, fgSize, fgSize);
                UiTheme.DrawFingerprint(g, fgRect, ToneAccent(), Math.Max(2f, 5f * s));

                // Main status line.
                var statusRect = new RectangleF(w * 0.08f, h * 0.585f, w * 0.84f, 48f * s);
                using (var statusBrush = new SolidBrush(ToneColor(_tone)))
                {
                    g.DrawString(_status, _statusFont, statusBrush, statusRect, center);
                }

                // Supporting caption.
                var captionRect = new RectangleF(w * 0.1f, h * 0.585f + 47f * s, w * 0.8f, 30f * s);
                using (var captionBrush = new SolidBrush(UiTheme.TextMuted))
                {
                    g.DrawString("Your fingerprint templates are encrypted for this Windows user.", _captionFont, captionBrush, captionRect, center);
                }

                // Bottom note.
                var noteRect = new RectangleF(0, h - 34f * s, w, 24f * s);
                using (var noteBrush = new SolidBrush(Color.FromArgb(135, 148, 163, 184)))
                {
                    g.DrawString("Ctrl+Alt+Del always opens Windows security", _noteFont, noteBrush, noteRect, center);
                }
            }
        }

        private Color ToneAccent()
        {
            switch (_tone)
            {
                case StatusTone.Warning:
                    return UiTheme.Warning;
                case StatusTone.Error:
                    return UiTheme.Danger;
                case StatusTone.Success:
                    return UiTheme.Success;
                default:
                    return UiTheme.Accent;
            }
        }
    }
}
