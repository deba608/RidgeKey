using System;
using System.Drawing;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    internal sealed class SettingsForm : MacWindow
    {
        private const int ContentWidth = 520;
        private const int BodyHeight = 536;
        private const int FooterHeight = 62;
        private const int GroupLeft = 24;
        private const int GroupWidth = 472;
        private const int StepperRowHeight = 54;
        private const int ToggleRowHeight = 40;

        private readonly AppSettings _settings;

        private readonly BufferedPanel _body;
        private readonly NumericUpDown _thresholdBox;
        private readonly NumericUpDown _qualityBox;
        private readonly NumericUpDown _timeoutBox;
        private readonly NumericUpDown _attemptsBox;
        private readonly PopupButton _hotkeyCombo;
        private readonly MacToggle _resumeCheck;
        private readonly MacToggle _autostartCheck;
        private readonly MacToggle _hotkeyCheck;

        public SettingsForm(AppSettings settings)
        {
            _settings = settings;

            Text = "RidgeKey Settings";
            TopMost = true;

            // On short screens (or high scaling) the settings scroll and the footer stays visible.
            int footer = UiTheme.Px(FooterHeight);
            int room = Screen.PrimaryScreen.WorkingArea.Height - TitleBarHeight - footer - UiTheme.Px(16);
            int bodyHeight = Math.Max(UiTheme.Px(160), Math.Min(UiTheme.Px(BodyHeight), room));
            ClientSize = new Size(UiTheme.Px(ContentWidth), TitleBarHeight + bodyHeight + footer);

            _body = new BufferedPanel
            {
                Bounds = new Rectangle(0, 0, UiTheme.Px(ContentWidth), bodyHeight),
                BackColor = UiTheme.Ground,
                AutoScroll = bodyHeight < UiTheme.Px(BodyHeight)
            };
            _body.HandleCreated += delegate { UiTheme.ApplyScrollTheme(_body); };
            Content.Controls.Add(_body);

            _body.Controls.Add(new AppIconView { Bounds = UiTheme.Box(20, 12, 56, 56) });
            _body.Controls.Add(UiTheme.MakeLabel("RidgeKey", UiTheme.Heading(17f), UiTheme.TextPrimary, 86, 16, 400, 24));
            _body.Controls.Add(UiTheme.MakeLabel("Changes apply to future locks and verifications.", UiTheme.Text(13f), UiTheme.TextMuted, 86, 41, 400, 20));

            AddSectionLabel("Matching", 80);
            GroupPanel matching = AddGroup(102, 4 * StepperRowHeight);

            _thresholdBox = AddStepperRow(matching, 0, "Match threshold (MatchISO)", "Higher is stricter. Vendor sample uses 1400.", 500, 9000, 100);
            _qualityBox = AddStepperRow(matching, 1, "Minimum capture quality", "Reads below this are ignored, not counted as failures.", 20, 100, 1);
            _timeoutBox = AddStepperRow(matching, 2, "Capture timeout (seconds)", "How long the scanner waits for a finger per attempt.", 2, 30, 1);
            _attemptsBox = AddStepperRow(matching, 3, "Failed attempts before Windows lock", "After this many unrecognized fingerprints, Windows locks.", 1, 20, 1);

            AddSectionLabel("Hotkey and startup", 332);
            GroupPanel hotkeys = AddGroup(354, StepperRowHeight + 3 * ToggleRowHeight);

            _hotkeyCheck = AddToggleRow(hotkeys, 0, "Enable the global hotkey", true);

            _hotkeyCombo = new PopupButton();
            foreach (string option in HotKeyCatalog.Options)
            {
                _hotkeyCombo.Items.Add(option);
            }

            int y = ToggleRowHeight;
            AddRowText(hotkeys, UiTheme.Px(y), "Global hotkey", "If another app owns it, the next option is used.", _hotkeyCombo, 262);
            _hotkeyCombo.Bounds = new Rectangle(
                hotkeys.Width - UiTheme.Px(14 + 170) + SignButton.FocusPad,
                UiTheme.Px(y) + (UiTheme.Px(StepperRowHeight) - UiTheme.Px(32)) / 2,
                UiTheme.Px(170),
                UiTheme.Px(32));
            hotkeys.Controls.Add(_hotkeyCombo);
            y += StepperRowHeight;
            hotkeys.AddSeparator(UiTheme.Px(y));
            _hotkeyCheck.CheckedChanged += delegate { _hotkeyCombo.Enabled = _hotkeyCheck.Checked; };

            _resumeCheck = AddToggleRow(hotkeys, y, "Lock automatically when Windows resumes from sleep", true);
            y += ToggleRowHeight;
            _autostartCheck = AddToggleRow(hotkeys, y, "Start RidgeKey when I sign in", false);

            var rule = UiTheme.Rule(0, 0, ContentWidth);
            rule.Top = bodyHeight;
            Content.Controls.Add(rule);
            int buttonTop = bodyHeight + UiTheme.Px(13);

            var resetButton = new SignButton
            {
                Text = "Reset to Defaults",
                Kind = SignButtonKind.Secondary,
                Font = UiTheme.Text(13f),
                Bounds = new Rectangle(UiTheme.Px(21), buttonTop, UiTheme.Px(146), UiTheme.Px(36))
            };
            resetButton.Click += OnResetDefaults;
            Content.Controls.Add(resetButton);

            var cancelButton = new SignButton
            {
                Text = "Cancel",
                Kind = SignButtonKind.Secondary,
                Bounds = new Rectangle(UiTheme.Px(273), buttonTop, UiTheme.Px(110), UiTheme.Px(36))
            };
            cancelButton.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Content.Controls.Add(cancelButton);

            var saveButton = new SignButton
            {
                Text = "Save",
                Kind = SignButtonKind.Primary,
                Bounds = new Rectangle(UiTheme.Px(389), buttonTop, UiTheme.Px(110), UiTheme.Px(36))
            };
            saveButton.Click += OnSave;
            Content.Controls.Add(saveButton);
            AcceptButton = saveButton;

            LoadValues(_settings);
        }

        private void AddSectionLabel(string text, int y)
        {
            _body.Controls.Add(UiTheme.MakeLabel(text, UiTheme.Text(12f, true), UiTheme.TextMuted, GroupLeft + 4, y, 300, 18));
        }

        private GroupPanel AddGroup(int y, int height)
        {
            var group = new GroupPanel
            {
                Bounds = UiTheme.Box(GroupLeft, y, GroupWidth, height),
                SeparatorInset = UiTheme.Px(16)
            };
            _body.Controls.Add(group);
            return group;
        }

        private NumericUpDown AddStepperRow(GroupPanel group, int index, string title, string helper, int min, int max, int increment)
        {
            int top = index * UiTheme.Px(StepperRowHeight);
            var field = new StepperField(min, max, increment);
            field.Location = new Point(group.Width - UiTheme.Px(14) - field.Width, top + (UiTheme.Px(StepperRowHeight) - field.Height) / 2);
            group.Controls.Add(field);
            AddRowText(group, top, title, helper, field.Box);
            if (index < 3)
            {
                group.AddSeparator(top + UiTheme.Px(StepperRowHeight));
            }

            return field.Box;
        }

        private static void AddRowText(GroupPanel group, int top, string title, string helper, Control target, int textWidth = 330)
        {
            int width = UiTheme.Px(textWidth);
            var titleLabel = new PlainLabel
            {
                Text = title,
                Font = UiTheme.Text(13f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                UseMnemonic = false,
                Bounds = new Rectangle(UiTheme.Px(16), top + UiTheme.Px(9), width, UiTheme.Px(19))
            };
            group.Controls.Add(titleLabel);

            var helperLabel = new PlainLabel
            {
                Text = helper,
                Font = UiTheme.Text(11.5f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.Transparent,
                UseMnemonic = false,
                Bounds = new Rectangle(UiTheme.Px(16), top + UiTheme.Px(28), width, UiTheme.Px(18))
            };
            group.Controls.Add(helperLabel);

            target.AccessibleName = title;
            target.AccessibleDescription = helper;
        }

        private static MacToggle AddToggleRow(GroupPanel group, int y, string text, bool separatorBelow)
        {
            int top = UiTheme.Px(y);
            int rowH = UiTheme.Px(ToggleRowHeight);
            var label = new PlainLabel
            {
                Text = text,
                Font = UiTheme.Text(13f),
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.Transparent,
                UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Bounds = new Rectangle(UiTheme.Px(16), top, UiTheme.Px(370), rowH)
            };
            group.Controls.Add(label);

            var toggle = new MacToggle
            {
                AccessibleName = text
            };
            toggle.Location = new Point(group.Width - UiTheme.Px(14) - toggle.Width + SignButton.FocusPad, top + (rowH - toggle.Height) / 2);
            group.Controls.Add(toggle);
            label.Click += delegate
            {
                toggle.Focus();
                toggle.Checked = !toggle.Checked;
            };

            if (separatorBelow)
            {
                group.AddSeparator(top + rowH);
            }

            return toggle;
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
            _hotkeyCombo.Enabled = s.HotKeyEnabled;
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
                MacAlert.Inform(this, "Could not save settings", ex.Message);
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
