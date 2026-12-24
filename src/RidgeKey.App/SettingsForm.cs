using System;
using System.Drawing;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    internal sealed class SettingsForm : Form
    {
        private readonly AppSettings _settings;

        private readonly NumericUpDown _thresholdBox;
        private readonly NumericUpDown _qualityBox;
        private readonly NumericUpDown _timeoutBox;
        private readonly NumericUpDown _attemptsBox;
        private readonly ComboBox _hotkeyCombo;
        private readonly CheckBox _resumeCheck;
        private readonly CheckBox _autostartCheck;
        private readonly CheckBox _hotkeyCheck;

        public SettingsForm(AppSettings settings)
        {
            _settings = settings;

            Text = "RidgeKey — Settings";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = UiTheme.BackgroundTop;
            ForeColor = UiTheme.TextPrimary;
            ClientSize = new Size(540, 566);
            KeyPreview = true;

            var title = new Label
            {
                Text = "Settings",
                Font = UiTheme.Font(17f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, 18, 480, 36)
            };
            Controls.Add(title);

            var subtitle = new Label
            {
                Text = "Changes apply to future locks and verifications.",
                Font = UiTheme.Font(9.5f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, 56, 480, 24)
            };
            Controls.Add(subtitle);

            _thresholdBox = MakeNumeric(88, 500, 9000, 100);
            AddSettingRow(
                "Match threshold (MatchISO)",
                "Higher is stricter. Vendor sample uses 1400.",
                88,
                _thresholdBox);

            _qualityBox = MakeNumeric(146, 20, 100, 1);
            AddSettingRow(
                "Minimum capture quality",
                "Reads below this value are ignored and not counted as failures.",
                146,
                _qualityBox);

            _timeoutBox = MakeNumeric(204, 2, 30, 1);
            AddSettingRow(
                "Capture timeout (seconds)",
                "How long the scanner waits for a finger per attempt.",
                204,
                _timeoutBox);

            _attemptsBox = MakeNumeric(262, 1, 20, 1);
            AddSettingRow(
                "Failed attempts before Windows lock",
                "After this many unrecognized fingerprints, Windows locks.",
                262,
                _attemptsBox);

            _hotkeyCombo = new ComboBox
            {
                Bounds = new Rectangle(350, 320, 162, 30),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UiTheme.Font(10f),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            _hotkeyCombo.Items.AddRange(HotKeyCatalog.Options);
            Controls.Add(_hotkeyCombo);
            AddSettingRow(
                "Global hotkey",
                "Used to lock. If another app owns it, RidgeKey tries the next option.",
                314,
                _hotkeyCombo);

            _hotkeyCheck = MakeCheckBox("Enable the global hotkey", 376);
            Controls.Add(_hotkeyCheck);

            _resumeCheck = MakeCheckBox("Lock automatically when Windows resumes from sleep", 414);
            Controls.Add(_resumeCheck);

            _autostartCheck = MakeCheckBox("Start RidgeKey when I sign in", 452);
            Controls.Add(_autostartCheck);

            var resetButton = new PillButton
            {
                Text = "Reset Defaults",
                Bounds = new Rectangle(28, 500, 156, 42),
                CanvasColor = UiTheme.BackgroundTop,
                FillColor = UiTheme.DeepNavy,
                HoverColor = Color.FromArgb(23, 42, 71),
                BorderColor = UiTheme.SurfaceBorder,
                TextColor = UiTheme.TextPrimary,
                Font = UiTheme.Font(9.5f)
            };
            resetButton.Click += OnResetDefaults;
            Controls.Add(resetButton);

            var cancelButton = new PillButton
            {
                Text = "Cancel",
                Bounds = new Rectangle(226, 500, 124, 42),
                CanvasColor = UiTheme.BackgroundTop,
                FillColor = UiTheme.DeepNavy,
                HoverColor = Color.FromArgb(23, 42, 71),
                BorderColor = UiTheme.SurfaceBorder,
                TextColor = UiTheme.TextPrimary
            };
            cancelButton.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(cancelButton);

            var saveButton = new PillButton
            {
                Text = "Save",
                Bounds = new Rectangle(362, 500, 150, 42),
                CanvasColor = UiTheme.BackgroundTop,
                FillColor = Color.FromArgb(15, 36, 64),
                HoverColor = Color.FromArgb(23, 55, 93),
                BorderColor = UiTheme.Accent,
                TextColor = UiTheme.TextPrimary
            };
            saveButton.Click += OnSave;
            Controls.Add(saveButton);
            AcceptButton = saveButton;

            LoadValues(_settings);
        }

        private NumericUpDown MakeNumeric(int y, int min, int max, int increment)
        {
            var box = new NumericUpDown
            {
                Bounds = new Rectangle(350, y, 162, 30),
                Minimum = min,
                Maximum = max,
                Increment = increment,
                DecimalPlaces = 0,
                ThousandsSeparator = false,
                TextAlign = HorizontalAlignment.Right,
                Font = UiTheme.Font(11f),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(15, 23, 42),
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(box);
            return box;
        }

        private void AddSettingRow(string title, string helper, int y, Control box)
        {
            var titleLabel = new Label
            {
                Text = title,
                Font = UiTheme.Font(10.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, y, 315, 24)
            };
            Controls.Add(titleLabel);

            var helperLabel = new Label
            {
                Text = helper,
                Font = UiTheme.Font(8.5f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, y + 23, 315, 22)
            };
            Controls.Add(helperLabel);
        }

        private CheckBox MakeCheckBox(string text, int y)
        {
            return new CheckBox
            {
                Text = text,
                Font = UiTheme.Font(10.5f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(28, y, 484, 28),
                FlatStyle = FlatStyle.Standard
            };
        }

        private void LoadValues(AppSettings s)
        {
            _thresholdBox.Value = Clamp(s.MatchThreshold, (int)_thresholdBox.Minimum, (int)_thresholdBox.Maximum);
            _qualityBox.Value = Clamp(s.MinQuality, (int)_qualityBox.Minimum, (int)_qualityBox.Maximum);
            _timeoutBox.Value = Clamp(s.CaptureTimeoutSeconds, (int)_timeoutBox.Minimum, (int)_timeoutBox.Maximum);
            _attemptsBox.Value = Clamp(s.MaxFailedAttempts, (int)_attemptsBox.Minimum, (int)_attemptsBox.Maximum);
            _resumeCheck.Checked = s.LockOnResume;
            _autostartCheck.Checked = s.AutoStart;
            _hotkeyCheck.Checked = s.HotKeyEnabled;
            string hotkey = HotKeyCatalog.Normalize(s.HotKey) ?? HotKeyCatalog.Default;
            _hotkeyCombo.SelectedItem = hotkey;
            if (_hotkeyCombo.SelectedIndex < 0)
            {
                _hotkeyCombo.SelectedItem = HotKeyCatalog.Default;
            }
        }

        private static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private void OnResetDefaults(object sender, EventArgs e)
        {
            var defaults = new AppSettings();
            LoadValues(defaults);
        }

        private void OnSave(object sender, EventArgs e)
        {
            _settings.MatchThreshold = (int)_thresholdBox.Value;
            _settings.MinQuality = (int)_qualityBox.Value;
            _settings.CaptureTimeoutSeconds = (int)_timeoutBox.Value;
            _settings.MaxFailedAttempts = (int)_attemptsBox.Value;
            _settings.LockOnResume = _resumeCheck.Checked;
            _settings.AutoStart = _autostartCheck.Checked;
            _settings.HotKeyEnabled = _hotkeyCheck.Checked;
            _settings.HotKey = (_hotkeyCombo.SelectedItem as string) ?? HotKeyCatalog.Default;

            try
            {
                _settings.Save();
            }
            catch (Exception ex)
            {
                Log.Error("Could not save settings", ex);
                MessageBox.Show(
                    this,
                    "Could not save settings.\r\n\r\n" + ex.Message,
                    "RidgeKey",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
