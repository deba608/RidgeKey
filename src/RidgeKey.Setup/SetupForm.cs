using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using RidgeKey.App;
using RidgeKey.Core;
using RidgeKey.Service.Protocol;

namespace RidgeKey.Setup
{
    /// <summary>
    /// Main window: scanner, fingerprint and password, each with its state and one action. It is not
    /// a wizard, because people return to it to replace a changed password or turn sign-in off.
    /// </summary>
    internal sealed class SetupForm : MacWindow
    {
        private const int RowHeight = 60;

        private readonly SetupClient _client;
        private readonly IPasswordChecker _checker;
        private readonly SessionUser _user;
        private readonly Func<bool> _tileInstalled;

        private readonly Label _scannerDetail;
        private readonly Label _fingerDetail;
        private readonly Label _passwordDetail;
        private readonly SignButton _refreshButton;
        private readonly SignButton _fingerButton;
        private readonly SignButton _passwordButton;
        private readonly StatusChip _status;
        private readonly SignButton _turnOffButton;
        private readonly SignButton _testButton;
        private readonly SignButton _doneButton;

        private bool _busy;
        private bool _serviceOk;
        private bool _scannerOk;
        private bool _passwordSaved;
        private int _fingers;

        public SetupForm(SetupClient client, IPasswordChecker checker, SessionUser user, Func<bool> tileInstalled)
        {
            _client = client;
            _checker = checker;
            _user = user;
            _tileInstalled = tileInstalled;

            Text = "RidgeKey Setup";
            ShowInTaskbar = true;
            SetContentSize(480, 442);

            Content.Controls.Add(UiTheme.MakeLabel("Fingerprint sign-in", UiTheme.Heading(20f), UiTheme.TextPrimary, 24, 20, 432, 30));
            Label subtitle = UiTheme.MakeLabel(
                "Sign in to Windows as " + (user.MicrosoftAccount ?? user.Name) + " with a fingerprint. Your password keeps working.",
                UiTheme.Text(13f),
                UiTheme.TextMuted,
                24,
                54,
                432,
                40);
            Content.Controls.Add(subtitle);

            var group = new GroupPanel { Bounds = UiTheme.Box(24, 104, 432, RowHeight * 3), SeparatorInset = UiTheme.Px(16) };
            Content.Controls.Add(group);
            _scannerDetail = AddRow(group, 0, "Scanner", "Check Again", out _refreshButton);
            _fingerDetail = AddRow(group, 1, "Fingerprint", "Add\u2026", out _fingerButton);
            _passwordDetail = AddRow(group, 2, "Windows password", "Enter\u2026", out _passwordButton);
            _refreshButton.Click += async delegate { await RefreshAsync(); };
            _fingerButton.Click += async delegate { await AddFingerAsync(); };
            _passwordButton.Click += async delegate { await EnterPasswordAsync(); };

            _status = new StatusChip { Text = "Checking\u2026", ForeColor = UiTheme.TextPrimary, Bounds = UiTheme.Box(24, 298, 432, 72) };
            Content.Controls.Add(_status);

            Content.Controls.Add(UiTheme.Rule(0, 380, 480));
            _turnOffButton = AddFooterButton("Turn Off\u2026", SignButtonKind.Secondary, 21);
            _testButton = AddFooterButton("Test\u2026", SignButtonKind.Secondary, 233);
            _doneButton = AddFooterButton("Done", SignButtonKind.Primary, 349);
            _turnOffButton.Click += async delegate { await TurnOffAsync(); };
            _testButton.Click += async delegate { await TestAsync(); };
            _doneButton.Click += delegate { Close(); };
            CancelButton = _doneButton;

            UpdateView();
            Shown += async delegate { await RefreshAsync(); };
        }

        private Label AddRow(GroupPanel group, int index, string name, string action, out SignButton button)
        {
            int top = index * RowHeight;
            group.Controls.Add(UiTheme.MakeLabel(name, UiTheme.Text(13f, true), UiTheme.TextPrimary, 16, top + 11, 280, 20));
            Label detail = UiTheme.MakeLabel(string.Empty, UiTheme.Text(11.5f), UiTheme.TextMuted, 16, top + 31, 290, 18);
            group.Controls.Add(detail);
            button = new SignButton
            {
                Text = action,
                AccessibleName = name + ": " + action,
                Kind = SignButtonKind.Secondary,
                Bounds = UiTheme.Box(309, top + 12, 110, 36)
            };
            group.Controls.Add(button);
            if (index > 0)
            {
                group.AddSeparator(UiTheme.Px(top));
            }

            return detail;
        }

        private SignButton AddFooterButton(string text, SignButtonKind kind, int x)
        {
            var button = new SignButton { Text = text, Kind = kind, Bounds = UiTheme.Box(x, 393, 110, 36) };
            Content.Controls.Add(button);
            return button;
        }

        private async Task RefreshAsync()
        {
            await RunAsync(ReadStateAsync);
        }

        private async Task ReadStateAsync()
        {
            _serviceOk = false;
            _scannerOk = false;
            _passwordSaved = false;
            _fingers = 0;
            ServiceResponse status = await _client.StatusAsync();
            if (status.Result != Results.Ok)
            {
                throw new SetupException("The RidgeKey service reported a problem.");
            }

            _fingers = await _client.FingerCountAsync();
            _scannerOk = status.Device == "connected";
            _passwordSaved = status.CredentialReady == true;
            _serviceOk = true;
        }

        /// <summary>Runs one step at a time and turns every failure into a message in the window.</summary>
        private async Task RunAsync(Func<Task> step)
        {
            if (_busy)
            {
                return;
            }

            _busy = true;
            UpdateView();
            string problem = null;
            try
            {
                await step();
            }
            catch (SetupException ex)
            {
                problem = ex.Message;
            }
            catch (Exception ex)
            {
                Log.Error("Setup: step failed", ex);
                problem = "Something went wrong. Try again.";
            }

            _busy = false;
            if (IsDisposed)
            {
                return;
            }

            UpdateView();
            if (problem != null)
            {
                ShowStatus(problem, _serviceOk ? "Choose Check Again to refresh, or try again." : "Fix this, then choose Check Again.", UiTheme.Danger);
            }
        }

        private async Task AddFingerAsync()
        {
            bool changed;
            using (var form = new ScanForm(_client, ScanMode.Enroll))
            {
                changed = form.ShowDialog(this) == DialogResult.OK;
            }

            if (changed)
            {
                await RefreshAsync();
            }
        }

        private async Task EnterPasswordAsync()
        {
            bool changed;
            using (var form = new PasswordForm(_client, _checker, _user))
            {
                changed = form.ShowDialog(this) == DialogResult.OK;
            }

            if (changed)
            {
                await RefreshAsync();
            }
        }

        private async Task TestAsync()
        {
            using (var form = new ScanForm(_client, ScanMode.Test))
            {
                form.ShowDialog(this);
            }

            await RefreshAsync();
        }

        private async Task TurnOffAsync()
        {
            if (!MacAlert.Confirm(
                this,
                "Turn off fingerprint sign-in?",
                "This deletes the saved Windows password and the sign-in fingerprints. You can still sign in with your password.",
                "Turn Off",
                true))
            {
                return;
            }

            await RunAsync(async delegate
            {
                try
                {
                    await _client.RemoveAllAsync();
                }
                catch (SetupException)
                {
                    // Part of it may be gone already: show what is left, then the problem.
                    await ReadStateAsync();
                    throw;
                }

                await ReadStateAsync();
            });
        }

        private void UpdateView()
        {
            bool ready = !_busy && _serviceOk;
            _scannerDetail.Text = _busy ? "Checking\u2026" : _scannerOk ? "Connected" : _serviceOk ? "Not found. Plug it in, or exit RidgeKey in the tray." : "Unknown";
            _fingerDetail.Text = !_serviceOk ? "Unknown" : _fingers == 0 ? "None added" : _fingers == 1 ? "1 added" : _fingers + " added";
            _passwordDetail.Text = !_serviceOk ? "Unknown" : _passwordSaved ? "Saved" : "Not saved, or out of date";
            _passwordButton.Text = _passwordSaved ? "Replace\u2026" : "Enter\u2026";

            _refreshButton.Enabled = !_busy;
            _fingerButton.Enabled = ready && _scannerOk && _fingers < TemplateStore.MaxFingers;
            _passwordButton.Enabled = ready;
            _testButton.Enabled = ready && _scannerOk && _fingers > 0;
            _turnOffButton.Enabled = ready && (_fingers > 0 || _passwordSaved);
            _doneButton.Enabled = !_busy;

            if (_busy)
            {
                ShowStatus("Checking\u2026", null, UiTheme.TextPrimary);
            }
            else if (_serviceOk && !_scannerOk)
            {
                ShowStatus("Scanner not found", "Plug in the MFS100 scanner, then choose Check Again.", UiTheme.Warning);
            }
            else if (_serviceOk && _fingers == 0)
            {
                ShowStatus("Step 1 of 2: add a fingerprint", "You will scan the same finger three times.", UiTheme.TextPrimary);
            }
            else if (_serviceOk && !_passwordSaved)
            {
                ShowStatus("Step 2 of 2: enter your Windows password", "Windows needs it to sign you in after a match.", UiTheme.TextPrimary);
            }
            else if (_serviceOk && !_tileInstalled())
            {
                ShowStatus("Saved, but sign-in is not active yet", "The RidgeKey sign-in tile is not installed on this PC.", UiTheme.Warning);
            }
            else if (_serviceOk)
            {
                ShowStatus("Fingerprint sign-in is ready", "Press Win+L to lock your PC and try it.", UiTheme.Success);
            }
        }

        private void ShowStatus(string title, string detail, Color color)
        {
            _status.ForeColor = color;
            _status.Text = detail == null ? title : title + "\r\n" + detail;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // A step in progress finishes within its deadline; closing half-way could hide its result.
            e.Cancel = _busy && e.CloseReason == CloseReason.UserClosing;
            base.OnFormClosing(e);
        }
    }
}
