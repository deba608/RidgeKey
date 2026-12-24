using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using RidgeKey.App;
using RidgeKey.Core;

namespace RidgeKey.Setup
{
    /// <summary>Asks for the Windows password, checks it with Windows and stores it in the service.</summary>
    internal sealed class PasswordForm : MacWindow
    {
        /// <summary>
        /// Each try can be two sign-ins (see <see cref="LogonUserChecker.NamesToTry"/>), and Windows 11
        /// locks an account after 10 failed ones by default.
        /// </summary>
        private const int MaxWrongTries = 3;

        private readonly SetupClient _client;
        private readonly IPasswordChecker _checker;
        private readonly SessionUser _user;
        private readonly PasswordField _field;
        private readonly StatusChip _status;
        private readonly SignButton _saveButton;
        private readonly SignButton _cancelButton;
        private int _wrongTries;
        private bool _busy;

        public PasswordForm(SetupClient client, IPasswordChecker checker, SessionUser user)
        {
            _client = client;
            _checker = checker;
            _user = user;

            Text = "Windows Password";
            StartPosition = FormStartPosition.CenterParent;
            SetContentSize(420, 296);

            Content.Controls.Add(UiTheme.MakeLabel(
                "Password for " + (user.MicrosoftAccount ?? user.Name),
                UiTheme.Text(13f, true),
                UiTheme.TextPrimary,
                24,
                22,
                372,
                20));
            _field = new PasswordField { Bounds = UiTheme.Box(24, 48, 372, 34) };
            _field.Box.AccessibleName = "Windows password";
            _field.Box.TextChanged += delegate { UpdateView(); };
            Content.Controls.Add(_field);
            Content.Controls.Add(UiTheme.MakeLabel(
                "Use your account password, not your PIN. RidgeKey stores it encrypted on this PC. An administrator of this PC could recover it.",
                UiTheme.Text(11.5f),
                UiTheme.TextMuted,
                24,
                92,
                372,
                48));
            _status = new StatusChip { ForeColor = UiTheme.TextPrimary, Bounds = UiTheme.Box(24, 146, 372, 72), Visible = false };
            Content.Controls.Add(_status);

            Content.Controls.Add(UiTheme.Rule(0, 234, 420));
            _cancelButton = new SignButton { Text = "Cancel", Kind = SignButtonKind.Secondary, Bounds = UiTheme.Box(173, 247, 110, 36) };
            _cancelButton.Click += delegate { Close(); };
            Content.Controls.Add(_cancelButton);
            _saveButton = new SignButton { Text = "Save", Kind = SignButtonKind.Primary, Bounds = UiTheme.Box(289, 247, 110, 36) };
            _saveButton.Click += async delegate { await SaveAsync(); };
            Content.Controls.Add(_saveButton);
            AcceptButton = _saveButton;
            CancelButton = _cancelButton;
            ActiveControl = _field.Box;
            UpdateView();
        }

        private void UpdateView()
        {
            bool blocked = _wrongTries >= MaxWrongTries;
            _field.Box.Enabled = !_busy && !blocked;
            _saveButton.Enabled = !_busy && !blocked && _field.Box.TextLength > 0;
            _cancelButton.Enabled = !_busy;
            _cancelButton.Text = blocked ? "Close" : "Cancel";
        }

        private async Task SaveAsync()
        {
            if (_busy)
            {
                return;
            }

            _busy = true;
            string password = _field.Box.Text;
            _field.Box.Clear();
            UpdateView();
            ShowStatus("Checking with Windows\u2026", UiTheme.TextPrimary);

            string problem;
            try
            {
                PasswordCheck check = await _client.SavePasswordAsync(_checker, _user, password);
                problem = check.Problem;
                if (check.WrongPassword)
                {
                    _wrongTries++;
                    if (_wrongTries >= MaxWrongTries)
                    {
                        problem = "Too many wrong passwords. Check it, then open this window again.";
                    }
                }
            }
            catch (SetupException ex)
            {
                problem = ex.Message;
            }
            catch (Exception ex)
            {
                Log.Error("Setup: saving the password failed", ex);
                problem = "The password could not be saved. Try again.";
            }

            _busy = false;
            if (problem == null)
            {
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            UpdateView();
            ShowStatus(problem, UiTheme.Danger);
            _field.Box.Focus();
        }

        private void ShowStatus(string text, Color color)
        {
            _status.ForeColor = color;
            _status.Text = text;
            _status.Visible = true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            e.Cancel = _busy;
            base.OnFormClosing(e);
        }
    }

    /// <summary>Password box drawn like the app's other fields.</summary>
    internal sealed class PasswordField : Panel
    {
        public PasswordField()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.IBeam;
            Box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                UseSystemPasswordChar = true,
                MaxLength = 256,
                BackColor = UiTheme.ControlFace,
                ForeColor = UiTheme.TextPrimary,
                Font = UiTheme.Text(13f)
            };
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Controls.Add(Box);
        }

        public TextBox Box { get; private set; }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int inset = UiTheme.Px(10);
            Box.SetBounds(inset, (Height - Box.Height) / 2, Math.Max(0, Width - inset * 2), Box.Height);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Box.Focus();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(UiTheme.Ground);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float width = Box.Focused ? UiTheme.Px(2) : 1f;
            var rect = new RectangleF(width / 2f, width / 2f, Width - width, Height - width);
            using (var path = UiTheme.RoundedRect(rect, UiTheme.Px(UiTheme.CornerRadius)))
            using (var fill = new SolidBrush(UiTheme.ControlFace))
            using (var pen = new Pen(Box.Focused ? UiTheme.Accent : UiTheme.HairlineStrong, width))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }
}
