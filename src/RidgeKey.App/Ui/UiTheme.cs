using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RidgeKey.App
{
    /// <summary>Status of a scan, shared by the lock screen and the dialogs.</summary>
    internal enum StatusTone
    {
        Normal,
        Warning,
        Error,
        Success,
        Muted
    }

    /// <summary>
    /// macOS-style theme: soft grey window, white grouped panels, hairline separators, one accent
    /// colour (RidgeKey cyan, darkened in light mode so it reads on white). Follows the Windows
    /// app light/dark setting; the brand mark stays cyan on navy in both.
    /// </summary>
    internal static class UiTheme
    {
        private static Palette _palette;
        private static float _scale;
        private static string _textFamily;
        private static string _textSemibold;
        private static string _displayFamily;
        private static string _displaySemibold;

        static UiTheme()
        {
            Refresh();
            try
            {
                SystemEvents.UserPreferenceChanged += delegate(object sender, UserPreferenceChangedEventArgs e)
                {
                    if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
                    {
                        Refresh();
                    }
                };
            }
            catch
            {
                // No message loop for system events (tests); the palette stays as read at start-up.
            }
        }

        /// <summary>Re-reads light/dark mode. Windows opened afterwards use the new palette.</summary>
        public static void Refresh()
        {
            _palette = ReadIsLightMode() ? Palette.Light() : Palette.Dark();
        }

        public static bool IsLight
        {
            get { return _palette.IsLight; }
        }

        // ---- Colours -------------------------------------------------------------------------

        /// <summary>Window background.</summary>
        public static Color Ground { get { return _palette.Window; } }

        /// <summary>Title bar background.</summary>
        public static Color TitleBar { get { return _palette.TitleBar; } }

        /// <summary>Grouped panel (inset list) background.</summary>
        public static Color Panel { get { return _palette.Group; } }

        /// <summary>Hover/pressed tint on panels and menu items.</summary>
        public static Color PanelHover { get { return _palette.Hover; } }

        /// <summary>Separators between rows.</summary>
        public static Color Hairline { get { return _palette.Separator; } }

        /// <summary>Control borders.</summary>
        public static Color HairlineStrong { get { return _palette.ControlBorder; } }

        /// <summary>Button and field face.</summary>
        public static Color ControlFace { get { return _palette.ControlFace; } }

        public static Color TextPrimary { get { return _palette.Label; } }
        public static Color TextMuted { get { return _palette.Secondary; } }
        public static Color TextFaint { get { return _palette.Tertiary; } }

        public static Color Accent { get { return _palette.Accent; } }
        public static Color AccentPressed { get { return _palette.AccentPressed; } }
        public static Color OnAccent { get { return _palette.OnAccent; } }

        public static Color Warning { get { return _palette.Orange; } }
        public static Color Danger { get { return _palette.Red; } }
        public static Color Success { get { return _palette.Green; } }
        public static Color DangerText { get { return _palette.Red; } }

        public static Color ToggleOff { get { return _palette.ToggleOff; } }

        /// <summary>Outline of a switch that is off; 3:1 against the panel so the control is visible.</summary>
        public static Color ToggleEdge { get { return _palette.ToggleEdge; } }

        /// <summary>Brand cyan of the app icon; never changes with the theme.</summary>
        public static readonly Color BrandCyan = Color.FromArgb(34, 211, 238);

        /// <summary>Navy of the app icon tile.</summary>
        public static readonly Color LogoTile = Color.FromArgb(11, 27, 51);

        /// <summary>Lock-screen colours (always on the dark wallpaper).</summary>
        public static readonly Color LockRed = Color.FromArgb(255, 107, 110);
        public static readonly Color LockGreen = Color.FromArgb(61, 220, 132);
        public static readonly Color LockAmber = Color.FromArgb(255, 189, 68);

        /// <summary>A colour at a given opacity.</summary>
        public static Color Alpha(Color c, float opacity)
        {
            return Color.FromArgb((int)Math.Round(Math.Max(0f, Math.Min(1f, opacity)) * 255f), c.R, c.G, c.B);
        }

        /// <summary>Mixes two colours; t = 0 gives a, t = 1 gives b.</summary>
        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        /// <summary>The colour that signals a tone in a dialog.</summary>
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
                    return TextMuted;
                default:
                    return Accent;
            }
        }

        /// <summary>Maps a status colour (Warning, Danger, Success, TextMuted, other) to a tone.</summary>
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

        // ---- Scale and type ------------------------------------------------------------------

        /// <summary>Device-pixel scale for 96-dpi layout values.</summary>
        public static float Scale
        {
            get
            {
                if (_scale <= 0f)
                {
                    try
                    {
                        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                        {
                            _scale = Math.Max(1f, g.DpiX / 96f);
                        }
                    }
                    catch
                    {
                        _scale = 1f;
                    }
                }

                return _scale;
            }
        }

        /// <summary>Scales a 96-dpi length to device pixels.</summary>
        public static int Px(float value)
        {
            return (int)Math.Round(value * Scale);
        }

        /// <summary>Text face at a pixel size (96-dpi), regular or semibold.</summary>
        public static Font Text(float px, bool semibold = false)
        {
            ResolveFamilies();
            return new Font(semibold ? _textSemibold : _textFamily, px * Scale, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        /// <summary>Bold text face for headings.</summary>
        public static Font Heading(float px)
        {
            ResolveFamilies();
            return new Font(_displayFamily, px * Scale, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        /// <summary>Display face at an absolute pixel size (the lock screen scales by itself).</summary>
        public static Font Display(float absolutePx, bool semibold)
        {
            ResolveFamilies();
            return new Font(semibold ? _displaySemibold : _displayFamily, absolutePx, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        /// <summary>Text face at an absolute pixel size.</summary>
        public static Font TextAbsolute(float absolutePx, bool semibold)
        {
            ResolveFamilies();
            return new Font(semibold ? _textSemibold : _textFamily, absolutePx, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        private static void ResolveFamilies()
        {
            if (_textFamily != null)
            {
                return;
            }

            bool variable = false;
            try
            {
                using (var fonts = new InstalledFontCollection())
                {
                    foreach (FontFamily family in fonts.Families)
                    {
                        if (family.Name == "Segoe UI Variable Text")
                        {
                            variable = true;
                            break;
                        }
                    }
                }
            }
            catch
            {
                variable = false;
            }

            if (variable)
            {
                // GDI truncates family names to 31 characters; these are the names Windows 11 registers.
                _textFamily = "Segoe UI Variable Text";
                _textSemibold = "Segoe UI Variable Text Semibold";
                _displayFamily = "Segoe UI Variable Display";
                _displaySemibold = "Segoe UI Variable Display Semib";
            }
            else
            {
                _textFamily = "Segoe UI";
                _textSemibold = "Segoe UI Semibold";
                _displayFamily = "Segoe UI";
                _displaySemibold = "Segoe UI Semibold";
            }
        }

        // ---- Geometry ------------------------------------------------------------------------

        public const float CornerRadius = 7f;

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            if (d <= 0.5f || bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            d = Math.Min(d, Math.Min(bounds.Width, bounds.Height));
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Soft drop shadow under a rounded shape (a few stacked translucent passes).</summary>
        public static void DrawSoftShadow(Graphics g, RectangleF rect, float radius, float offsetY, float spread, int alpha)
        {
            int steps = 4;
            for (int i = steps; i >= 1; i--)
            {
                float grow = spread * i / steps;
                var r = new RectangleF(rect.X - grow, rect.Y - grow + offsetY, rect.Width + grow * 2f, rect.Height + grow * 2f);
                using (GraphicsPath p = RoundedRect(r, radius + grow))
                using (var b = new SolidBrush(Color.FromArgb(Math.Max(1, alpha / (i + 1)), 0, 0, 0)))
                {
                    g.FillPath(b, p);
                }
            }
        }

        // ---- Marks and glyphs ------------------------------------------------------------------

        /// <summary>
        /// Draws the RidgeKey fingerprint mark: domed ridges around a short core, optically centred
        /// in <paramref name="bounds"/>. Small sizes get fewer ridges so the gaps stay open.
        /// </summary>
        public static void DrawFingerprint(Graphics g, RectangleF bounds, Color color, float penWidth)
        {
            float size = Math.Min(bounds.Width, bounds.Height);
            if (size <= 4f)
            {
                return;
            }

            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            const float startAngle = 146f;
            const float sweepAngle = 248f;
            float w = Math.Max(1.2f, penWidth);

            // The dome spans from -ry to +0.56 ry around its centre, so the centre sits below the middle.
            float outerRy = (size - w) / 1.56f;
            float outerRx = outerRy * 0.863f;
            float innerRx = outerRx * 0.30f;
            float cx = bounds.X + bounds.Width / 2f;
            float cy = bounds.Y + bounds.Height / 2f + outerRy * 0.22f;

            int ridges = Math.Max(3, Math.Min(5, 1 + (int)((outerRx - innerRx) / (w * 1.9f))));
            using (var pen = new Pen(color, w))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                for (int i = 0; i < ridges; i++)
                {
                    float t = i / (float)(ridges - 1);
                    float rx = outerRx + (innerRx - outerRx) * t;
                    float ry = rx / 0.863f;
                    float y = cy + outerRy * 0.16f * t;
                    g.DrawArc(pen, cx - rx, y - ry, rx * 2f, ry * 2f, startAngle, sweepAngle);
                }

                float coreY = cy + outerRy * 0.16f;
                g.DrawLine(pen, cx, coreY, cx, coreY + outerRy * 0.2f);
            }

            g.SmoothingMode = oldMode;
        }

        /// <summary>The app icon: cyan fingerprint on a navy rounded square with a soft shadow.</summary>
        public static void DrawAppIcon(Graphics g, RectangleF bounds, bool shadow = true)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float radius = bounds.Width * 0.225f;
            if (shadow)
            {
                DrawSoftShadow(g, bounds, radius, bounds.Width * 0.03f, bounds.Width * 0.06f, 70);
            }

            using (GraphicsPath path = RoundedRect(bounds, radius))
            using (var fill = new LinearGradientBrush(bounds, Color.FromArgb(22, 48, 90), LogoTile, LinearGradientMode.Vertical))
            {
                g.FillPath(fill, path);
            }

            float inset = bounds.Width * 0.22f;
            DrawFingerprint(g, RectangleF.Inflate(bounds, -inset, -inset), BrandCyan, Math.Max(1.2f, bounds.Width * 0.04f));
            g.SmoothingMode = oldMode;
        }

        /// <summary>Kept for callers that draw the brand tile without a shadow.</summary>
        public static void DrawLogoTile(Graphics g, RectangleF bounds)
        {
            DrawAppIcon(g, bounds, false);
        }

        /// <summary>A tick drawn up to <paramref name="progress"/> (0..1) of its length.</summary>
        public static void DrawCheck(Graphics g, RectangleF box, Color color, float width, float progress = 1f)
        {
            var a = new PointF(box.X + box.Width * 0.25f, box.Y + box.Height * 0.52f);
            var b = new PointF(box.X + box.Width * 0.43f, box.Y + box.Height * 0.70f);
            var c = new PointF(box.X + box.Width * 0.77f, box.Y + box.Height * 0.33f);
            float l1 = Distance(a, b);
            float l2 = Distance(b, c);
            float drawn = (l1 + l2) * Math.Max(0f, Math.Min(1f, progress));
            if (drawn <= 0.01f)
            {
                return;
            }

            using (var pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (drawn <= l1)
                {
                    g.DrawLine(pen, a, Lerp(a, b, drawn / l1));
                }
                else
                {
                    g.DrawLines(pen, new[] { a, b, Lerp(b, c, (drawn - l1) / l2) });
                }
            }
        }

        public static void DrawCross(Graphics g, RectangleF box, Color color, float width)
        {
            float x = box.Width * 0.3f;
            float cx = box.X + box.Width / 2f;
            float cy = box.Y + box.Height / 2f;
            using (var pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - x, cy - x, cx + x, cy + x);
                g.DrawLine(pen, cx + x, cy - x, cx - x, cy + x);
            }
        }

        public static void DrawExclamation(Graphics g, RectangleF box, Color color, float width)
        {
            float cx = box.X + box.Width / 2f;
            using (var pen = new Pen(color, width))
            using (var brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx, box.Y + box.Height * 0.22f, cx, box.Y + box.Height * 0.58f);
                float d = width * 1.1f;
                g.FillEllipse(brush, cx - d / 2f, box.Y + box.Height * 0.74f - d / 2f, d, d);
            }
        }

        /// <summary>A filled circle carrying the symbol for a tone (tick, cross, !, dot).</summary>
        public static void DrawToneBadge(Graphics g, RectangleF box, StatusTone tone, Color color)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(color))
            {
                g.FillEllipse(fill, box);
            }

            float w = Math.Max(1.4f, box.Width * 0.13f);
            switch (tone)
            {
                case StatusTone.Success:
                    DrawCheck(g, box, Color.White, w);
                    break;
                case StatusTone.Error:
                    DrawCross(g, RectangleF.Inflate(box, -box.Width * 0.06f, -box.Height * 0.06f), Color.White, w);
                    break;
                case StatusTone.Warning:
                    DrawExclamation(g, box, Color.White, w);
                    break;
                default:
                    float d = box.Width * 0.34f;
                    using (var dot = new SolidBrush(Color.White))
                    {
                        g.FillEllipse(dot, box.X + (box.Width - d) / 2f, box.Y + (box.Height - d) / 2f, d, d);
                    }

                    break;
            }

            g.SmoothingMode = oldMode;
        }

        private static float Distance(PointF a, PointF b)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static PointF Lerp(PointF a, PointF b, float t)
        {
            return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }

        // ---- Windows -----------------------------------------------------------------------------

        /// <summary>Shared defaults for RidgeKey dialogs.</summary>
        public static void StyleDialog(Form form)
        {
            form.BackColor = Ground;
            form.ForeColor = TextPrimary;
            form.Font = Text(13f);
            form.AutoScaleMode = AutoScaleMode.None;
        }

        /// <summary>Asks Windows 11 for rounded corners and a themed border; no effect elsewhere.</summary>
        public static void ApplyWindowCorners(Form form)
        {
            if (form == null || !form.IsHandleCreated)
            {
                return;
            }

            try
            {
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(form.Handle, 33, ref round, sizeof(int));
                int border = ColorTranslator.ToWin32(IsLight ? Color.FromArgb(200, 200, 205) : Color.FromArgb(70, 70, 74));
                DwmSetWindowAttribute(form.Handle, 34, ref border, sizeof(int));
                int dark = IsLight ? 0 : 1;
                DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
            }
            catch
            {
                // Older Windows: square corners.
            }
        }

        /// <summary>Gives a scrolling control scrollbars that match the light/dark palette.</summary>
        public static void ApplyScrollTheme(Control control)
        {
            try
            {
                SetWindowTheme(control.Handle, IsLight ? "Explorer" : "DarkMode_Explorer", null);
            }
            catch
            {
                // Older Windows: standard scrollbars.
            }
        }

        /// <summary>Rectangle from 96-dpi layout values, in device pixels.</summary>
        public static Rectangle Box(int x, int y, int width, int height)
        {
            return new Rectangle(Px(x), Px(y), Px(width), Px(height));
        }

        /// <summary>Transparent label laid out in 96-dpi units.</summary>
        public static Label MakeLabel(string text, Font font, Color color, int x, int y, int width, int height, ContentAlignment align = ContentAlignment.TopLeft)
        {
            return new PlainLabel
            {
                Text = text,
                Font = font,
                ForeColor = color,
                BackColor = Color.Transparent,
                AutoSize = false,
                UseMnemonic = false,
                TextAlign = align,
                Bounds = Box(x, y, width, height)
            };
        }

        /// <summary>A separator line.</summary>
        public static Control Rule(int x, int y, int width)
        {
            return new Panel
            {
                Bounds = new Rectangle(Px(x), Px(y), Px(width), 1),
                BackColor = Hairline,
                TabStop = false
            };
        }

        private static bool ReadIsLightMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    if (value is int)
                    {
                        return (int)value != 0;
                    }
                }
            }
            catch
            {
                // Default to light.
            }

            return true;
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private sealed class Palette
        {
            public bool IsLight;
            public Color Window;
            public Color TitleBar;
            public Color Group;
            public Color Hover;
            public Color Separator;
            public Color ControlBorder;
            public Color ControlFace;
            public Color Label;
            public Color Secondary;
            public Color Tertiary;
            public Color Accent;
            public Color AccentPressed;
            public Color OnAccent;
            public Color Red;
            public Color Green;
            public Color Orange;
            public Color ToggleOff;
            public Color ToggleEdge;

            public static Palette Light()
            {
                return new Palette
                {
                    IsLight = true,
                    Window = Color.FromArgb(245, 245, 247),
                    TitleBar = Color.FromArgb(236, 236, 238),
                    Group = Color.FromArgb(255, 255, 255),
                    Hover = Color.FromArgb(232, 232, 236),
                    Separator = Color.FromArgb(227, 227, 230),
                    ControlBorder = Color.FromArgb(200, 200, 206),
                    ControlFace = Color.FromArgb(255, 255, 255),
                    Label = Color.FromArgb(29, 29, 31),
                    Secondary = Color.FromArgb(110, 110, 115),
                    Tertiary = Color.FromArgb(116, 116, 121),
                    Accent = Color.FromArgb(0, 122, 178),
                    AccentPressed = Color.FromArgb(0, 100, 148),
                    OnAccent = Color.White,
                    Red = Color.FromArgb(215, 45, 49),
                    Green = Color.FromArgb(30, 140, 77),
                    Orange = Color.FromArgb(168, 96, 0),
                    ToggleOff = Color.FromArgb(222, 222, 226),
                    ToggleEdge = Color.FromArgb(142, 142, 147)
                };
            }

            public static Palette Dark()
            {
                return new Palette
                {
                    IsLight = false,
                    Window = Color.FromArgb(30, 30, 32),
                    TitleBar = Color.FromArgb(42, 42, 45),
                    Group = Color.FromArgb(44, 44, 46),
                    Hover = Color.FromArgb(58, 58, 61),
                    Separator = Color.FromArgb(58, 58, 61),
                    ControlBorder = Color.FromArgb(80, 80, 84),
                    ControlFace = Color.FromArgb(62, 62, 65),
                    Label = Color.FromArgb(245, 245, 247),
                    Secondary = Color.FromArgb(161, 161, 166),
                    Tertiary = Color.FromArgb(140, 140, 146),
                    Accent = Color.FromArgb(44, 196, 232),
                    AccentPressed = Color.FromArgb(30, 160, 196),
                    OnAccent = Color.FromArgb(8, 22, 38),
                    Red = Color.FromArgb(255, 92, 95),
                    Green = Color.FromArgb(50, 209, 122),
                    Orange = Color.FromArgb(255, 167, 51),
                    ToggleOff = Color.FromArgb(72, 72, 74),
                    ToggleEdge = Color.FromArgb(128, 128, 134)
                };
            }
        }
    }
}
