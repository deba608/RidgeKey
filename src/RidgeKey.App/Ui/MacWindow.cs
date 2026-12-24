using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RidgeKey.App
{
    /// <summary>
    /// Dialog window with a macOS-style title bar: close/minimise/zoom lights on the left and a
    /// centred title. Minimise and zoom are shown disabled (these dialogs are fixed size). Drag the
    /// title bar to move; Esc and Alt+F4 still close. Child controls go into <see cref="Content"/>.
    /// </summary>
    internal class MacWindow : Form
    {
        private const int WM_NCHITTEST = 0x0084;
        private const int HTCAPTION = 2;
        private const int CS_DROPSHADOW = 0x00020000;

        private readonly Panel _content;
        private bool _active = true;
        private bool _lightsHover;
        private bool _closePressed;

        public MacWindow()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            UiTheme.StyleDialog(this);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            KeyPreview = true;
            Padding = new Padding(0, TitleBarHeight, 0, 0);

            _content = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Ground
            };
            Controls.Add(_content);
        }

        /// <summary>Title bar height in device pixels.</summary>
        public static int TitleBarHeight
        {
            get { return UiTheme.Px(32); }
        }

        /// <summary>Area below the title bar that holds the window's controls.</summary>
        public Panel Content
        {
            get { return _content; }
        }

        /// <summary>Sets the size of the content area (96-dpi units).</summary>
        protected void SetContentSize(int width, int height)
        {
            ClientSize = new Size(UiTheme.Px(width), UiTheme.Px(height) + TitleBarHeight);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiTheme.ApplyWindowCorners(this);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            AccessibleName = Text;
            Invalidate(new Rectangle(0, 0, Width, TitleBarHeight));
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _active = true;
            Invalidate(new Rectangle(0, 0, Width, TitleBarHeight));
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            _active = false;
            _lightsHover = false;
            Invalidate(new Rectangle(0, 0, Width, TitleBarHeight));
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && m.Result == (IntPtr)1 /* HTCLIENT */)
            {
                Point p = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
                if (p.Y < TitleBarHeight && !LightsBounds.Contains(p))
                {
                    m.Result = (IntPtr)HTCAPTION;
                }
            }
        }

        private Rectangle LightsBounds
        {
            get
            {
                int left = UiTheme.Px(8);
                return new Rectangle(left, 0, UiTheme.Px(62), TitleBarHeight);
            }
        }

        private RectangleF LightRect(int index)
        {
            float d = UiTheme.Px(12);
            float gap = UiTheme.Px(8);
            float x = UiTheme.Px(14) + index * (d + gap);
            float y = (TitleBarHeight - d) / 2f;
            return new RectangleF(x, y, d, d);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hover = LightsBounds.Contains(e.Location);
            if (hover != _lightsHover)
            {
                _lightsHover = hover;
                Invalidate(LightsBounds);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_lightsHover || _closePressed)
            {
                _lightsHover = false;
                _closePressed = false;
                Invalidate(LightsBounds);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && RectangleF.Inflate(LightRect(0), 3, 3).Contains(e.Location))
            {
                _closePressed = true;
                Invalidate(LightsBounds);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_closePressed)
            {
                _closePressed = false;
                Invalidate(LightsBounds);
                if (RectangleF.Inflate(LightRect(0), 3, 3).Contains(e.Location))
                {
                    OnCloseLightClicked();
                }
            }
        }

        /// <summary>The red light was clicked. Default: same as pressing Esc.</summary>
        protected virtual void OnCloseLightClicked()
        {
            Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int h = TitleBarHeight;
            using (var bar = new SolidBrush(UiTheme.TitleBar))
            {
                g.FillRectangle(bar, 0, 0, Width, h);
            }

            using (var sep = new Pen(UiTheme.Hairline, 1f))
            {
                g.DrawLine(sep, 0, h - 1, Width, h - 1);
            }

            Color inactive = UiTheme.IsLight ? Color.FromArgb(205, 205, 208) : Color.FromArgb(80, 80, 84);
            Color[] fills =
            {
                _active || _lightsHover ? Color.FromArgb(255, 95, 87) : inactive,
                inactive,
                inactive
            };

            for (int i = 0; i < 3; i++)
            {
                RectangleF r = LightRect(i);
                Color fill = fills[i];
                if (i == 0 && _closePressed)
                {
                    fill = Color.FromArgb(214, 70, 64);
                }

                using (var b = new SolidBrush(fill))
                {
                    g.FillEllipse(b, r);
                }

                using (var edge = new Pen(Color.FromArgb(30, 0, 0, 0), 1f))
                {
                    g.DrawEllipse(edge, r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
                }

                if (i == 0 && _lightsHover)
                {
                    UiTheme.DrawCross(g, RectangleF.Inflate(r, -r.Width * 0.12f, -r.Height * 0.12f), Color.FromArgb(150, 77, 0, 0), Math.Max(1.2f, UiTheme.Scale * 1.3f));
                }
            }

            using (Font font = UiTheme.Text(13f, true))
            {
                TextRenderer.DrawText(
                    g,
                    Text,
                    font,
                    new Rectangle(UiTheme.Px(80), 0, Width - UiTheme.Px(160), h),
                    _active ? UiTheme.TextPrimary : UiTheme.TextFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }

        /// <summary>Panel with double buffering so animated children do not flicker.</summary>
        protected sealed class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.ResizeRedraw, true);
            }
        }
    }
}
