using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RidgeKey.App
{
    internal enum SignButtonKind
    {
        /// <summary>White bezel button.</summary>
        Secondary,

        /// <summary>Accent-filled default button (one per window, Return key).</summary>
        Primary,

        /// <summary>Bezel button with a red label, for removing things.</summary>
        Danger
    }

    /// <summary>Base for owner-drawn controls that sit on transparent or coloured parents.</summary>
    internal abstract class MacControl : Control
    {
        protected MacControl()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            BackColor = Color.Transparent;
        }
    }

    /// <summary>
    /// Label drawn without the built-in side padding (which grows with the font), so headings,
    /// body text and panels share one left edge.
    /// </summary>
    internal sealed class PlainLabel : Label
    {
        public PlainLabel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = Color.Transparent;
            UseMnemonic = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis;
            bool centered = TextAlign == ContentAlignment.TopCenter || TextAlign == ContentAlignment.MiddleCenter;
            bool middle = TextAlign == ContentAlignment.MiddleCenter || TextAlign == ContentAlignment.MiddleLeft;
            Rectangle area = ClientRectangle;
            if (centered)
            {
                flags |= TextFormatFlags.HorizontalCenter;
            }

            if (middle)
            {
                // GDI only centres single lines, so centre the measured block instead.
                int height = TextRenderer.MeasureText(e.Graphics, Text, Font, area.Size, flags).Height;
                int top = Math.Max(0, (Height - height) / 2);
                area = new Rectangle(0, top, Width, Height - top);
            }

            TextRenderer.DrawText(e.Graphics, Text, Font, area, ForeColor, flags);
        }
    }

    /// <summary>
    /// macOS push button. The face is inset by the focus-ring margin so the keyboard focus ring
    /// (accent halo) fits inside the control's bounds.
    /// </summary>
    internal sealed class SignButton : Button
    {
        private bool _hover;
        private bool _pressed;
        private SignButtonKind _kind;

        public SignButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            // ButtonBase marks itself opaque, which skips the background and leaves stale pixels
            // around the rounded face.
            SetStyle(ControlStyles.Opaque, false);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            Font = UiTheme.Text(13f, true);
            Size = new Size(UiTheme.Px(96), UiTheme.Px(34));
            TabStop = true;
            UseVisualStyleBackColor = false;
        }

        public SignButtonKind Kind
        {
            get { return _kind; }
            set
            {
                _kind = value;
                Invalidate();
            }
        }

        /// <summary>Margin reserved around the face for the focus ring.</summary>
        public static int FocusPad
        {
            get { return UiTheme.Px(3); }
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pad = FocusPad;
            var face = new RectangleF(pad, pad, Width - pad * 2f - 1f, Height - pad * 2f - 1f);
            float radius = UiTheme.Px(6);

            Color fill;
            Color border;
            Color text;
            switch (_kind)
            {
                case SignButtonKind.Primary:
                    fill = _pressed ? UiTheme.AccentPressed : (_hover ? UiTheme.Mix(UiTheme.Accent, Color.White, 0.08f) : UiTheme.Accent);
                    border = Color.Transparent;
                    text = UiTheme.OnAccent;
                    break;
                case SignButtonKind.Danger:
                    fill = _pressed || _hover ? UiTheme.Mix(UiTheme.ControlFace, UiTheme.Danger, _pressed ? 0.14f : 0.07f) : UiTheme.ControlFace;
                    border = UiTheme.HairlineStrong;
                    text = UiTheme.DangerText;
                    break;
                default:
                    // Darker on press in light mode, lighter in dark mode, so the change shows in both.
                    fill = UiTheme.Mix(UiTheme.ControlFace, UiTheme.TextPrimary, _pressed ? 0.16f : (_hover ? 0.07f : 0f));
                    border = UiTheme.HairlineStrong;
                    text = UiTheme.TextPrimary;
                    break;
            }

            if (!Enabled)
            {
                // GDI text ignores alpha, so the dimmed colours are mixed rather than translucent.
                fill = UiTheme.Mix(UiTheme.Ground, fill, 0.45f);
                text = UiTheme.Mix(fill, _kind == SignButtonKind.Danger ? text : UiTheme.TextPrimary, 0.5f);
            }

            if (Focused && ShowFocusCues)
            {
                using (GraphicsPath ring = UiTheme.RoundedRect(RectangleF.Inflate(face, pad - 0.5f, pad - 0.5f), radius + pad))
                using (var ringBrush = new SolidBrush(UiTheme.Alpha(UiTheme.Accent, 0.45f)))
                {
                    g.FillPath(ringBrush, ring);
                }
            }
            else if (Enabled && UiTheme.IsLight)
            {
                using (GraphicsPath shadow = UiTheme.RoundedRect(new RectangleF(face.X, face.Y + 0.8f * UiTheme.Scale, face.Width, face.Height), radius))
                using (var sb = new SolidBrush(Color.FromArgb(22, 0, 0, 0)))
                {
                    g.FillPath(sb, shadow);
                }
            }

            using (GraphicsPath path = UiTheme.RoundedRect(face, radius))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (border != Color.Transparent)
                {
                    using (var pen = new Pen(UiTheme.Alpha(border, UiTheme.IsLight ? 0.75f : 0.9f), 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                Rectangle.Round(face),
                text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>macOS switch. Behaves as a check box (Space toggles; screen readers see a check box).</summary>
    internal sealed class MacToggle : CheckBox
    {
        private float _position;
        private Animation _anim;

        public MacToggle()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            // ButtonBase marks itself opaque, which skips the background and leaves stale pixels
            // around the rounded face.
            SetStyle(ControlStyles.Opaque, false);
            BackColor = Color.Transparent;
            AutoSize = false;
            Size = new Size(UiTheme.Px(44), UiTheme.Px(28));
            Cursor = Cursors.Hand;
            Text = string.Empty;
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            float from = _position;
            float to = Checked ? 1f : 0f;
            if (_anim != null)
            {
                _anim.Stop();
            }

            if (!IsHandleCreated)
            {
                _position = to;
                return;
            }

            _anim = Animator.Start(this, 180, t =>
            {
                _position = from + (to - from) * Ease.OutCubic(t);
                Invalidate();
            });
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _position = Checked ? 1f : 0f;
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pad = UiTheme.Px(3);
            float w = Width - pad * 2f;
            float h = Height - pad * 2f;
            var track = new RectangleF(pad, pad, w - 1f, h - 1f);

            if (Focused && ShowFocusCues)
            {
                using (GraphicsPath ring = UiTheme.RoundedRect(RectangleF.Inflate(track, pad - 0.5f, pad - 0.5f), (h + pad * 2f) / 2f))
                using (var rb = new SolidBrush(UiTheme.Alpha(UiTheme.Accent, 0.45f)))
                {
                    g.FillPath(rb, ring);
                }
            }

            Color fill = UiTheme.Mix(UiTheme.ToggleOff, UiTheme.Accent, _position);
            if (!Enabled)
            {
                fill = UiTheme.Alpha(fill, 0.45f);
            }

            using (GraphicsPath path = UiTheme.RoundedRect(track, track.Height / 2f))
            using (var b = new SolidBrush(fill))
            {
                g.FillPath(b, path);
                if (_position < 1f)
                {
                    using (var edge = new Pen(UiTheme.Alpha(UiTheme.ToggleEdge, (1f - _position) * (Enabled ? 1f : 0.45f)), 1f))
                    {
                        g.DrawPath(edge, path);
                    }
                }
            }

            float knobD = track.Height - UiTheme.Px(2) * 2f;
            float x0 = track.X + UiTheme.Px(2);
            float x1 = track.Right - UiTheme.Px(2) - knobD;
            float kx = x0 + (x1 - x0) * _position;
            float ky = track.Y + UiTheme.Px(2);
            using (var shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
            {
                g.FillEllipse(shadow, kx, ky + UiTheme.Scale, knobD, knobD);
            }

            using (var knob = new SolidBrush(Color.White))
            {
                g.FillEllipse(knob, kx, ky, knobD, knobD);
            }
        }
    }

    /// <summary>
    /// Inset grouped list: a rounded white (or dark grey) panel with hairline separators at the
    /// y positions given by <see cref="AddSeparator"/>. Children should use a transparent back colour.
    /// </summary>
    internal sealed class GroupPanel : Panel
    {
        private readonly List<int> _separators = new List<int>();

        public GroupPanel()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = UiTheme.Ground;
        }

        /// <summary>Left inset of separators (device pixels).</summary>
        public int SeparatorInset { get; set; }

        public void ClearSeparators()
        {
            _separators.Clear();
            Invalidate();
        }

        public void AddSeparator(int y)
        {
            _separators.Add(y);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(UiTheme.Ground);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = UiTheme.RoundedRect(rect, UiTheme.Px(10)))
            using (var fill = new SolidBrush(UiTheme.Panel))
            using (var edge = new Pen(UiTheme.Hairline, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }

            g.SmoothingMode = SmoothingMode.None;
            using (var sep = new Pen(UiTheme.Hairline, 1f))
            {
                foreach (int y in _separators)
                {
                    g.DrawLine(sep, SeparatorInset, y, Width - 1, y);
                }
            }
        }
    }

    /// <summary>Rounded field that hosts a borderless <see cref="NumericUpDown"/> with a drawn stepper.</summary>
    internal sealed class StepperField : Panel
    {
        private readonly NumericUpDown _box;

        public StepperField(int min, int max, int increment)
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            _box = new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Increment = increment,
                DecimalPlaces = 0,
                ThousandsSeparator = false,
                TextAlign = HorizontalAlignment.Right,
                Font = UiTheme.Text(13f),
                BackColor = UiTheme.ControlFace,
                ForeColor = UiTheme.TextPrimary,
                BorderStyle = BorderStyle.None
            };

            if (_box.Controls.Count > 0)
            {
                _box.Controls[0].Paint += PaintSpinner;
            }

            Controls.Add(_box);
            Size = new Size(UiTheme.Px(92), UiTheme.Px(28));
            _box.GotFocus += delegate { Invalidate(); };
            _box.LostFocus += delegate { Invalidate(); };
        }

        public NumericUpDown Box
        {
            get { return _box; }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_box == null)
            {
                return;
            }

            // The digits sit high in the native field; one extra pixel centres them optically.
            int height = _box.PreferredHeight;
            int left = UiTheme.Px(8);
            _box.Bounds = new Rectangle(left, (Height - height + 1) / 2 + UiTheme.Px(1), Width - left - UiTheme.Px(4), height);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _box.Focus();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parent = Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : UiTheme.Panel;
            if (Parent is GroupPanel)
            {
                parent = UiTheme.Panel;
            }

            g.Clear(parent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            bool focused = _box.ContainsFocus;
            using (GraphicsPath path = UiTheme.RoundedRect(rect, UiTheme.Px(6)))
            using (var fill = new SolidBrush(UiTheme.ControlFace))
            using (var edge = new Pen(focused ? UiTheme.Accent : UiTheme.HairlineStrong, focused ? 2f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
        }

        private static void PaintSpinner(object sender, PaintEventArgs e)
        {
            var spinner = (Control)sender;
            Graphics g = e.Graphics;
            g.Clear(UiTheme.ControlFace);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = spinner.Width;
            int h = spinner.Height;
            using (var pen = new Pen(UiTheme.TextMuted, Math.Max(1.3f, 1.4f * UiTheme.Scale)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float cx = w / 2f + 1.5f * UiTheme.Scale;
                float q = h / 4f;
                float s = 3f * UiTheme.Scale;
                g.DrawLines(pen, new[] { new PointF(cx - s, q + s * 0.6f), new PointF(cx, q - s * 0.4f), new PointF(cx + s, q + s * 0.6f) });
                g.DrawLines(pen, new[] { new PointF(cx - s, 3f * q - s * 0.6f), new PointF(cx, 3f * q + s * 0.4f), new PointF(cx + s, 3f * q - s * 0.6f) });
            }
        }
    }

    /// <summary>
    /// macOS pop-up button: shows the current choice with an accent chevron chip; click, Space,
    /// Enter or Alt+Down opens the list; Up/Down change the choice directly.
    /// </summary>
    internal sealed class PopupButton : MacControl
    {
        private readonly List<string> _items = new List<string>();
        private int _selected = -1;

        public PopupButton()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Font = UiTheme.Text(13f);
            Size = new Size(UiTheme.Px(170), UiTheme.Px(30));
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.ComboBox;
        }

        public event EventHandler SelectedIndexChanged;

        public IList<string> Items
        {
            get { return _items; }
        }

        public string SelectedItem
        {
            get { return _selected >= 0 && _selected < _items.Count ? _items[_selected] : null; }
            set { SelectedIndex = value == null ? -1 : _items.IndexOf(value); }
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = value < -1 || value >= _items.Count ? -1 : value;
                if (v == _selected)
                {
                    return;
                }

                _selected = v;
                AccessibleDescription = SelectedItem;
                Invalidate();
                EventHandler handler = SelectedIndexChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new PopupAccessible(this);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up:
                case Keys.Down:
                    return true;
            }

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.Alt && e.KeyCode == Keys.Down) || e.KeyCode == Keys.F4)
            {
                ShowMenu();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Up && _selected > 0)
            {
                SelectedIndex = _selected - 1;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down && _selected < _items.Count - 1)
            {
                SelectedIndex = _selected + 1;
                e.Handled = true;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button == MouseButtons.Left)
            {
                ShowMenu();
            }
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

        private void ShowMenu()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new MacMenuRenderer(),
                ShowImageMargin = false,
                ShowCheckMargin = true,
                Font = Font
            };
            for (int i = 0; i < _items.Count; i++)
            {
                int index = i;
                var item = new ToolStripMenuItem(_items[i]) { Checked = i == _selected };
                item.Click += delegate { SelectedIndex = index; };
                menu.Items.Add(item);
            }

            menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(this, new Point(0, Height - UiTheme.Px(2)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pad = UiTheme.Px(3);
            var face = new RectangleF(pad, pad, Width - pad * 2f - 1f, Height - pad * 2f - 1f);
            float radius = UiTheme.Px(6);
            if (Focused && ShowFocusCues)
            {
                using (GraphicsPath ring = UiTheme.RoundedRect(RectangleF.Inflate(face, pad - 0.5f, pad - 0.5f), radius + pad))
                using (var rb = new SolidBrush(UiTheme.Alpha(UiTheme.Accent, 0.45f)))
                {
                    g.FillPath(rb, ring);
                }
            }

            using (GraphicsPath path = UiTheme.RoundedRect(face, radius))
            using (var fill = new SolidBrush(UiTheme.ControlFace))
            using (var edge = new Pen(UiTheme.HairlineStrong, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }

            float chip = face.Height - UiTheme.Px(6);
            var chipRect = new RectangleF(face.Right - chip - UiTheme.Px(3), face.Y + UiTheme.Px(3), chip, chip);
            using (GraphicsPath cp = UiTheme.RoundedRect(chipRect, UiTheme.Px(4)))
            using (var cb = new SolidBrush(Enabled ? UiTheme.Accent : UiTheme.ToggleOff))
            {
                g.FillPath(cb, cp);
            }

            using (var pen = new Pen(Enabled ? UiTheme.OnAccent : UiTheme.TextFaint, Math.Max(1.2f, 1.3f * UiTheme.Scale)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float cx = chipRect.X + chipRect.Width / 2f;
                float cy = chipRect.Y + chipRect.Height / 2f;
                float s = chipRect.Width * 0.18f;
                g.DrawLines(pen, new[] { new PointF(cx - s, cy - s * 0.5f), new PointF(cx, cy - s * 1.5f), new PointF(cx + s, cy - s * 0.5f) });
                g.DrawLines(pen, new[] { new PointF(cx - s, cy + s * 0.5f), new PointF(cx, cy + s * 1.5f), new PointF(cx + s, cy + s * 0.5f) });
            }

            TextRenderer.DrawText(
                g,
                SelectedItem ?? string.Empty,
                Font,
                Rectangle.Round(new RectangleF(face.X + UiTheme.Px(9), face.Y, chipRect.X - face.X - UiTheme.Px(12), face.Height)),
                Enabled ? UiTheme.TextPrimary : UiTheme.TextFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        private sealed class PopupAccessible : ControlAccessibleObject
        {
            private readonly PopupButton _owner;

            public PopupAccessible(PopupButton owner)
                : base(owner)
            {
                _owner = owner;
            }

            public override string Value
            {
                get { return _owner.SelectedItem; }
                set { _owner.SelectedItem = value; }
            }

            public override AccessibleRole Role
            {
                get { return AccessibleRole.ComboBox; }
            }
        }
    }

    /// <summary>
    /// Status line in a tinted capsule: a coloured badge carrying the tone's symbol, the message
    /// (first line semibold, rest regular) and, when the message ends in "(n/N)", a trailing
    /// "n of N". Set <see cref="Control.Text"/> and <see cref="Control.ForeColor"/> (Warning,
    /// Danger, Success, TextMuted, anything else = normal). Changes cross-fade; errors shake.
    /// </summary>
    internal sealed class StatusChip : MacControl
    {
        private static readonly Regex CounterPattern = new Regex(@"\s*\((\d+)\s*/\s*(\d+)\)\s*$", RegexOptions.Compiled);

        private Font _titleFont;
        private Font _bodyFont;
        private float _shake;
        private float _fade = 1f;
        private Color _tint;
        private Animation _shakeAnim;
        private Animation _fadeAnim;
        private Animation _pulse;
        private float _pulsePhase;

        public StatusChip()
        {
            _titleFont = UiTheme.Text(13f, true);
            _bodyFont = UiTheme.Text(12f);
            TabStop = false;
            AccessibleRole = AccessibleRole.StaticText;
            _tint = UiTheme.Accent;
        }

        /// <summary>Centre the capsule in the control (true) or align it left (false).</summary>
        public bool Centered { get; set; } = true;

        public StatusTone Tone
        {
            get { return UiTheme.ToneFromColor(ForeColor); }
        }

        /// <summary>Plays a short side-to-side shake (used when a fingerprint is not recognized).</summary>
        public void Shake()
        {
            if (_shakeAnim != null)
            {
                _shakeAnim.Stop();
            }

            _shakeAnim = Animator.Start(this, 450, t =>
            {
                _shake = Ease.Shake(t) * UiTheme.Px(9);
                Invalidate();
            });
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            AccessibleName = Text;
            FadeIn();
        }

        protected override void OnForeColorChanged(EventArgs e)
        {
            base.OnForeColorChanged(e);
            Color target = UiTheme.LampColor(Tone);
            Color from = _tint;
            if (_fadeAnim != null)
            {
                _fadeAnim.Stop();
            }

            _fadeAnim = Animator.Start(this, 220, t =>
            {
                _tint = UiTheme.Mix(from, target, Ease.OutCubic(t));
                Invalidate();
            });
            UpdatePulse();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _tint = UiTheme.LampColor(Tone);
            UpdatePulse();
        }

        private void FadeIn()
        {
            if (!IsHandleCreated)
            {
                return;
            }

            _fade = 0.35f;
            Animator.Start(this, 220, t =>
            {
                _fade = 0.35f + 0.65f * Ease.OutCubic(t);
                Invalidate();
            });
        }

        private void UpdatePulse()
        {
            bool want = Tone == StatusTone.Normal && IsHandleCreated;
            if (want && (_pulse == null || !_pulse.IsRunning))
            {
                _pulse = Animator.Loop(this, seconds =>
                {
                    _pulsePhase = (float)(0.5 + 0.5 * Math.Cos(seconds * Math.PI * 2.0 / 1.4));
                    Invalidate();
                    return Tone == StatusTone.Normal;
                });
            }
            else if (!want && _pulse != null)
            {
                _pulse.Stop();
                _pulsePhase = 1f;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_titleFont != null)
                {
                    _titleFont.Dispose();
                    _titleFont = null;
                }

                if (_bodyFont != null)
                {
                    _bodyFont.Dispose();
                    _bodyFont = null;
                }
            }

            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_titleFont == null)
            {
                return;
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            StatusTone tone = Tone;

            string[] lines = (Text ?? string.Empty).Replace("\r\n", "\n").Split('\n');
            string first = lines[0];
            string rest = lines.Length > 1 ? string.Join(" ", lines, 1, lines.Length - 1) : null;
            string counter = null;
            Match m = CounterPattern.Match(first);
            if (m.Success)
            {
                counter = m.Groups[1].Value + " of " + m.Groups[2].Value;
                first = first.Substring(0, m.Index);
            }

            float padX = UiTheme.Px(12);
            float padY = UiTheme.Px(8);
            float badge = UiTheme.Px(16);
            float gap = UiTheme.Px(9);
            float maxText = Width - padX * 2f - badge - gap - UiTheme.Px(4);
            Size counterSize = Size.Empty;
            if (counter != null)
            {
                counterSize = TextRenderer.MeasureText(g, counter, _bodyFont, Size.Empty, TextFormatFlags.NoPadding);
                maxText -= counterSize.Width + UiTheme.Px(12);
            }

            const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            // "Problem — what to do" that does not fit on one line becomes a title and a detail line.
            int dash = first.IndexOf(" \u2014 ", StringComparison.Ordinal);
            if (rest == null && dash > 0 && dash + 3 < first.Length &&
                TextRenderer.MeasureText(g, first, _titleFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width > maxText)
            {
                rest = char.ToUpper(first[dash + 3]) + first.Substring(dash + 4) + ".";
                first = first.Substring(0, dash);
            }

            Size s1 = TextRenderer.MeasureText(g, first, _titleFont, new Size((int)Math.Max(10f, maxText), int.MaxValue), wrap);
            Size s2 = rest == null ? Size.Empty : TextRenderer.MeasureText(g, rest, _bodyFont, new Size((int)Math.Max(10f, maxText), int.MaxValue), wrap);
            float textW = Math.Max(s1.Width, s2.Width);
            float textH = s1.Height + (rest == null ? 0 : UiTheme.Px(2) + s2.Height);
            float chipW = padX * 2f + badge + gap + textW + (counter != null ? counterSize.Width + UiTheme.Px(12) : 0);
            float chipH = Math.Max(badge, textH) + padY * 2f;
            chipW = Math.Min(chipW, Width - 1f);
            chipH = Math.Min(chipH, Height - 1f);
            float x = (Centered ? (Width - chipW) / 2f : 0.5f) + _shake;
            float y = (Height - chipH) / 2f;
            var chip = new RectangleF(x, y, chipW, chipH);

            Color tint = _tint;
            Color chipFill = UiTheme.Mix(UiTheme.Ground, tint, (UiTheme.IsLight ? 0.11f : 0.18f) * _fade);
            using (GraphicsPath path = UiTheme.RoundedRect(chip, chipH > UiTheme.Px(40) ? UiTheme.Px(10) : chipH / 2f))
            using (var fill = new SolidBrush(chipFill))
            {
                g.FillPath(fill, path);
            }

            var badgeRect = new RectangleF(chip.X + padX, chip.Y + padY + Math.Max(0f, (s1.Height - badge) / 2f), badge, badge);
            if (tone == StatusTone.Normal)
            {
                float halo = badge * (0.5f + 0.5f * (1f - _pulsePhase));
                using (var hb = new SolidBrush(UiTheme.Alpha(tint, 0.25f * _pulsePhase)))
                {
                    g.FillEllipse(hb, RectangleF.Inflate(badgeRect, halo * 0.25f, halo * 0.25f));
                }
            }

            UiTheme.DrawToneBadge(g, badgeRect, tone, tone == StatusTone.Muted ? UiTheme.TextFaint : tint);

            Color textColor = UiTheme.Mix(chipFill, UiTheme.TextPrimary, _fade);
            Color detailColor = UiTheme.Mix(chipFill, UiTheme.Mix(UiTheme.TextMuted, UiTheme.TextPrimary, 0.35f), _fade);
            float tx = badgeRect.Right + gap;
            TextRenderer.DrawText(g, first, _titleFont, Rectangle.Round(new RectangleF(tx, chip.Y + padY, textW + 2f, s1.Height + 1f)), textColor, wrap);
            if (rest != null)
            {
                TextRenderer.DrawText(g, rest, _bodyFont, Rectangle.Round(new RectangleF(tx, chip.Y + padY + s1.Height + UiTheme.Px(2), textW + 2f, Math.Min(s2.Height + 1f, chip.Bottom - padY * 0.5f - (chip.Y + padY + s1.Height + UiTheme.Px(2))))), detailColor, wrap);
            }

            if (counter != null)
            {
                TextRenderer.DrawText(
                    g,
                    counter,
                    _bodyFont,
                    Rectangle.Round(new RectangleF(chip.Right - padX - counterSize.Width, chip.Y + padY, counterSize.Width + 2f, s1.Height)),
                    detailColor,
                    TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }

    /// <summary>
    /// Circular progress ring with the fingerprint mark inside. The arc fills to
    /// <see cref="Progress"/> (animated); success swaps the mark for a drawn tick, errors shake.
    /// </summary>
    internal sealed class SensorRing : MacControl
    {
        private Color _tone;
        private Color _shownTone;
        private float _progress;
        private float _shownProgress;
        private float _shake;
        private float _check;
        private float _pop = 1f;
        private Animation _progressAnim;
        private Animation _toneAnim;
        private Animation _shakeAnim;

        public SensorRing()
        {
            TabStop = false;
            _tone = UiTheme.Accent;
            _shownTone = _tone;
        }

        public Color Tone
        {
            get { return _tone; }
            set
            {
                if (value.ToArgb() == _tone.ToArgb())
                {
                    return;
                }

                StatusTone before = UiTheme.ToneFromColor(_tone);
                _tone = value;
                StatusTone after = UiTheme.ToneFromColor(value);
                Color from = _shownTone;
                if (_toneAnim != null)
                {
                    _toneAnim.Stop();
                }

                _toneAnim = Animator.Start(this, 240, t =>
                {
                    _shownTone = UiTheme.Mix(from, value, Ease.OutCubic(t));
                    Invalidate();
                });

                if (after == StatusTone.Error && before != StatusTone.Error)
                {
                    Shake();
                }

                if (after == StatusTone.Success && before != StatusTone.Success)
                {
                    _check = 0f;
                    Animator.Start(this, 420, t =>
                    {
                        _pop = 0.86f + 0.14f * Ease.OutBack(t);
                        _check = Ease.OutCubic(Math.Min(1f, t * 1.3f));
                        Invalidate();
                    });
                }
                else if (after != StatusTone.Success)
                {
                    _check = 0f;
                    _pop = 1f;
                }
            }
        }

        /// <summary>Plays the "no" shake; also used when an error repeats without a tone change.</summary>
        public void Shake()
        {
            if (_shakeAnim != null)
            {
                _shakeAnim.Stop();
            }

            _shakeAnim = Animator.Start(this, 450, t =>
            {
                _shake = Ease.Shake(t) * UiTheme.Px(10);
                Invalidate();
            });
        }

        /// <summary>Arc fill, 0..1.</summary>
        public float Progress
        {
            get { return _progress; }
            set
            {
                float target = Math.Max(0f, Math.Min(1f, value));
                if (Math.Abs(target - _progress) < 0.0001f)
                {
                    return;
                }

                _progress = target;
                float from = _shownProgress;
                if (_progressAnim != null)
                {
                    _progressAnim.Stop();
                }

                _progressAnim = Animator.Start(this, 650, t =>
                {
                    _shownProgress = from + (target - from) * Ease.OutCubic(t);
                    Invalidate();
                });
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float size = Math.Min(Width, Height) - UiTheme.Px(4);
            float stroke = UiTheme.Px(4);
            float cx = Width / 2f + _shake;
            float cy = Height / 2f;
            float r = (size - stroke) / 2f * _pop;
            var ring = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
            StatusTone tone = UiTheme.ToneFromColor(_tone);

            if (tone == StatusTone.Success || tone == StatusTone.Error)
            {
                using (var tintBrush = new SolidBrush(UiTheme.Alpha(_shownTone, UiTheme.IsLight ? 0.1f : 0.16f)))
                {
                    g.FillEllipse(tintBrush, ring);
                }
            }

            using (var track = new Pen(UiTheme.Hairline, stroke))
            {
                g.DrawEllipse(track, ring);
            }

            float sweep = tone == StatusTone.Error ? 360f : 360f * _shownProgress;
            if (sweep > 0.5f)
            {
                using (var arc = new Pen(_shownTone, stroke))
                {
                    arc.StartCap = LineCap.Round;
                    arc.EndCap = LineCap.Round;
                    g.DrawArc(arc, ring, -90f, Math.Min(359.9f, sweep));
                }
            }

            float inner = r * 0.95f;
            var markBox = new RectangleF(cx - inner / 2f, cy - inner / 2f, inner, inner);
            if (tone == StatusTone.Success)
            {
                UiTheme.DrawCheck(g, markBox, _shownTone, Math.Max(2.5f, r * 0.09f), _check);
            }
            else
            {
                FingerprintMark.Draw(g, RectangleF.Inflate(markBox, r * 0.08f, r * 0.08f), _shownTone);
            }
        }
    }

    /// <summary>Three short segments for the enrollment samples: done, current, to do (or all failed).</summary>
    internal sealed class SampleDots : MacControl
    {
        private int _completed;
        private bool _failed;
        private float _grow = 1f;

        public SampleDots()
        {
            TabStop = false;
            AccessibleRole = AccessibleRole.ProgressBar;
        }

        public int Completed
        {
            get { return _completed; }
            set
            {
                int v = Math.Max(0, Math.Min(3, value));
                if (v != _completed && IsHandleCreated)
                {
                    _grow = 0f;
                    Animator.Start(this, 500, t =>
                    {
                        _grow = Ease.OutCubic(t);
                        Invalidate();
                    });
                }

                _completed = v;
                AccessibleName = _completed + " of 3 samples captured";
            }
        }

        public bool Failed
        {
            get { return _failed; }
            set { _failed = value; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float segW = UiTheme.Px(40);
            float segH = UiTheme.Px(5);
            float gap = UiTheme.Px(6);
            float total = segW * 3f + gap * 2f;
            float x = (Width - total) / 2f;
            float y = (Height - segH) / 2f;
            for (int i = 0; i < 3; i++)
            {
                var r = new RectangleF(x + i * (segW + gap), y, segW, segH);
                using (GraphicsPath track = UiTheme.RoundedRect(r, segH / 2f))
                using (var tb = new SolidBrush(UiTheme.Hairline))
                {
                    g.FillPath(tb, track);
                }

                Color c;
                float fill;
                if (_failed)
                {
                    c = UiTheme.Danger;
                    fill = 1f;
                }
                else if (i < _completed)
                {
                    c = UiTheme.Success;
                    fill = i == _completed - 1 ? _grow : 1f;
                }
                else if (i == _completed)
                {
                    c = UiTheme.Accent;
                    fill = 1f;
                }
                else
                {
                    continue;
                }

                var fr = new RectangleF(r.X, r.Y, Math.Max(segH, r.Width * fill), r.Height);
                using (GraphicsPath p = UiTheme.RoundedRect(fr, segH / 2f))
                using (var b = new SolidBrush(c))
                {
                    g.FillPath(b, p);
                }
            }
        }
    }

    /// <summary>The app icon as a control.</summary>
    internal sealed class AppIconView : MacControl
    {
        public AppIconView()
        {
            TabStop = false;
            AccessibleRole = AccessibleRole.Graphic;
            AccessibleName = "RidgeKey";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            float pad = UiTheme.Px(4);
            float s = Math.Min(Width, Height) - pad * 2f;
            UiTheme.DrawAppIcon(e.Graphics, new RectangleF((Width - s) / 2f, pad * 0.6f, s, s));
        }
    }

    /// <summary>Menus with rounded accent highlight, matching the light/dark palette.</summary>
    internal sealed class MacMenuRenderer : ToolStripProfessionalRenderer
    {
        public MacMenuRenderer()
            : base(new MacColors())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled)
            {
                return;
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(UiTheme.Px(4), 1, e.Item.Width - UiTheme.Px(8), e.Item.Height - 2);
            using (GraphicsPath p = UiTheme.RoundedRect(r, UiTheme.Px(4)))
            using (var b = new SolidBrush(UiTheme.Accent))
            {
                g.FillPath(b, p);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            // Drawn here because the base renderer replaces the colour of disabled items.
            bool selected = e.Item.Enabled && e.Item.Selected;
            var menuItem = e.Item as ToolStripMenuItem;
            bool shortcut = menuItem != null && !string.IsNullOrEmpty(menuItem.ShortcutKeyDisplayString) &&
                e.Text == menuItem.ShortcutKeyDisplayString;
            Color color = selected ? UiTheme.OnAccent : (shortcut || !e.Item.Enabled ? UiTheme.TextMuted : UiTheme.TextPrimary);
            int right = shortcut ? e.Item.Width - UiTheme.Px(14) : e.TextRectangle.Right;
            var row = new Rectangle(e.TextRectangle.X, 0, right - e.TextRectangle.X, e.Item.Height);
            TextRenderer.DrawText(
                e.Graphics,
                e.Text,
                e.TextFont,
                row,
                color,
                (shortcut ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void InitializeItem(ToolStripItem item)
        {
            base.InitializeItem(item);
            if (item is ToolStripMenuItem)
            {
                item.Padding = new Padding(0, UiTheme.Px(4), 0, UiTheme.Px(4));
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ImageRectangle;
            UiTheme.DrawCheck(g, new RectangleF(r.X, r.Y, r.Width, r.Height), e.Item.Selected ? UiTheme.OnAccent : UiTheme.TextPrimary, Math.Max(1.4f, 1.6f * UiTheme.Scale));
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = UiTheme.TextMuted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var pen = new Pen(UiTheme.Hairline, 1f))
            {
                e.Graphics.DrawLine(pen, UiTheme.Px(10), y, e.Item.Width - UiTheme.Px(10), y);
            }
        }

        private sealed class MacColors : ProfessionalColorTable
        {
            private static Color Menu
            {
                get { return UiTheme.IsLight ? Color.FromArgb(246, 246, 248) : Color.FromArgb(40, 40, 43); }
            }

            public override Color ToolStripDropDownBackground { get { return Menu; } }
            public override Color ImageMarginGradientBegin { get { return Menu; } }
            public override Color ImageMarginGradientMiddle { get { return Menu; } }
            public override Color ImageMarginGradientEnd { get { return Menu; } }
            public override Color MenuBorder { get { return UiTheme.HairlineStrong; } }
            public override Color MenuItemBorder { get { return Color.Transparent; } }
            public override Color MenuItemSelected { get { return UiTheme.Accent; } }
            public override Color MenuItemSelectedGradientBegin { get { return UiTheme.Accent; } }
            public override Color MenuItemSelectedGradientEnd { get { return UiTheme.Accent; } }
            public override Color MenuItemPressedGradientBegin { get { return UiTheme.AccentPressed; } }
            public override Color MenuItemPressedGradientEnd { get { return UiTheme.AccentPressed; } }
            public override Color SeparatorDark { get { return UiTheme.Hairline; } }
            public override Color SeparatorLight { get { return Menu; } }
            public override Color CheckBackground { get { return Color.Transparent; } }
            public override Color CheckSelectedBackground { get { return Color.Transparent; } }
            public override Color CheckPressedBackground { get { return Color.Transparent; } }
        }
    }
}
