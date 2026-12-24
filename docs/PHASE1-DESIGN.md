# Phase 1 Design — RidgeKey Lock

Covers requirements FR-1.x. High-level diagram: [../PROJECT.md](../PROJECT.md) §7.

## 1. Solution Layout

```
RidgeKey.sln
├─ src/
│  ├─ RidgeKey.Core/          # class library, x86, no UI
│  │  ├─ Device/IFingerprintDevice.cs
│  │  ├─ Device/Mfs100Device.cs        # wraps MANTRA.MFS100
│  │  ├─ Matching/Matcher.cs           # threshold logic over MatchISO
│  │  ├─ Storage/TemplateStore.cs      # DPAPI read/write
│  │  ├─ Settings/AppSettings.cs
│  │  └─ Logging/Log.cs
│  └─ RidgeKey.App/           # WinForms exe, x86
│     ├─ Program.cs                    # single-instance mutex, tray bootstrap
│     ├─ TrayController.cs
│     ├─ HotkeyWindow.cs               # RegisterHotKey message window
│     ├─ Lock/LockController.cs        # state machine
│     ├─ Lock/OverlayForm.cs           # one per screen
│     ├─ Lock/KeyboardHook.cs          # WH_KEYBOARD_LL
│     ├─ Enroll/EnrollForm.cs
│     └─ SettingsForm.cs
├─ tests/
│  └─ RidgeKey.Core.Tests/    # xUnit/MSTest, uses fake IFingerprintDevice
└─ tools/
   └─ RidgeKey.Spike/         # console: capture + score dump (M2)
```

Target framework: see [DECISIONS.md](DECISIONS.md) ADR-001.

## 2. Components

### 2.1 IFingerprintDevice
```csharp
interface IFingerprintDevice : IDisposable {
    bool IsConnected { get; }
    DeviceInfo Info { get; }
    event EventHandler Attached, Detached;
    Task<CaptureResult> CaptureAsync(int minQuality, TimeSpan timeout, CancellationToken ct);
    int Match(byte[] probeIso, byte[] galleryIso);   // returns score
}
```
- `Mfs100Device` calls `Init()` once, `AutoCapture(..., detectFinger: true)` on a dedicated
  thread, and `Uninit()` on dispose.
- All SDK calls go through one thread (the SDK is not documented as thread-safe).
- Cancellation: timeout bounded to 5–10 s per attempt; loop checks the token between attempts.

### 2.2 Matcher
- Compares the probe against every enrolled template; unlock if `max(score) >= Threshold`.
- Threshold and min quality come from settings; defaults set after the M2 spike.

### 2.3 TemplateStore
- File: `%LOCALAPPDATA%\RidgeKey\templates.bin`.
- Content: JSON `{ version, fingers: [{ id, label, createdUtc, iso: base64 }] }`, then
  `ProtectedData.Protect(json, entropy, DataProtectionScope.CurrentUser)`.
- Entropy: fixed app-specific bytes (prevents trivial cross-app unprotect).
- Write atomically: temp file + `File.Replace`.

### 2.4 LockController (state machine)

```
Idle ──Lock()──▶ Locking ──overlays shown──▶ Locked
Locked ──match──▶ Unlocking ──overlays closed──▶ Idle
Locked ──N failures / device lost + user choice──▶ FallbackLock (LockWorkStation) ──▶ Idle
```
- `Lock()` is ignored if already locked or if no template is enrolled (shows enrollment prompt).
- Keyboard hook installed on entering `Locked`, removed on leaving.

### 2.5 OverlayForm
- One per `Screen.AllScreens`, `FormBorderStyle.None`, `TopMost`, `ShowInTaskbar = false`,
  bounds = screen bounds.
- Shows time, "Place your finger on the scanner", status line, and "Use Windows lock" button.
- Re-asserts TopMost/focus on a timer and on `Deactivate`.
- Handles `SystemEvents.DisplaySettingsChanged` by rebuilding overlays.

### 2.6 KeyboardHook
- `SetWindowsHookEx(WH_KEYBOARD_LL)`; swallow LWin, RWin, Alt+Tab, Alt+Esc, Alt+F4, Ctrl+Esc.
- Ctrl+Alt+Del and Win+L cannot be blocked (by design of Windows); documented in SECURITY.md.

### 2.7 HotkeyWindow
- Hidden `NativeWindow`, `RegisterHotKey` with `MOD_NOREPEAT`; supported choices are
  `Ctrl+Alt+Shift+L` (default), `Ctrl+Alt+K`, `Ctrl+Alt+Shift+K`, `Ctrl+Alt+L`.
- Ctrl+Alt+L is **not** the default because AMD Radeon software uses it for performance
  logging on the target laptop (the OS returned Win32 error 1409 in testing).
- If the preferred hotkey is taken, RidgeKey logs a warning, registers the next free candidate,
  shows a balloon notice, and exposes the choice in Settings.

## 3. Flows

### Enrollment
1. User selects "Enroll Fingerprint" (fingerprint check first if one is already enrolled).
2. Capture 3 samples, each with quality ≥ min quality.
3. Pairwise `MatchISO`; all 3 pairs must be ≥ threshold.
4. Keep the highest-quality sample (or all 3 as a gallery — decided in M2).
5. Save via `TemplateStore`; show success.

### Unlock
1. Overlay shown, capture loop starts.
2. Each capture: quality check → `Matcher` → success hides overlay; failure increments counter.
3. Counter ≥ N → `LockWorkStation`, close overlay.

## 4. Settings (`%LOCALAPPDATA%\RidgeKey\settings.ini`, not encrypted)

Key/value INI-style lines (no sections); unknown keys and malformed lines are ignored and values
are clamped to safe ranges.

| Key | Default | Notes |
|---|---|---|
| `match_threshold` | 1400 | Vendor sample constant; not yet tuned on this hardware |
| `min_quality` | 60 | Vendor sample constant; reads below this are ignored, not counted as failures |
| `capture_timeout_seconds` | 8 | 2–30 |
| `max_failed_attempts` | 5 | 1–20 |
| `hotkey` | `Ctrl+Alt+Shift+L` | `Ctrl+Alt+K`, `Ctrl+Alt+Shift+K`, `Ctrl+Alt+L` also supported |
| `hotkey_enabled` | `true` | |
| `autostart` | `false` | Per-user `Run` registry entry (`RidgeKey.exe --autostart`) |
| `lock_on_resume` | `false` | |

## 5. Logging

- `%LOCALAPPDATA%\RidgeKey\logs\ridgekey-YYYYMMDD.log`, 7-day retention.
- Log: lock/unlock events, match pass/fail (no score in Info level), device attach/detach, errors.
- Never log: templates, images, raw data, scores at Info level.

## 6. Error Handling

| Condition | Behaviour |
|---|---|
| SDK DLL missing | Startup error with path to install the Mantra driver |
| Scanner not connected at lock | Overlay shows warning; "Use Windows lock" available |
| Scanner unplugged while locked | Status update; capture loop waits for `Attached` |
| Template file corrupt / unprotect fails | Treated as not enrolled; prompt re-enroll; old file kept as `.bak` |
| App crash while locked | Overlay disappears (process exits) — documented limitation |
