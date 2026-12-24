using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RidgeKey.App
{
    internal static class UiTheme
    {
        public static readonly Color BackgroundTop = Color.FromArgb(5, 9, 18);
        public static readonly Color BackgroundBottom = Color.FromArgb(13, 27, 46);
        public static readonly Color Surface = Color.FromArgb(17, 30, 56);
        public static readonly Color SurfaceBorder = Color.FromArgb(38, 70, 112);
        public static readonly Color Accent = Color.FromArgb(34, 211, 238);
        public static readonly Color AccentBright = Color.FromArgb(103, 232, 249);
        public static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);
        public static readonly Color Warning = Color.FromArgb(251, 191, 36);
        public static readonly Color Danger = Color.FromArgb(248, 113, 113);
        public static readonly Color Success = Color.FromArgb(52, 211, 153);
        public static readonly Color DeepNavy = Color.FromArgb(7, 17, 33);

        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font("Segoe UI", size, style, GraphicsUnit.Point);
        }

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            if (d <= 0.5f || bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            if (d > bounds.Width)
            {
                d = bounds.Width;
            }

            if (d > bounds.Height)
            {
                d = bounds.Height;
            }

            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Draws the RidgeKey fingerprint emblem inside the supplied square-ish bounds.</summary>
        public static void DrawFingerprint(Graphics g, RectangleF bounds, Color color, float penWidth)
        {
            float size = Math.Min(bounds.Width, bounds.Height);
            if (size <= 4f)
            {
                return;
            }

            float cx = bounds.X + bounds.Width / 2f;
            float cy = bounds.Y + bounds.Height / 2f;

            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var glowPath = new GraphicsPath())
            {
                float glowR = size * 0.48f;
                glowPath.AddEllipse(cx - glowR, cy - glowR, glowR * 2f, glowR * 2f);
                using (var glow = new PathGradientBrush(glowPath))
                {
                    glow.CenterColor = Color.FromArgb(48, color);
                    glow.SurroundColors = new[] { Color.FromArgb(0, color) };
                    g.FillEllipse(glow, cx - glowR, cy - glowR, glowR * 2f, glowR * 2f);
                }
            }

            float w = Math.Max(1.4f, penWidth);
            float[] rx = { 0.315f, 0.262f, 0.209f, 0.156f, 0.103f };
            float[] ry = { 0.365f, 0.303f, 0.241f, 0.179f, 0.117f };
            float[] yOff = { -0.015f, 0.000f, 0.015f, 0.031f, 0.048f };

            for (int i = 0; i < rx.Length; i++)
            {
                var rect = new RectangleF(
                    cx - size * rx[i],
                    cy + size * yOff[i] - size * ry[i],
                    size * rx[i] * 2f,
                    size * ry[i] * 2f);
                int alpha = 255 - i * 22;
                using (var pen = new Pen(Color.FromArgb(alpha, color), w))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, rect, 146f, 248f);
                }
            }

            // Core ridge
            float coreRx = size * 0.052f;
            float coreRy = size * 0.070f;
            var core = new RectangleF(cx - coreRx, cy + size * 0.11f - coreRy, coreRx * 2f, coreRy * 2f);
            using (var corePen = new Pen(color, w))
            {
                corePen.StartCap = LineCap.Round;
                corePen.EndCap = LineCap.Round;
                g.DrawArc(corePen, core, 195f, 150f);
            }

            g.SmoothingMode = oldMode;
        }
    }

    internal sealed class PillButton : Button
    {
        private bool _hover;
        private bool _pressed;

        public Color FillColor { get; set; }
        public Color HoverColor { get; set; }
        public Color BorderColor { get; set; }
        public Color TextColor { get; set; }
        public Color CanvasColor { get; set; }
        public int CornerRadius { get; set; }

        public PillButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            ForeColor = UiTheme.TextPrimary;
            Font = UiTheme.Font(10.5f, FontStyle.Regular);
            Cursor = Cursors.Hand;
            TabStop = false;
            FillColor = UiTheme.Surface;
            HoverColor = Color.FromArgb(26, 49, 86);
            BorderColor = UiTheme.SurfaceBorder;
            TextColor = UiTheme.TextPrimary;
            CanvasColor = UiTheme.DeepNavy;
            CornerRadius = 18;
            Size = new Size(180, 40);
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(CanvasColor);

            var rect = new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 1.5f);
            Color fill = _pressed ? BorderColor : (_hover ? HoverColor : FillColor);
            if (!Enabled)
            {
                fill = Color.FromArgb(130, FillColor);
            }

            using (GraphicsPath path = UiTheme.RoundedRect(rect, CornerRadius))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(Enabled ? BorderColor : Color.FromArgb(80, BorderColor), 1.4f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            Color textColor = Enabled ? TextColor : Color.FromArgb(120, TextColor);
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                Rectangle.Round(rect),
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class FingerprintPanel : Control
    {
        private Color _tone = UiTheme.Accent;

        public Color Tone
        {
            get { return _tone; }
            set
            {
                _tone = value;
                Invalidate();
            }
        }

        public FingerprintPanel()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            BackColor = Color.Transparent;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor.A == 255 ? BackColor : UiTheme.DeepNavy);
            float size = Math.Min(Width, Height) * 0.86f;
            float pen = Math.Max(2.2f, size * 0.032f);
            var bounds = new RectangleF((Width - size) / 2f, (Height - size) / 2f, size, size);
            UiTheme.DrawFingerprint(g, bounds, _tone, pen);
        }
    }
}
