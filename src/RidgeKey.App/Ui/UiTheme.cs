using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RidgeKey.App
{
    /// <summary>
    /// Status aspects, named after railway signal aspects: proceed (normal), caution, stop, clear.
    /// </summary>
    internal enum StatusTone
    {
        Normal,
        Warning,
        Error,
        Success,
        Muted
    }

    /// <summary>
    /// "Station Enamel" theme: graphite enamel ground, off-white enamel sign bands, 1 px hairlines,
    /// signal-lamp state colours. Cyan is reserved for the RidgeKey emblem and the one primary action.
    /// </summary>
    internal static class UiTheme
    {
        // Ground and structure.
        public static readonly Color Ground = Color.FromArgb(21, 23, 26);
        public static readonly Color Panel = Color.FromArgb(30, 33, 37);
        public static readonly Color PanelHover = Color.FromArgb(40, 44, 49);
        public static readonly Color Hairline = Color.FromArgb(46, 51, 56);
        public static readonly Color HairlineStrong = Color.FromArgb(74, 81, 88);

        // Enamel and text.
        public static readonly Color Enamel = Color.FromArgb(242, 241, 236);
        public static readonly Color Ink = Color.FromArgb(21, 23, 26);
        public static readonly Color TextPrimary = Color.FromArgb(242, 241, 236);
        public static readonly Color TextMuted = Color.FromArgb(155, 161, 168);
        public static readonly Color TextFaint = Color.FromArgb(124, 131, 138);

        // Brand (emblem + primary action only).
        public static readonly Color Accent = Color.FromArgb(34, 211, 238);
        public static readonly Color AccentHover = Color.FromArgb(103, 232, 249);
        public static readonly Color LogoTile = Color.FromArgb(11, 27, 51);

        // Signal aspects.
        public static readonly Color Warning = Color.FromArgb(245, 179, 1);
        public static readonly Color Danger = Color.FromArgb(229, 72, 77);
        public static readonly Color Success = Color.FromArgb(47, 179, 107);
        public static readonly Color DangerText = Color.FromArgb(255, 138, 140);

        public const float CornerRadius = 4f;

        private static readonly Regex CounterPattern = new Regex(@"\s*\((\d+\s*/\s*\d+)\)\s*$", RegexOptions.Compiled);

        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font("Segoe UI", size, style, GraphicsUnit.Point);
        }

        public static Font Semibold(float size)
        {
            return new Font("Segoe UI Semibold", size, FontStyle.Regular, GraphicsUnit.Point);
        }

        /// <summary>Lamp colour for an aspect.</summary>
        public static Color LampColor(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Warning:
                    return Warning;
                case StatusTone.Error:
                    return Danger;
                case StatusTone.Success:
                    return Success;
                case StatusTone.Muted:
                    return HairlineStrong;
                default:
                    return Accent;
            }
        }

        /// <summary>Maps the legacy "status text colour" convention onto an aspect.</summary>
        public static StatusTone ToneFromColor(Color color)
        {
            int argb = color.ToArgb();
            if (argb == Warning.ToArgb())
            {
                return StatusTone.Warning;
            }

            if (argb == Danger.ToArgb())
            {
                return StatusTone.Error;
            }

            if (argb == Success.ToArgb())
            {
                return StatusTone.Success;
            }

            if (argb == TextMuted.ToArgb())
            {
                return StatusTone.Muted;
            }

            return StatusTone.Normal;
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

        /// <summary>Draws the RidgeKey fingerprint emblem (crisp strokes, no glow).</summary>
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

        /// <summary>The app icon as drawn mark: cyan fingerprint on the deep-navy rounded tile.</summary>
        public static void DrawLogoTile(Graphics g, RectangleF bounds)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedRect(bounds, bounds.Width * 0.22f))
            using (var fill = new SolidBrush(LogoTile))
            {
                g.FillPath(fill, path);
            }

            float inset = bounds.Width * 0.12f;
            var inner = RectangleF.Inflate(bounds, -inset, -inset);
            DrawFingerprint(g, inner, Accent, Math.Max(1.3f, bounds.Width * 0.065f));
            g.SmoothingMode = oldMode;
        }

        /// <summary>
        /// The emblem inside its lamp ring: a hairline outer circle and a 2 px ring in the aspect colour.
        /// </summary>
        public static void DrawEmblemRing(Graphics g, RectangleF bounds, Color tone, float scale)
        {
            float size = Math.Min(bounds.Width, bounds.Height);
            float cx = bounds.X + bounds.Width / 2f;
            float cy = bounds.Y + bounds.Height / 2f;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float outer = size / 2f - 1f;
            using (var hair = new Pen(HairlineStrong, Math.Max(1f, scale)))
            {
                g.DrawEllipse(hair, cx - outer, cy - outer, outer * 2f, outer * 2f);
            }

            float ring = outer - size * 0.07f;
            using (var ringPen = new Pen(tone, Math.Max(1.5f, 2.2f * scale)))
            {
                g.DrawEllipse(ringPen, cx - ring, cy - ring, ring * 2f, ring * 2f);
            }

            float fp = size * 0.56f;
            DrawFingerprint(g, new RectangleF(cx - fp / 2f, cy - fp / 2f, fp, fp), tone, Math.Max(2f, size * 0.025f));
            g.SmoothingMode = oldMode;
        }

        /// <summary>A signal lamp: dark housing with the aspect light inside.</summary>
        public static void DrawLamp(Graphics g, PointF center, float diameter, Color light)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float r = diameter / 2f;
            using (var housing = new SolidBrush(Ink))
            {
                g.FillEllipse(housing, center.X - r, center.Y - r, diameter, diameter);
            }

            float lr = r * 0.62f;
            using (var lamp = new SolidBrush(light))
            {
                g.FillEllipse(lamp, center.X - lr, center.Y - lr, lr * 2f, lr * 2f);
            }

            g.SmoothingMode = oldMode;
        }

        /// <summary>
        /// The signature status sign: an enamel band whose ground is the aspect (off-white when
        /// normal), a signal lamp, the message (first line semibold), and a trailing "n/N" counter cell
        /// when the message ends with one.
        /// </summary>
        public static void DrawStatusBand(Graphics g, RectangleF rect, string text, StatusTone tone, Font titleFont, Font bodyFont, float scale, string fallbackCounter = null)
        {
            text = text ?? string.Empty;
            Color ground;
            Color ink = Ink;
            switch (tone)
            {
                case StatusTone.Warning:
                    ground = Warning;
                    break;
                case StatusTone.Error:
                    ground = Danger;
                    break;
                case StatusTone.Success:
                    ground = Success;
                    break;
                case StatusTone.Muted:
                    ground = Panel;
                    ink = TextMuted;
                    break;
                default:
                    ground = Enamel;
                    break;
            }

            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedRect(rect, CornerRadius * scale))
            using (var fill = new SolidBrush(ground))
            {
                g.FillPath(fill, path);
                if (tone == StatusTone.Muted)
                {
                    using (var pen = new Pen(Hairline, 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            float pad = 22f * scale;
            float plate = Math.Min(rect.Height - 16f * scale, 44f * scale);
            float plateX = rect.X + (rect.Height - plate) / 2f;
            DrawPictogramPlate(g, new RectangleF(plateX, rect.Y + (rect.Height - plate) / 2f, plate, plate), tone, scale);
            float lampD = plate;
            pad = plateX - rect.X;

            string counter = null;
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            string first = lines[0];
            Match match = CounterPattern.Match(first);
            if (match.Success)
            {
                counter = match.Groups[1].Value.Replace(" ", string.Empty);
                first = first.Substring(0, match.Index);
            }
            else if (!string.IsNullOrEmpty(fallbackCounter))
            {
                counter = fallbackCounter;
            }

            float textLeft = rect.X + pad + lampD + 16f * scale;
            float textRight = rect.Right - pad;
            if (counter != null)
            {
                Size cs = TextRenderer.MeasureText(g, counter, titleFont, Size.Empty, TextFormatFlags.NoPadding);
                float cellW = cs.Width + 24f * scale;
                float cellX = rect.Right - pad - cellW;
                using (var sep = new Pen(Color.FromArgb(70, ink), 1f))
                {
                    g.DrawLine(sep, cellX, rect.Y + rect.Height * 0.24f, cellX, rect.Bottom - rect.Height * 0.24f);
                }

                TextRenderer.DrawText(
                    g,
                    counter,
                    titleFont,
                    Rectangle.Round(new RectangleF(cellX, rect.Y, cellW + pad * 0.4f, rect.Height)),
                    ink,
                    ground,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                textRight = cellX - 14f * scale;
            }

            var textRect = new RectangleF(textLeft, rect.Y, Math.Max(10f, textRight - textLeft), rect.Height);
            if (lines.Length == 1)
            {
                // Long copy wraps inside the band rather than widening it, breaking after the dash
                // so each clause keeps its own line.
                first = BreakAtDash(g, first, titleFont, textRect.Width);
                Size need = TextRenderer.MeasureText(g, first, titleFont, new Size((int)textRect.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                float top = rect.Y + Math.Max(0f, (rect.Height - need.Height) / 2f);
                TextRenderer.DrawText(
                    g,
                    first,
                    titleFont,
                    Rectangle.Round(new RectangleF(textLeft, top, textRect.Width, Math.Min(rect.Height, need.Height + 2f))),
                    ink,
                    ground,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            }
            else
            {
                string rest = string.Join(" ", lines, 1, lines.Length - 1);
                Size h1 = TextRenderer.MeasureText(g, "Ag", titleFont, Size.Empty, TextFormatFlags.NoPadding);
                int restWidth = (int)textRect.Width;
                Size h2 = TextRenderer.MeasureText(g, rest, bodyFont, new Size(restWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                float gap = 3f * scale;
                float total = h1.Height + gap + h2.Height;
                float top = rect.Y + (rect.Height - total) / 2f;
                TextRenderer.DrawText(
                    g,
                    first,
                    titleFont,
                    Rectangle.Round(new RectangleF(textLeft, top, textRect.Width, h1.Height)),
                    ink,
                    ground,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                TextRenderer.DrawText(
                    g,
                    rest,
                    bodyFont,
                    Rectangle.Round(new RectangleF(textLeft, top + h1.Height + gap, textRect.Width, h2.Height + 2f)),
                    ink,
                    ground,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak);
            }

            g.SmoothingMode = oldMode;
        }

        /// <summary>Height of the single-line band message when wrapped at the band's text width.</summary>
        public static float MeasureStatusTextHeight(Graphics g, string text, Font titleFont, float bandWidth, float bandHeight, float scale, bool hasCounter)
        {
            string first = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n')[0];
            Match match = CounterPattern.Match(first);
            float counterW = 0f;
            if (match.Success || hasCounter)
            {
                string c = match.Success ? match.Groups[1].Value : "0/0";
                if (match.Success)
                {
                    first = first.Substring(0, match.Index);
                }

                counterW = TextRenderer.MeasureText(g, c, titleFont, Size.Empty, TextFormatFlags.NoPadding).Width + 24f * scale + 14f * scale;
            }

            float plate = Math.Min(bandHeight - 16f * scale, 44f * scale);
            float pad = (bandHeight - plate) / 2f;
            float textW = bandWidth - pad - plate - 16f * scale - pad - counterW;
            first = BreakAtDash(g, first, titleFont, Math.Max(10f, textW));
            return TextRenderer.MeasureText(g, first, titleFont, new Size((int)Math.Max(10f, textW), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
        }

        private static string BreakAtDash(Graphics g, string text, Font font, float width)
        {
            int dash = text.IndexOf(" — ", StringComparison.Ordinal);
            if (dash < 0)
            {
                return text;
            }

            Size one = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            if (one.Width <= width)
            {
                return text;
            }

            return text.Substring(0, dash) + " —\r\n" + text.Substring(dash + 3);
        }

        /// <summary>Width the band needs to show its first line without truncation.</summary>
        public static float MeasureStatusBand(Graphics g, string text, Font titleFont, float height, float scale)
        {
            string first = (text ?? string.Empty).Replace("\r\n", "\n").Split('\n')[0];
            float extra = 0f;
            Match match = CounterPattern.Match(first);
            if (match.Success)
            {
                Size cs = TextRenderer.MeasureText(g, match.Groups[1].Value, titleFont, Size.Empty, TextFormatFlags.NoPadding);
                extra = cs.Width + 24f * scale + 14f * scale;
                first = first.Substring(0, match.Index);
            }

            Size ts = TextRenderer.MeasureText(g, first, titleFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            float plate = Math.Min(height - 16f * scale, 44f * scale);
            float pad = (height - plate) / 2f;
            return pad + plate + 16f * scale + ts.Width + extra + pad + 8f * scale;
        }

        /// <summary>
        /// Wayfinding pictogram inset: a dark plate carrying a drawn symbol for the aspect, so the
        /// state reads without colour: fingerprint (proceed), ! (caution), x (stop), tick (clear), dots (idle).
        /// </summary>
        public static void DrawPictogramPlate(Graphics g, RectangleF plate, StatusTone tone, float scale)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedRect(plate, CornerRadius * scale))
            using (var fill = new SolidBrush(tone == StatusTone.Muted ? Hairline : Ink))
            {
                g.FillPath(fill, path);
            }

            float cx = plate.X + plate.Width / 2f;
            float cy = plate.Y + plate.Height / 2f;
            float u = plate.Width;
            Color light = tone == StatusTone.Normal ? Accent : (tone == StatusTone.Muted ? TextMuted : LampColor(tone));
            using (var pen = new Pen(light, Math.Max(2f, u * 0.09f)))
            using (var brush = new SolidBrush(light))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (tone)
                {
                    case StatusTone.Warning:
                        g.DrawLine(pen, cx, cy - u * 0.24f, cx, cy + u * 0.06f);
                        float d = u * 0.11f;
                        g.FillEllipse(brush, cx - d / 2f, cy + u * 0.18f, d, d);
                        break;
                    case StatusTone.Error:
                        float x = u * 0.2f;
                        g.DrawLine(pen, cx - x, cy - x, cx + x, cy + x);
                        g.DrawLine(pen, cx + x, cy - x, cx - x, cy + x);
                        break;
                    case StatusTone.Success:
                        g.DrawLines(pen, new[]
                        {
                            new PointF(cx - u * 0.22f, cy + u * 0.01f),
                            new PointF(cx - u * 0.06f, cy + u * 0.17f),
                            new PointF(cx + u * 0.23f, cy - u * 0.16f)
                        });
                        break;
                    case StatusTone.Muted:
                        float dd = u * 0.09f;
                        for (int i = -1; i <= 1; i++)
                        {
                            g.FillEllipse(brush, cx + i * u * 0.2f - dd / 2f, cy - dd / 2f, dd, dd);
                        }

                        break;
                    default:
                        float fp = u * 0.78f;
                        DrawFingerprint(g, new RectangleF(cx - fp / 2f, cy - fp / 2f, fp, fp), light, Math.Max(1.4f, u * 0.055f));
                        break;
                }
            }

            g.SmoothingMode = oldMode;
        }

        /// <summary>Dark native title bar (Windows 10 2004+/11) and a graphite caption on Windows 11.</summary>
        public static void ApplyWindowChrome(Form form)
        {
            if (form == null || !form.IsHandleCreated)
            {
                return;
            }

            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(form.Handle, 19, ref on, sizeof(int));
                }

                int caption = ColorTranslator.ToWin32(Ground);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
                int border = ColorTranslator.ToWin32(Hairline);
                DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));
            }
            catch
            {
                // Older Windows: keep the default title bar.
            }
        }

        /// <summary>Shared setup for RidgeKey's modal dialogs.</summary>
        public static void StyleDialog(Form form)
        {
            form.BackColor = Ground;
            form.ForeColor = TextPrimary;
            form.Font = Font(9.75f);
            form.HandleCreated += delegate { ApplyWindowChrome(form); };
        }

        /// <summary>A horizontal 1 px hairline.</summary>
        public static Control Rule(int x, int y, int width)
        {
            return new Panel
            {
                Bounds = new Rectangle(x, y, width, 1),
                BackColor = Hairline,
                TabStop = false
            };
        }

        /// <summary>Applies a dark native control theme (Windows 10 1809+); older systems keep the default.</summary>
        public static void ApplyDarkControlTheme(Control control, string theme)
        {
            try
            {
                SetWindowTheme(control.Handle, theme, null);
            }
            catch
            {
                // Theme not available.
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }

    internal enum SignButtonKind
    {
        Secondary,
        Primary,
        Danger
    }

    /// <summary>A sign-plate button: 4 px corners, hairline or enamel outline, cyan only when primary.</summary>
    internal sealed class SignButton : Button
    {
        private bool _hover;
        private bool _pressed;
        private SignButtonKind _kind;

        public SignButtonKind Kind
        {
            get { return _kind; }
            set
            {
                _kind = value;
                Invalidate();
            }
        }

        public SignButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            ForeColor = UiTheme.TextPrimary;
            Font = UiTheme.Semibold(10f);
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(160, 38);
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
            Color canvas = Parent != null ? Parent.BackColor : UiTheme.Ground;
            g.Clear(canvas);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill;
            Color border;
            Color text;
            switch (_kind)
            {
                case SignButtonKind.Primary:
                    fill = _pressed ? Color.FromArgb(22, 170, 192) : (_hover ? UiTheme.AccentHover : UiTheme.Accent);
                    border = fill;
                    text = UiTheme.Ink;
                    break;
                case SignButtonKind.Danger:
                    fill = _pressed ? Color.FromArgb(70, 30, 34) : (_hover ? Color.FromArgb(52, 28, 31) : canvas);
                    border = Color.FromArgb(150, UiTheme.Danger);
                    text = UiTheme.DangerText;
                    break;
                default:
                    fill = _pressed ? UiTheme.Hairline : (_hover ? UiTheme.PanelHover : canvas);
                    border = _hover ? UiTheme.TextMuted : UiTheme.HairlineStrong;
                    text = UiTheme.TextPrimary;
                    break;
            }

            if (!Enabled)
            {
                fill = _kind == SignButtonKind.Primary ? UiTheme.Hairline : canvas;
                border = UiTheme.Hairline;
                text = UiTheme.TextFaint;
            }

            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            if (Focused && ShowFocusCues)
            {
                using (GraphicsPath ring = UiTheme.RoundedRect(rect, UiTheme.CornerRadius + 1f))
                using (var ringPen = new Pen(UiTheme.Accent, 2f))
                {
                    g.DrawPath(ringPen, ring);
                }

                rect.Inflate(-3f, -3f);
            }

            using (GraphicsPath path = UiTheme.RoundedRect(rect, UiTheme.CornerRadius))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                Rectangle.Round(rect),
                text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Checkbox drawn in the theme: hairline box, cyan fill with an ink tick when checked.</summary>
    internal sealed class SignCheckBox : CheckBox
    {
        public SignCheckBox()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color canvas = Parent != null ? Parent.BackColor : UiTheme.Ground;
            g.Clear(canvas);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int box = 16;
            var rect = new RectangleF(1.5f, (Height - box) / 2f, box, box);
            using (GraphicsPath path = UiTheme.RoundedRect(rect, 3f))
            {
                if (Checked)
                {
                    using (var fill = new SolidBrush(Enabled ? UiTheme.Accent : UiTheme.HairlineStrong))
                    {
                        g.FillPath(fill, path);
                    }

                    using (var tick = new Pen(UiTheme.Ink, 2f))
                    {
                        tick.StartCap = LineCap.Round;
                        tick.EndCap = LineCap.Round;
                        tick.LineJoin = LineJoin.Round;
                        g.DrawLines(tick, new[]
                        {
                            new PointF(rect.X + 3.5f, rect.Y + 8.5f),
                            new PointF(rect.X + 6.8f, rect.Y + 11.6f),
                            new PointF(rect.X + 12.5f, rect.Y + 4.8f)
                        });
                    }
                }
                else
                {
                    using (var pen = new Pen(UiTheme.TextMuted, 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            var textRect = new Rectangle(box + 12, 0, Width - box - 12, Height);
            TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? ForeColor : UiTheme.TextFaint, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            if (Focused && ShowFocusCues)
            {
                Size ts = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding);
                using (var focus = new Pen(UiTheme.Accent, 1f))
                {
                    g.DrawLine(focus, textRect.X, textRect.Y + (Height + ts.Height) / 2 + 1, textRect.X + ts.Width, textRect.Y + (Height + ts.Height) / 2 + 1);
                }
            }
        }
    }

    /// <summary>The emblem in its lamp ring; the ring and ridges take the current aspect colour.</summary>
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
                ControlStyles.ResizeRedraw,
                true);
            BackColor = UiTheme.Ground;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            float size = Math.Min(Width, Height) - 2f;
            var bounds = new RectangleF((Width - size) / 2f, (Height - size) / 2f, size, size);
            UiTheme.DrawEmblemRing(g, bounds, _tone, 1f);
        }
    }

    /// <summary>
    /// Status sign band for dialogs. Set <see cref="Control.Text"/> for the message and
    /// <see cref="Control.ForeColor"/> to a theme colour (Warning, Danger, Success, TextMuted,
    /// anything else = normal) to pick the aspect.
    /// </summary>
    internal sealed class StatusBand : Control
    {
        private Font _bodyFont;

        public StatusBand()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = UiTheme.Ground;
            Font = UiTheme.Semibold(11f);
            _bodyFont = UiTheme.Font(9.75f);
            TabStop = false;
            AccessibleRole = AccessibleRole.StaticText;
        }

        public StatusTone Tone
        {
            get { return UiTheme.ToneFromColor(ForeColor); }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            AccessibleName = Text;
            Invalidate();
        }

        protected override void OnForeColorChanged(EventArgs e)
        {
            base.OnForeColorChanged(e);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _bodyFont != null)
            {
                _bodyFont.Dispose();
                _bodyFont = null;
            }

            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            UiTheme.DrawStatusBand(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Text, Tone, Font, _bodyFont, 1f);
        }
    }

    /// <summary>Graphite tray menu with hairline separators.</summary>
    internal sealed class EnamelMenuRenderer : ToolStripProfessionalRenderer
    {
        public EnamelMenuRenderer()
            : base(new EnamelColors())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? UiTheme.TextPrimary : UiTheme.TextMuted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = UiTheme.TextMuted;
            base.OnRenderArrow(e);
        }

        private sealed class EnamelColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return UiTheme.Panel; } }
            public override Color ImageMarginGradientBegin { get { return UiTheme.Panel; } }
            public override Color ImageMarginGradientMiddle { get { return UiTheme.Panel; } }
            public override Color ImageMarginGradientEnd { get { return UiTheme.Panel; } }
            public override Color MenuBorder { get { return UiTheme.HairlineStrong; } }
            public override Color MenuItemBorder { get { return UiTheme.HairlineStrong; } }
            public override Color MenuItemSelected { get { return UiTheme.PanelHover; } }
            public override Color MenuItemSelectedGradientBegin { get { return UiTheme.PanelHover; } }
            public override Color MenuItemSelectedGradientEnd { get { return UiTheme.PanelHover; } }
            public override Color MenuItemPressedGradientBegin { get { return UiTheme.Hairline; } }
            public override Color MenuItemPressedGradientEnd { get { return UiTheme.Hairline; } }
            public override Color SeparatorDark { get { return UiTheme.Hairline; } }
            public override Color SeparatorLight { get { return UiTheme.Panel; } }
        }
    }
}
