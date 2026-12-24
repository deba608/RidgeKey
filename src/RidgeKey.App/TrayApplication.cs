using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>Tray icon, context menu, hotkey routing, dialogs, and lifecycle for Phase 1.</summary>
    internal sealed class TrayApplication : ApplicationContext
    {
        private readonly AppSettings _settings;
        private readonly IFingerprintDevice _device;
        private readonly EnrollmentStore _store;
        private readonly bool _quietStartup;
        private readonly SynchronizationContext _uiContext;

        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _lockItem;
        private readonly ToolStripMenuItem _enrollItem;
        private readonly ToolStripMenuItem _manageItem;
        private readonly ToolStripMenuItem _settingsItem;
        private readonly ToolStripMenuItem _exitItem;
        private readonly HotkeyWindow _hotkey;
        private readonly LockController _lockController;
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly Icon _appIcon;
        private readonly bool _ownsAppIcon;
        private readonly bool _storeLoadFailed;

        private bool _connected;
        private bool _connectionKnown;
        private bool _dialogActive;
        private bool _disposed;
        private bool _exiting;
        private string _effectiveHotkey;
        private string _hotkeyNotice;

        public TrayApplication(AppSettings settings, IFingerprintDevice device, bool quietStartup)
        {
            _settings = settings;
            _device = device;
            _quietStartup = quietStartup;
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            string storeError;
            bool storeOk = TemplateStore.TryLoad(out _store, out storeError);
            if (!storeOk)
            {
                _storeLoadFailed = true;
                Log.Warn("Saved fingerprints could not be read; treating as not enrolled. Backup kept at templates.bin.bak. Detail: " + storeError);
            }

            // Keep the per-user sign-in entry aligned with settings (no elevation needed).
            AutoStart.Set(_settings.AutoStart);

            _appIcon = LoadAppIcon(out _ownsAppIcon);

            _menu = new ContextMenuStrip
            {
                Renderer = new EnamelMenuRenderer(),
                BackColor = UiTheme.Panel,
                ForeColor = UiTheme.TextPrimary,
                ShowImageMargin = false
            };
            _statusItem = new ToolStripMenuItem("Scanner: checking…") { Enabled = false };
            _lockItem = new ToolStripMenuItem("Lock Now", null, OnLockNow);
            _enrollItem = new ToolStripMenuItem("Enroll Fingerprint…", null, OnEnroll);
            _manageItem = new ToolStripMenuItem("Manage Fingerprints…", null, OnManage);
            _settingsItem = new ToolStripMenuItem("Settings…", null, OnSettings);
            _exitItem = new ToolStripMenuItem("Exit", null, OnExit);

            _menu.Items.Add(_statusItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_lockItem);
            _menu.Items.Add(_enrollItem);
            _menu.Items.Add(_manageItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_settingsItem);
            _menu.Items.Add(_exitItem);

            _trayIcon = new NotifyIcon
            {
                Icon = _appIcon,
                Text = "RidgeKey",
                Visible = true,
                ContextMenuStrip = _menu
            };
            _trayIcon.DoubleClick += OnLockNow;

            _hotkey = new HotkeyWindow();
            _hotkey.HotkeyPressed += OnHotkeyPressed;

            _device.Attached += OnDeviceConnectionChanged;
            _device.Detached += OnDeviceConnectionChanged;

            _lockController = new LockController(_device, _settings, () => _store);

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = 2000;
            _pollTimer.Tick += OnPollTick;

            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            UpdateMenuState();
            ConfigureHotkey(false);
        }

        /// <summary>Show the tray icon, check the scanner, and start background polling.</summary>
        public void Initialize()
        {
            RefreshScannerStatus(true);
            UpdateMenuState();
            _pollTimer.Start();

            if (_storeLoadFailed)
            {
                ShowBalloon("Saved fingerprints unreadable", "RidgeKey kept a backup as templates.bin.bak. Please enroll your fingerprint again.", ToolTipIcon.Warning);
            }
            else if (!_connected)
            {
                ShowBalloon("Scanner not connected", "Plug in the MFS100 scanner. RidgeKey stays in the tray and will detect it automatically.", ToolTipIcon.Warning);
            }
            else if (!string.IsNullOrEmpty(_hotkeyNotice))
            {
                ShowBalloon("Global hotkey notice", _hotkeyNotice, ToolTipIcon.Warning);
            }
            else if (!_quietStartup)
            {
                if (_store.TemplateCount == 0)
                {
                    ShowBalloon("RidgeKey is running", "No fingerprint enrolled yet. Right-click the tray icon and choose Enroll Fingerprint.", ToolTipIcon.Info);
                }
                else
                {
                    ShowBalloon("RidgeKey is ready", LockHint(), ToolTipIcon.Info);
                }
            }
        }

        public void ExitApplication()
        {
            if (_exiting)
            {
                return;
            }

            _exiting = true;
            Cleanup();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Cleanup();
            }

            base.Dispose(disposing);
        }

        private static Icon LoadAppIcon(out bool ownsIcon)
        {
            try
            {
                using (Stream stream = typeof(TrayApplication).Assembly.GetManifestResourceStream("RidgeKey.ridgekey.ico"))
                {
                    if (stream != null)
                    {
                        ownsIcon = true;
                        return new Icon(stream);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Could not load tray icon: " + ex.Message);
            }

            ownsIcon = false;
            return SystemIcons.Application;
        }

        private void Cleanup()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            try
            {
                _pollTimer.Stop();
                _pollTimer.Dispose();
            }
            catch
            {
                // Best effort.
            }

            try
            {
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            }
            catch
            {
                // Best effort.
            }

            try
            {
                _device.Attached -= OnDeviceConnectionChanged;
                _device.Detached -= OnDeviceConnectionChanged;
            }
            catch
            {
                // Best effort.
            }

            try
            {
                _lockController.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warn("Lock controller cleanup failed: " + ex.Message);
            }

            try
            {
                _hotkey.HotkeyPressed -= OnHotkeyPressed;
                _hotkey.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warn("Hotkey cleanup failed: " + ex.Message);
            }

            try
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            catch
            {
                // Best effort.
            }

            try
            {
                _menu.Dispose();
            }
            catch
            {
                // Best effort.
            }

            try
            {
                _device.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warn("Scanner cleanup failed: " + ex.Message);
            }

            if (_ownsAppIcon && _appIcon != null)
            {
                try
                {
                    _appIcon.Dispose();
                }
                catch
                {
                    // Best effort.
                }
            }

            Log.Info("RidgeKey exited.");
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            RefreshScannerStatus(false);
        }

        private void OnDeviceConnectionChanged(object sender, EventArgs e)
        {
            PostToUi(delegate { RefreshScannerStatus(true); });
        }

        private void RefreshScannerStatus(bool logTransitions)
        {
            bool connected = false;
            try
            {
                connected = _device.IsConnected;
            }
            catch (Exception ex)
            {
                if (logTransitions)
                {
                    Log.Warn("Scanner status check failed: " + ex.Message);
                }
            }

            if (!_connectionKnown || connected != _connected)
            {
                _connectionKnown = true;
                _connected = connected;
                if (logTransitions)
                {
                    if (connected)
                    {
                        ScannerInfo info = _device.Info;
                        string name = info == null ? "MFS100" : info.DisplayName;
                        Log.Info("Scanner connected: " + name + ".");
                    }
                    else
                    {
                        Log.Info("Scanner not connected.");
                    }
                }

                UpdateTrayVisuals();
            }
        }

        private void UpdateTrayVisuals()
        {
            try
            {
                _trayIcon.Icon = _connected ? _appIcon : SystemIcons.Warning;
                _trayIcon.Text = _connected ? "RidgeKey — scanner connected" : "RidgeKey — scanner not connected";
                _statusItem.Text = _connected ? "Scanner: connected" : "Scanner: not connected";
            }
            catch (Exception ex)
            {
                Log.Warn("Tray icon update failed: " + ex.Message);
            }
        }

        private void UpdateMenuState()
        {
            int fingers = _store.Fingers == null ? 0 : _store.Fingers.Count;
            _enrollItem.Text = fingers == 0 ? "Enroll Fingerprint…" : "Enroll Another Fingerprint…";
            _enrollItem.Enabled = true;
            _manageItem.Enabled = true;
            _manageItem.Text = fingers > 0 ? "Manage Fingerprints (" + fingers + ")…" : "Manage Fingerprints…";
            _lockItem.ShortcutKeyDisplayString = string.IsNullOrEmpty(_effectiveHotkey) ? string.Empty : _effectiveHotkey;
        }

        private string LockHint()
        {
            return string.IsNullOrEmpty(_effectiveHotkey)
                ? "Choose Lock Now from the tray menu to lock."
                : "Press " + _effectiveHotkey + " or choose Lock Now from the tray menu to lock.";
        }

        /// <summary>
        /// Registers the preferred hotkey, falling back through the supported list when another
        /// program already owns it. On this laptop Ctrl+Alt+L is claimed by AMD Radeon software
        /// (performance logging), which is why the default is Ctrl+Alt+Shift+L.
        /// </summary>
        private void ConfigureHotkey(bool notifyBalloon)
        {
            _hotkeyNotice = null;
            if (!_settings.HotKeyEnabled)
            {
                _hotkey.Unregister();
                _effectiveHotkey = null;
                UpdateMenuState();
                return;
            }

            string preferred = HotKeyCatalog.Normalize(_settings.HotKey) ?? HotKeyCatalog.Default;
            foreach (string candidate in HotKeyCatalog.Candidates(preferred))
            {
                uint modifiers;
                uint virtualKey;
                if (!HotKeyCatalog.TryParse(candidate, out modifiers, out virtualKey))
                {
                    continue;
                }

                if (_hotkey.Register(modifiers, virtualKey))
                {
                    _effectiveHotkey = candidate;
                    if (!string.Equals(candidate, preferred, StringComparison.OrdinalIgnoreCase))
                    {
                        _hotkeyNotice = preferred + " is already in use by another app. RidgeKey is using " + candidate + " instead. You can change it in Settings.";
                        Log.Warn("Preferred hotkey " + preferred + " is already in use; registered " + candidate + " instead.");
                        if (notifyBalloon)
                        {
                            ShowBalloon("Hotkey changed", _hotkeyNotice, ToolTipIcon.Warning);
                        }
                    }

                    UpdateMenuState();
                    return;
                }
            }

            _effectiveHotkey = null;
            _hotkeyNotice = "No supported global hotkey could be registered. Use Lock Now from the tray menu, or choose another hotkey in Settings.";
            Log.Warn("No supported global hotkey could be registered (preferred " + preferred + ").");
            if (notifyBalloon)
            {
                ShowBalloon("Hotkey unavailable", _hotkeyNotice, ToolTipIcon.Warning);
            }

            UpdateMenuState();
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon)
        {
            try
            {
                _trayIcon.BalloonTipTitle = title;
                _trayIcon.BalloonTipText = text;
                _trayIcon.BalloonTipIcon = icon;
                _trayIcon.ShowBalloonTip(5000);
            }
            catch
            {
                // Notifications are best effort.
            }
        }

        private void OnHotkeyPressed(object sender, EventArgs e)
        {
            if (_dialogActive)
            {
                return;
            }

            TryLock(false);
        }

        private void OnLockNow(object sender, EventArgs e)
        {
            if (_dialogActive)
            {
                return;
            }

            TryLock(true);
        }

        private void TryLock(bool interactive)
        {
            if (_lockController.IsLocked || _dialogActive)
            {
                return;
            }

            if (_store.TemplateCount == 0)
            {
                if (interactive)
                {
                    DialogResult answer = MessageBox.Show(
                        "No fingerprint is enrolled yet.\r\n\r\nEnroll a fingerprint now?",
                        "RidgeKey",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information);
                    if (answer == DialogResult.Yes)
                    {
                        StartEnrollmentFlow();
                    }
                }

                return;
            }

            bool started = _lockController.Lock();
            if (!started && !_lockController.IsLocked)
            {
                MessageBox.Show(
                    "RidgeKey could not start the lock overlay.\r\n\r\nSee the log at %LOCALAPPDATA%\\RidgeKey\\logs for details.",
                    "RidgeKey",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private bool VerifyEnrolledFingerprint(string title, string prompt)
        {
            if (_store.TemplateCount == 0)
            {
                return true;
            }

            using (var form = new VerifyFingerprintForm(_device, _settings, _store, title, prompt))
            {
                _dialogActive = true;
                try
                {
                    return form.ShowDialog() == DialogResult.OK;
                }
                finally
                {
                    _dialogActive = false;
                }
            }
        }

        private void OnEnroll(object sender, EventArgs e)
        {
            if (_dialogActive)
            {
                return;
            }

            StartEnrollmentFlow();
        }

        private void StartEnrollmentFlow()
        {
            if (_store.Fingers.Count >= TemplateStore.MaxFingers)
            {
                MessageBox.Show(
                    "The maximum of " + TemplateStore.MaxFingers + " fingerprints is already enrolled.\r\n\r\nOpen Manage Fingerprints to delete one first.",
                    "RidgeKey",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (!VerifyEnrolledFingerprint(
                "Verify to enroll",
                "Place an already enrolled finger on the scanner before adding another one."))
            {
                return;
            }

            bool enrolled = false;
            using (var form = new EnrollmentForm(_device, _settings, _store))
            {
                _dialogActive = true;
                try
                {
                    enrolled = form.ShowDialog() == DialogResult.OK;
                }
                finally
                {
                    _dialogActive = false;
                }
            }

            UpdateMenuState();
            if (enrolled)
            {
                ShowBalloon("Fingerprint enrolled", "RidgeKey can now unlock with this fingerprint. " + LockHint(), ToolTipIcon.Info);
            }
        }

        private void OnManage(object sender, EventArgs e)
        {
            if (_dialogActive)
            {
                return;
            }

            if (_store.Fingers.Count == 0)
            {
                MessageBox.Show(
                    "No fingerprints are enrolled.",
                    "RidgeKey",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (!VerifyEnrolledFingerprint(
                "Verify to manage fingerprints",
                "Place an enrolled finger on the scanner to view or delete fingerprints."))
            {
                return;
            }

            using (var form = new ManageFingerprintsForm(_store))
            {
                _dialogActive = true;
                try
                {
                    form.ShowDialog();
                }
                finally
                {
                    _dialogActive = false;
                }
            }

            UpdateMenuState();
        }

        private void OnSettings(object sender, EventArgs e)
        {
            if (_dialogActive)
            {
                return;
            }

            if (!VerifyEnrolledFingerprint(
                "Verify to open settings",
                "Place an enrolled finger on the scanner to change RidgeKey settings."))
            {
                return;
            }

            using (var form = new SettingsForm(_settings))
            {
                _dialogActive = true;
                try
                {
                    if (form.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }
                }
                finally
                {
                    _dialogActive = false;
                }
            }

            ApplySettings();
        }

        private void ApplySettings()
        {
            AutoStart.Set(_settings.AutoStart);
            ConfigureHotkey(true);
            Log.Info("Settings applied; hotkey " + (_settings.HotKeyEnabled ? "enabled" : "disabled") + ".");
        }

        private void OnExit(object sender, EventArgs e)
        {
            if (_dialogActive)
            {
                return;
            }

            if (!VerifyEnrolledFingerprint(
                "Verify to exit RidgeKey",
                "Place an enrolled finger on the scanner to exit. Choose Cancel to keep RidgeKey running."))
            {
                return;
            }

            ExitApplication();
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume)
            {
                return;
            }

            PostToUi(delegate
            {
                if (_disposed)
                {
                    return;
                }

                RefreshScannerStatus(true);
                if (_settings.LockOnResume && !_dialogActive && !_lockController.IsLocked)
                {
                    if (_store.TemplateCount > 0)
                    {
                        Log.Info("Resumed from sleep; engaging lock-on-resume.");
                        _lockController.Lock();
                    }
                    else
                    {
                        Log.Info("Resumed from sleep; lock-on-resume skipped because no fingerprint is enrolled.");
                    }
                }
            });
        }

        private void PostToUi(Action action)
        {
            try
            {
                _uiContext.Post(delegate
                {
                    if (_disposed)
                    {
                        return;
                    }

                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        Log.Error("UI callback failed", ex);
                    }
                }, null);
            }
            catch
            {
                // Application is exiting.
            }
        }
    }
}
