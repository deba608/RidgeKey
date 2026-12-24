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
            UiTheme.StyleDialog(this);
            ClientSize = new Size(560, 640);
            KeyPreview = true;

            var title = new Label
            {
                Text = "Settings",
                Font = UiTheme.Semibold(15f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, 20, 500, 32)
            };
            Controls.Add(title);

            var subtitle = new Label
            {
                Text = "Changes apply to future locks and verifications.",
                Font = UiTheme.Font(9.75f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(30, 54, 500, 22)
            };
            Controls.Add(subtitle);

            AddGroupHeading("Matching", 96);

            _thresholdBox = MakeNumeric(130, 500, 9000, 100);
            AddSettingRow(
                "Match threshold (MatchISO)",
                "Higher is stricter. Vendor sample uses 1400.",
                126,
                _thresholdBox);

            _qualityBox = MakeNumeric(188, 20, 100, 1);
            AddSettingRow(
                "Minimum capture quality",
                "Reads below this value are ignored and not counted as failures.",
                184,
                _qualityBox);

            _timeoutBox = MakeNumeric(246, 2, 30, 1);
            AddSettingRow(
                "Capture timeout (seconds)",
                "How long the scanner waits for a finger per attempt.",
                242,
                _timeoutBox);

            _attemptsBox = MakeNumeric(304, 1, 20, 1);
            AddSettingRow(
                "Failed attempts before Windows lock",
                "After this many unrecognized fingerprints, Windows locks.",
                300,
                _attemptsBox);

            AddGroupHeading("Hotkey and startup", 372);

            _hotkeyCombo = new ComboBox
            {
                Bounds = new Rectangle(372, 406, 160, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = UiTheme.Font(10f),
                BackColor = UiTheme.Panel,
                ForeColor = UiTheme.TextPrimary
            };
            _hotkeyCombo.Items.AddRange(HotKeyCatalog.Options);
            Controls.Add(_hotkeyCombo);
            AddSettingRow(
                "Global hotkey",
                "Used to lock. If another app owns it, RidgeKey tries the next option.",
                402,
                _hotkeyCombo);

            _hotkeyCheck = MakeCheckBox("Enable the global hotkey", 466);
            Controls.Add(_hotkeyCheck);

            _resumeCheck = MakeCheckBox("Lock automatically when Windows resumes from sleep", 498);
            Controls.Add(_resumeCheck);

            _autostartCheck = MakeCheckBox("Start RidgeKey when I sign in", 530);
            Controls.Add(_autostartCheck);

            Controls.Add(UiTheme.Rule(0, 576, 560));

            var resetButton = new SignButton
            {
                Text = "Reset Defaults",
                Kind = SignButtonKind.Secondary,
                Font = UiTheme.Font(9.75f),
                Bounds = new Rectangle(28, 590, 132, 36)
            };
            resetButton.Click += OnResetDefaults;
            Controls.Add(resetButton);

            var cancelButton = new SignButton
            {
                Text = "Cancel",
                Kind = SignButtonKind.Secondary,
                Bounds = new Rectangle(300, 590, 110, 36)
            };
            cancelButton.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(cancelButton);

            var saveButton = new SignButton
            {
                Text = "Save",
                Kind = SignButtonKind.Primary,
                Bounds = new Rectangle(422, 590, 110, 36)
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
                Bounds = new Rectangle(372, y, 160, 28),
                Minimum = min,
                Maximum = max,
                Increment = increment,
                DecimalPlaces = 0,
                ThousandsSeparator = false,
                TextAlign = HorizontalAlignment.Right,
                Font = UiTheme.Font(10.5f),
                BackColor = UiTheme.Panel,
                ForeColor = UiTheme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(box);
            return box;
        }

        private void AddGroupHeading(string text, int y)
        {
            var heading = new Label
            {
                Text = text,
                Font = UiTheme.Semibold(10.5f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, y, 300, 22)
            };
            Controls.Add(heading);
            Controls.Add(UiTheme.Rule(28 + 8 + TextRenderer.MeasureText(text, heading.Font).Width, y + 11, 504 - 8 - TextRenderer.MeasureText(text, heading.Font).Width));
        }

        private void AddSettingRow(string title, string helper, int y, Control box)
        {
            var titleLabel = new Label
            {
                Text = title,
                Font = UiTheme.Font(10f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, y, 330, 22)
            };
            Controls.Add(titleLabel);

            var helperLabel = new Label
            {
                Text = helper,
                Font = UiTheme.Font(8.75f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(28, y + 22, 330, 32)
            };
            Controls.Add(helperLabel);

            titleLabel.AccessibleName = title;
            box.AccessibleName = title;
            box.AccessibleDescription = helper;
        }

        private CheckBox MakeCheckBox(string text, int y)
        {
            var check = new CheckBox
            {
                Text = text,
                Font = UiTheme.Font(10f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = false,
                Bounds = new Rectangle(28, y, 504, 26),
                FlatStyle = FlatStyle.Flat
            };
            check.FlatAppearance.BorderColor = UiTheme.HairlineStrong;
            check.FlatAppearance.CheckedBackColor = UiTheme.Panel;
            check.FlatAppearance.MouseOverBackColor = UiTheme.Ground;
            check.FlatAppearance.MouseDownBackColor = UiTheme.Ground;
            return check;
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
