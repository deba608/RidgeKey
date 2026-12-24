using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RidgeKey.App
{
    /// <summary>
    /// Borderless topmost lock screen shown on one monitor, in the style of the macOS lock screen:
    /// colour-wash wallpaper, date and large clock, a glass sensor disc with the user's name and
    /// the scan status, attempt dots, and a glass "Use Windows lock" capsule. The primary instance
    /// handles focus; every instance covers its full screen bounds.
    /// </summary>
    internal sealed class OverlayForm : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_APPWINDOW = 0x00040000;
        private const int MaxDots = 10;

        private static readonly Regex CounterPattern = new Regex(@"\s*\((\d+)\s*/\s*(\d+)\)\s*$", RegexOptions.Compiled);

        private readonly bool _primary;
        private readonly Timer _timer;
        private readonly GlassButton _windowsLockButton;
        private readonly string _userName;

        private Bitmap _wallpaper;
        private Font _clockFont;
        private Font _dateFont;
        private Font _brandFont;
        private Font _nameFont;
        private Font _statusFont;
        private Font _noteFont;
        private Font _buttonFont;
        private readonly System.Collections.Generic.List<Font> _retiredFonts = new System.Collections.Generic.List<Font>();

        private float _scale = 1f;
        private string _clockText = string.Empty;
        private string _dateText = string.Empty;
        private string _status = "Place your finger on the scanner";
        private StatusTone _tone = StatusTone.Normal;
        private bool _closing;
        private int _failed;
        private int _maxAttempts;

        // Animation state.
        private float _intro = 1f;
        private float _pulse;
        private float _shake;
        private float _dotPop = 1f;
        private float _check;
        private float _discPop = 1f;
        private float _toneMix = 1f;
        private Color _discFrom = Color.FromArgb(41, 255, 255, 255);
        private Color _discTo = Color.FromArgb(41, 255, 255, 255);
        private Animation _pulseLoop;
        private Animation _toneAnim;
        private Animation _shakeAnim;

        public event EventHandler UseWindowsLockRequested;

        public OverlayForm(bool primary, Screen screen)
        {
            _primary = primary;
            _userName = ReadUserName();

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
            BackColor = Color.FromArgb(7, 20, 38);
            ForeColor = Color.White;
            Text = "RidgeKey Lock";
            Padding = Padding.Empty;

            // Create child controls before setting Bounds: the resize fires OnResize -> LayoutControls.
            _windowsLockButton = new GlassButton
            {
                Name = "WindowsLockButton",
                Text = "Use Windows lock",
                AccessibleName = "Use Windows lock",
                AccessibleDescription = "Locks Windows and closes the RidgeKey overlay."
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

            text = text ?? string.Empty;
            if (_status == text && _tone == tone)
            {
                return;
            }

            StatusTone before = _tone;
            _status = text;
            _tone = tone;
            AccessibleDescription = text;
            if (before != tone)
            {
                OnToneChanged(before, tone);
            }
            else if (tone == StatusTone.Error)
            {
                ShakeDisc();
            }

            Invalidate(ClusterBounds());
        }

        /// <summary>Shows failed attempts as dots under the status line.</summary>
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

            bool grew = failed > _failed;
            _failed = Math.Max(0, failed);
            _maxAttempts = Math.Max(0, max);
            if (grew && IsHandleCreated)
            {
                _dotPop = 0f;
                Animator.Start(this, 380, t =>
                {
                    _dotPop = t;
                    Invalidate(ClusterBounds());
                });
            }

            Invalidate(ClusterBounds());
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

            // Entrance: the clock settles down, then the sensor cluster rises in.
            _intro = 0f;
            Animator.Start(this, 900, t =>
            {
                _intro = t;
                Invalidate();
            });
            StartPulse();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RebuildFonts();
            RebuildWallpaper();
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
            if (_pulseLoop != null)
            {
                _pulseLoop.Stop();
            }

            DisposeFonts();
            foreach (Font retired in _retiredFonts)
            {
                retired.Dispose();
            }

            _retiredFonts.Clear();
            if (_wallpaper != null)
            {
                _wallpaper.Dispose();
                _wallpaper = null;
            }

            base.OnFormClosed(e);
        }

        private void OnToneChanged(StatusTone before, StatusTone after)
        {
            _discFrom = UiTheme.Mix(_discFrom, _discTo, _toneMix);
            _discTo = DiscColor(after);
            _toneMix = 0f;
            if (_toneAnim != null)
            {
                _toneAnim.Stop();
            }

            _toneAnim = Animator.Start(this, 260, t =>
            {
                _toneMix = Ease.OutCubic(t);
                Invalidate(ClusterBounds());
            });

            if (after == StatusTone.Error)
            {
                ShakeDisc();
            }

            if (after == StatusTone.Success)
            {
                _check = 0f;
                Animator.Start(this, 450, t =>
                {
                    _discPop = 0.85f + 0.15f * Ease.OutBack(t);
                    _check = Ease.OutCubic(Math.Min(1f, t * 1.25f));
                    Invalidate(ClusterBounds());
                });
            }
            else
            {
                _check = 0f;
                _discPop = 1f;
            }

            if (after == StatusTone.Normal)
            {
                StartPulse();
            }
        }

        private void ShakeDisc()
        {
            if (_shakeAnim != null)
            {
                _shakeAnim.Stop();
            }

            _shakeAnim = Animator.Start(this, 480, t =>
            {
                _shake = Ease.Shake(t) * 16f * _scale;
                Invalidate(ClusterBounds());
            });
        }

        private void StartPulse()
        {
            if (!IsHandleCreated || (_pulseLoop != null && _pulseLoop.IsRunning))
            {
                return;
            }

            _pulseLoop = Animator.Loop(this, seconds =>
            {
                if (_closing || _tone != StatusTone.Normal)
                {
                    _pulse = 0f;
                    Invalidate(ClusterBounds());
                    return false;
                }

                _pulse = (float)(seconds % 1.6 / 1.6);
                Invalidate(ClusterBounds());
                return true;
            });
        }

        private static Color DiscColor(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Error:
                    return Color.FromArgb(110, UiTheme.LockRed);
                case StatusTone.Warning:
                    return Color.FromArgb(95, UiTheme.LockAmber);
                case StatusTone.Success:
                    return Color.FromArgb(128, UiTheme.LockGreen);
                default:
                    return Color.FromArgb(41, 255, 255, 255);
            }
        }

        private void DisposeFonts()
        {
            var fonts = new[] { _clockFont, _dateFont, _brandFont, _nameFont, _statusFont, _noteFont };
            foreach (Font font in fonts)
            {
                if (font != null)
                {
                    font.Dispose();
                }
            }

            _clockFont = _dateFont = _brandFont = _nameFont = _statusFont = _noteFont = null;
        }

        private void RebuildFonts()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }

            // Height drives the size; the width limit only matters on portrait monitors.
            float s = Math.Max(0.55f, Math.Min(ClientSize.Width / 1000f, ClientSize.Height / 900f));
            _scale = s;
            DisposeFonts();
            _clockFont = UiTheme.Display(124f * s, true);
            _dateFont = UiTheme.Display(24f * s, true);
            _brandFont = UiTheme.TextAbsolute(15f * s, true);
            _nameFont = UiTheme.Display(24f * s, true);
            _statusFont = UiTheme.TextAbsolute(19f * s, true);
            _noteFont = UiTheme.TextAbsolute(15f * s, false);
            if (_windowsLockButton != null)
            {
                // The previous button font may still be referenced by pending paints; it is
                // released with the form rather than here.
                if (_buttonFont != null)
                {
                    _retiredFonts.Add(_buttonFont);
                }

                _buttonFont = UiTheme.TextAbsolute(16f * s, true);
                _windowsLockButton.Font = _buttonFont;
            }
        }

        /// <summary>Paints the colour-wash wallpaper once per size; every frame copies it.</summary>
        private void RebuildWallpaper()
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            if (_wallpaper != null)
            {
                _wallpaper.Dispose();
            }

            _wallpaper = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(_wallpaper))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half; // Without it the first row and column blend with black.
                var all = new Rectangle(0, 0, w, h);
                using (var ground = new LinearGradientBrush(all, Color.FromArgb(7, 20, 38), Color.FromArgb(13, 46, 69), 60f))
                {
                    g.FillRectangle(ground, all);
                }

                DrawBlob(g, w * 0.16f, h * 0.20f, h * 0.62f, Color.FromArgb(34, 211, 238), 105);
                DrawBlob(g, w * 0.86f, h * 0.26f, h * 0.70f, Color.FromArgb(59, 91, 219), 120);
                DrawBlob(g, w * 0.66f, h * 0.92f, h * 0.72f, Color.FromArgb(112, 72, 232), 100);
                DrawBlob(g, w * 0.10f, h * 0.95f, h * 0.55f, Color.FromArgb(18, 184, 134), 80);

                // Soft darkening behind the clock keeps the white type legible over any blob.
                using (var top = new LinearGradientBrush(new Rectangle(0, 0, w, h / 2 + 1), Color.FromArgb(70, 4, 10, 22), Color.FromArgb(0, 4, 10, 22), 90f))
                {
                    g.FillRectangle(top, 0, 0, w, h / 2);
                }
            }

            Dither(_wallpaper);
        }

        /// <summary>One level of noise per channel, so the slow dark gradients do not show bands.</summary>
        private static void Dither(Bitmap bitmap)
        {
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
            try
            {
                var row = new byte[data.Width * 4];
                uint seed = 2463534242;
                for (int y = 0; y < data.Height; y++)
                {
                    IntPtr line = IntPtr.Add(data.Scan0, y * data.Stride);
                    Marshal.Copy(line, row, 0, row.Length);
                    for (int x = 0; x < row.Length; x += 4)
                    {
                        seed ^= seed << 13;
                        seed ^= seed >> 17;
                        seed ^= seed << 5;
                        int noise = (int)(seed % 3) - 1;
                        for (int c = 0; c < 3; c++)
                        {
                            row[x + c] = (byte)Math.Max(0, Math.Min(255, row[x + c] + noise));
                        }
                    }

                    Marshal.Copy(row, 0, line, row.Length);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        private static void DrawBlob(Graphics g, float cx, float cy, float radius, Color color, int alpha)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                using (var brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = Color.FromArgb(alpha, color);
                    brush.SurroundColors = new[] { Color.FromArgb(0, color) };
                    brush.Blend = new Blend
                    {
                        Factors = new[] { 0f, 0.35f, 0.75f, 1f },
                        Positions = new[] { 0f, 0.35f, 0.7f, 1f }
                    };
                    g.FillPath(brush, path);
                }
            }
        }

        private void LayoutControls()
        {
            if (_windowsLockButton == null || ClientSize.Width <= 0)
            {
                return;
            }

            float s = _scale;
            int bh = (int)Math.Round(46f * s);
            int bw = (int)Math.Round(214f * s);
            if (_windowsLockButton.Font != null)
            {
                Size text = TextRenderer.MeasureText(_windowsLockButton.Text, _windowsLockButton.Font);
                bw = Math.Max(bw, text.Width + (int)Math.Round(78f * s));
            }

            int x = (ClientSize.Width - bw) / 2;
            int y = ClientSize.Height - (int)Math.Round(132f * s);
            _windowsLockButton.Bounds = new Rectangle(x, y, bw, bh);
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            string before = _clockText;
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

            if (before != _clockText)
            {
                Invalidate();
            }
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
            _dateText = now.ToString("dddd, d MMMM", CultureInfo.CurrentCulture);
        }

        private static string ReadUserName()
        {
            try
            {
                string name = Environment.UserName;
                return string.IsNullOrEmpty(name) ? null : name;
            }
            catch
            {
                return null;
            }
        }

        // ---- Sensor cluster geometry -------------------------------------------------------------

        private float DiscSize
        {
            get { return 112f * _scale; }
        }

        private PointF DiscCenter
        {
            get { return new PointF(ClientSize.Width / 2f, ClientSize.Height * 0.5f + 46f * _scale); }
        }

        private Rectangle ClusterBounds()
        {
            PointF c = DiscCenter;
            float half = Math.Max(DiscSize * 1.7f, 330f * _scale);
            float top = c.Y - DiscSize * 1.05f;
            float bottom = c.Y + DiscSize / 2f + 190f * _scale;
            return Rectangle.Round(RectangleF.FromLTRB(c.X - half, top - 30f * _scale, c.X + half, bottom + 40f * _scale));
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Everything is painted in OnPaint from the cached wallpaper.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (_wallpaper == null || _wallpaper.Width != ClientSize.Width || _wallpaper.Height != ClientSize.Height)
            {
                RebuildWallpaper();
            }

            if (_wallpaper != null)
            {
                // Pixel-exact copy: interpolation would darken the edge of every repainted area.
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(_wallpaper, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
                g.CompositingMode = CompositingMode.SourceOver;
                g.PixelOffsetMode = PixelOffsetMode.Default;
            }

            if (_clockFont == null)
            {
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float s = _scale;
            int w = ClientSize.Width;

            DrawBrandCapsule(g, s, w);

            // Clock block: settles down from slightly above while it fades in.
            float clockT = Ease.OutCubic(Math.Min(1f, _intro / 0.7f));
            float clockDy = (1f - clockT) * -18f * s;
            int clockAlpha = (int)(255 * clockT);
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
            {
                float dateY = ClientSize.Height * 0.14f + clockDy;
                using (var dateBrush = new SolidBrush(Color.FromArgb((int)(clockAlpha * 0.86f), 255, 255, 255)))
                {
                    g.DrawString(_dateText, _dateFont, dateBrush, new RectangleF(0, dateY, w, 42f * s), format);
                }

                using (var clockBrush = new SolidBrush(Color.FromArgb((int)(clockAlpha * 0.92f), 255, 255, 255)))
                {
                    g.DrawString(_clockText, _clockFont, clockBrush, new RectangleF(0, dateY + 20f * s, w, 170f * s), format);
                }
            }

            DrawCluster(g, s, w);

            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var noteBrush = new SolidBrush(Color.FromArgb((int)(185 * clockT), 255, 255, 255)))
            {
                g.DrawString(
                    "Ctrl + Alt + Del always opens Windows security",
                    _noteFont,
                    noteBrush,
                    new RectangleF(0, ClientSize.Height - 64f * s, w, 24f * s),
                    format);
            }
        }

        private void DrawBrandCapsule(Graphics g, float s, int w)
        {
            const string brand = "RidgeKey";
            SizeF text = g.MeasureString(brand, _brandFont);
            float h = 30f * s;
            float glyph = 13f * s;
            float capW = 12f * s + glyph + 7f * s + text.Width + 12f * s;
            var cap = new RectangleF(w - 24f * s - capW, 20f * s, capW, h);
            using (GraphicsPath p = UiTheme.RoundedRect(cap, h / 2f))
            using (var fill = new SolidBrush(Color.FromArgb(36, 255, 255, 255)))
            using (var edge = new Pen(Color.FromArgb(56, 255, 255, 255), 1f))
            {
                g.FillPath(fill, p);
                g.DrawPath(edge, p);
            }

            DrawLockGlyph(g, new RectangleF(cap.X + 12f * s, cap.Y + (h - glyph) / 2f, glyph, glyph), Color.FromArgb(235, 255, 255, 255), s);
            using (var b = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
            using (var format = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.DrawString(brand, _brandFont, b, new RectangleF(cap.X + 12f * s + glyph + 6f * s, cap.Y, text.Width + 4f, h), format);
            }
        }

        private static void DrawLockGlyph(Graphics g, RectangleF r, Color color, float s)
        {
            using (var pen = new Pen(color, Math.Max(1.2f, 1.6f * s)))
            using (var brush = new SolidBrush(color))
            {
                var body = new RectangleF(r.X, r.Y + r.Height * 0.42f, r.Width, r.Height * 0.58f);
                using (GraphicsPath p = UiTheme.RoundedRect(body, r.Width * 0.14f))
                {
                    g.FillPath(brush, p);
                }

                var shackle = new RectangleF(r.X + r.Width * 0.2f, r.Y, r.Width * 0.6f, r.Height * 0.8f);
                g.DrawArc(pen, shackle, 180f, 180f);
                g.DrawLine(pen, shackle.X, shackle.Y + shackle.Height / 2f, shackle.X, body.Y);
                g.DrawLine(pen, shackle.Right, shackle.Y + shackle.Height / 2f, shackle.Right, body.Y);
            }
        }

        private void DrawCluster(Graphics g, float s, int w)
        {
            float t = Ease.OutCubic(Ease.Clamp((_intro - 0.2f) / 0.7f));
            float dy = (1f - t) * 24f * s;
            int alpha = (int)(255 * t);
            if (alpha <= 0)
            {
                return;
            }

            PointF baseCenter = DiscCenter;
            var c = new PointF(baseCenter.X + _shake, baseCenter.Y + dy);
            float d = DiscSize * _discPop;
            var disc = new RectangleF(c.X - d / 2f, c.Y - d / 2f, d, d);

            // Pulse rings while waiting for a finger.
            if (_tone == StatusTone.Normal && t >= 1f)
            {
                DrawPulse(g, c, _pulse);
                DrawPulse(g, c, (_pulse + 0.5f) % 1f);
            }

            Color discFill = UiTheme.Mix(_discFrom, _discTo, _toneMix);
            using (var fill = new SolidBrush(Color.FromArgb(discFill.A * alpha / 255, discFill)))
            using (var edge = new Pen(Color.FromArgb(72 * alpha / 255, 255, 255, 255), Math.Max(1f, 1.2f * s)))
            {
                g.FillEllipse(fill, disc);
                g.DrawEllipse(edge, disc);
            }

            Color white = Color.FromArgb(alpha, 255, 255, 255);
            float inner = d * 0.5f;
            var mark = new RectangleF(c.X - inner / 2f, c.Y - inner / 2f, inner, inner);
            if (_tone == StatusTone.Success)
            {
                UiTheme.DrawCheck(g, mark, white, Math.Max(2.5f, 5f * s), _check);
            }
            else
            {
                FingerprintMark.Draw(g, RectangleF.Inflate(mark, d * 0.04f, d * 0.04f), white);
            }

            // State is never colour alone: problems also carry a cross or exclamation badge.
            if (_tone == StatusTone.Error || _tone == StatusTone.Warning)
            {
                float badge = 30f * s;
                var badgeRect = new RectangleF(c.X + d * 0.354f - badge / 2f, c.Y + d * 0.354f - badge / 2f, badge, badge);
                bool error = _tone == StatusTone.Error;
                using (var fill = new SolidBrush(Color.FromArgb(alpha, error ? UiTheme.LockRed : UiTheme.LockAmber)))
                {
                    g.FillEllipse(fill, badgeRect);
                }

                Color ink = Color.FromArgb(alpha, 24, 16, 20);
                if (error)
                {
                    UiTheme.DrawCross(g, RectangleF.Inflate(badgeRect, -badge * 0.12f, -badge * 0.12f), ink, 3f * s);
                }
                else
                {
                    UiTheme.DrawExclamation(g, badgeRect, ink, 3f * s);
                }
            }

            // Name, message and attempt dots stay still while the disc shakes.
            float textTop = baseCenter.Y + dy + DiscSize / 2f + 28f * s;
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
            {
                if (_userName != null)
                {
                    using (var nameBrush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                    {
                        g.DrawString(_userName, _nameFont, nameBrush, new RectangleF(0, textTop, w, 36f * s), format);
                    }

                    textTop += 37f * s;
                }

                string message = CounterPattern.Replace(_status ?? string.Empty, string.Empty);
                float boxW = Math.Min(w - 48f * s, 620f * s);
                var box = new RectangleF((w - boxW) / 2f, textTop, boxW, 62f * s);
                Color msgColor = _tone == StatusTone.Warning ? UiTheme.LockAmber : (_tone == StatusTone.Error ? Color.FromArgb(255, 168, 170) : Color.White);
                int msgAlpha = _tone == StatusTone.Normal ? alpha * 225 / 255 : alpha;
                using (var msgBrush = new SolidBrush(Color.FromArgb(msgAlpha, msgColor)))
                {
                    g.DrawString(message, _statusFont, msgBrush, box, format);
                }

                SizeF used = g.MeasureString(message, _statusFont, (int)boxW, format);
                textTop += Math.Max(22f * s, used.Height) + 14f * s;
            }

            DrawAttemptDots(g, w, textTop, alpha, s);
        }

        private void DrawPulse(Graphics g, PointF c, float phase)
        {
            float eased = Ease.OutCubic(phase);
            float d = DiscSize * (1f + 0.36f * eased);
            int a = (int)(70 * (1f - phase));
            if (a <= 0)
            {
                return;
            }

            using (var pen = new Pen(Color.FromArgb(a, 255, 255, 255), Math.Max(1f, 1.5f * _scale)))
            {
                g.DrawEllipse(pen, c.X - d / 2f, c.Y - d / 2f, d, d);
            }
        }

        private void DrawAttemptDots(Graphics g, int w, float y, int alpha, float s)
        {
            // Nothing to report before the first failure.
            if (_maxAttempts <= 0 || _failed <= 0)
            {
                return;
            }

            if (_maxAttempts > MaxDots)
            {
                using (var format = new StringFormat { Alignment = StringAlignment.Center })
                using (var b = new SolidBrush(Color.FromArgb(alpha * 225 / 255, 255, 255, 255)))
                {
                    g.DrawString(_failed + " of " + _maxAttempts + " attempts used", _noteFont, b, new RectangleF(0, y - 4f * s, w, 26f * s), format);
                }

                return;
            }

            int count = _maxAttempts;
            float dot = 10f * s;
            float gap = 10f * s;
            float total = count * dot + (count - 1) * gap;
            float x = (w - total) / 2f;
            for (int i = 0; i < count; i++)
            {
                bool used = i < _failed;
                float size = dot;
                if (used && i == _failed - 1 && _dotPop < 1f)
                {
                    size = dot * (0.2f + 0.8f * Ease.OutBack(_dotPop));
                }

                var r = new RectangleF(x + i * (dot + gap) + (dot - size) / 2f, y + (dot - size) / 2f, size, size);
                if (used)
                {
                    using (var b = new SolidBrush(Color.FromArgb(alpha, UiTheme.LockRed)))
                    {
                        g.FillEllipse(b, r);
                    }
                }
                else
                {
                    using (var p = new Pen(Color.FromArgb(alpha * 170 / 255, 255, 255, 255), Math.Max(1f, 1.4f * s)))
                    {
                        g.DrawEllipse(p, r);
                    }
                }
            }
        }

        /// <summary>Translucent capsule button for the lock screen, with a Windows glyph.</summary>
        private sealed class GlassButton : Button
        {
            private bool _hover;
            private bool _pressed;

            public GlassButton()
            {
                SetStyle(
                    ControlStyles.UserPaint |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.SupportsTransparentBackColor,
                    true);

                // ButtonBase marks itself opaque, which skips the background and leaves stale pixels
                // around the rounded face.
                SetStyle(ControlStyles.Opaque, false);
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                BackColor = Color.Transparent;
                ForeColor = Color.White;
                Cursor = Cursors.Hand;
                UseVisualStyleBackColor = false;
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _hover = true;
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _hover = false;
                _pressed = false;
                Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs mevent)
            {
                base.OnMouseDown(mevent);
                _pressed = true;
                Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs mevent)
            {
                base.OnMouseUp(mevent);
                _pressed = false;
                Invalidate();
            }

            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                Invalidate();
            }

            protected override void OnLostFocus(EventArgs e)
            {
                base.OnLostFocus(e);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs pevent)
            {
                Graphics g = pevent.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float pad = 2f;
                var r = new RectangleF(pad, pad, Width - pad * 2f - 1f, Height - pad * 2f - 1f);
                int fillA = _pressed ? 80 : (_hover ? 62 : 44);
                bool focusRing = Focused && ShowFocusCues;
                using (GraphicsPath p = UiTheme.RoundedRect(r, r.Height / 2f))
                using (var fill = new SolidBrush(Color.FromArgb(fillA, 255, 255, 255)))
                using (var edge = new Pen(Color.FromArgb(focusRing ? 220 : 70, 255, 255, 255), focusRing ? 2f : 1f))
                {
                    g.FillPath(fill, p);
                    g.DrawPath(edge, p);
                }

                Size text = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding);
                float glyph = Font.Height * 0.62f;
                float gap = glyph * 0.6f;
                float total = glyph + gap + text.Width;
                float x = (Width - total) / 2f;
                float gy = (Height - glyph) / 2f;
                float cell = (glyph - glyph * 0.1f) / 2f;
                using (var b = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
                {
                    g.FillRectangle(b, x, gy, cell, cell);
                    g.FillRectangle(b, x + glyph - cell, gy, cell, cell);
                    g.FillRectangle(b, x, gy + glyph - cell, cell, cell);
                    g.FillRectangle(b, x + glyph - cell, gy + glyph - cell, cell, cell);
                }

                using (var textBrush = new SolidBrush(Color.White))
                using (var format = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(Text, Font, textBrush, new RectangleF(x + glyph + gap, 0, text.Width + 8f, Height), format);
                }
            }
        }
    }
}
