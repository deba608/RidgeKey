# RidgeKey

**RidgeKey** — unlock your Windows laptop with a fingerprint on a **Mantra MFS100** scanner.

Full project details (hardware IDs, installed software, SDK surface, architecture, security
model, roadmap): [PROJECT.md](PROJECT.md).

Project plan and design docs: [docs/](docs/README.md) — plan, requirements, phase designs,
security model, test plan, risks, dev setup, decisions.

## Status

- [x] Project folder + git repo
- [ ] Phase 1: RidgeKey Lock app (tray icon + global hotkey, full-screen lock overlay, DPAPI-protected template) — implemented; hardware unlock testing pending
- [ ] Phase 2: Windows lock-screen integration (Credential Provider + local verification service)

## Target device

| Field | Value |
|---|---|
| Model | Mantra MFS100 |
| Hardware ID | `USB\VID_2C0F&PID_1005` |
| Driver | MFS100 2.2.5.18 (`MYUSB`) |
| SDK | `MANTRA.MFS100.dll` 9.0.2.5 (x86, .NET Framework 4.8) |
| RD Service | Mantra RD Service 1.0.8 (service `MantraAVDM`) |

---

## UI guide (Phase 1 — RidgeKey Lock)

RidgeKey Phase 1 is a single **WinForms tray application** (x86). It stays in the notification
area, shows a full-screen custom lock overlay on every monitor when locked, and never stores a
Windows password. All fingerprints and settings stay under `%LOCALAPPDATA%\RidgeKey\`.

### Look and feel

- Custom dark **GDI+** interface drawn with the shared `UiTheme` palette and the RidgeKey
  fingerprint emblem (concentric arcs with a soft glow).
- Typography is Segoe UI family (Segoe UI, Semibold, Light); controls scale with the app/dialog.
- Standard Windows dialogs from `MessageBox` keep the system theme. RidgeKey's own dark,
  centered, `TopMost`, hidden-from-taskbar windows are the full-screen borderless overlay plus
  modal fixed-size dialogs for enroll, verify, manage, and settings.
- `Esc` cancels/closes RidgeKey dialogs (on the overlay the environment is controlled by the
  keyboard hook instead).

| Token | Color | Used for |
|---|---|---|
| Background top → bottom | `#050912` → `#0D1B2E` | Overlay and dialog gradients |
| Surface / border | `#111E38` / `#264670` | Cards, rows, subtle outlines |
| Deep navy | `#071121` | Pill button fill |
| Accent / bright accent | `#22D3EE` / `#67E8F9` | Fingerprint emblem, active lock state |
| Primary / muted text | `#F1F5F9` / `#94A3B8` | Headings, body; captions and hints |
| Warning / danger / success | `#FBBF24` / `#F87171` / `#34D399` | Status tones and emblem tint |

### Tray icon and menu

The notification-area icon is the primary entry point.

| State | Icon | Tooltip |
|---|---|---|
| Scanner connected | RidgeKey app icon | `RidgeKey — scanner connected` |
| Scanner disconnected | System warning icon | `RidgeKey — scanner not connected` |

- **Double-click** the tray icon = **Lock Now**.
- **Right-click** opens the tray menu:

| Menu item | Behaviour |
|---|---|
| `Scanner: connected` / `Scanner: not connected` (disabled header) | Live connection status, refreshed on events and every 2 s |
| `Lock Now` | Starts the full-screen lock. The active global hotkey is shown beside this item. |
| `Enroll Fingerprint…` / `Enroll Another Fingerprint…` | Opens the enroll wizard. Hidden label changes once a finger is enrolled. |
| `Manage Fingerprints (N)…` | Opens the manage dialog; `N` is the number enrolled. |
| `Settings…` | Opens the settings dialog. |
| `Exit` | Closes RidgeKey and removes the tray icon. |

- When at least one fingerprint is enrolled, **Exit**, **Settings**, **Manage Fingerprints**,
  and enrolling an *additional* finger require a fingerprint match in the verification dialog
  first.
- Choosing **Lock Now** with no fingerprints enrolled asks
  `No fingerprint is enrolled yet.` → `Enroll a fingerprint now?` and can jump straight to
  enrollment. Pressing the global hotkey with nothing enrolled does nothing.
- Trying to enroll a fourth finger shows a message that the maximum of 3 is already enrolled.
- **Balloon tips** (5 seconds) report: scanner not connected, unreadable saved templates,
  no fingerprints enrolled yet, RidgeKey ready, fingerprint enrolled, and hotkey
  changes/unavailability. Starts via `--autostart` are quiet unless there is a warning.

### Global hotkey

| Hotkey | Notes |
|---|---|
| `Ctrl+Alt+Shift+L` | **Default.** Chosen because AMD Radeon software on this laptop uses `Ctrl+Alt+L` for performance logging (Win32 error 1409) |
| `Ctrl+Alt+K` | Alternative |
| `Ctrl+Alt+Shift+K` | Alternative |
| `Ctrl+Alt+L` | Kept as an explicit option; may be claimed by AMD/OEM utilities |

- If the preferred hotkey is already owned by another program, RidgeKey logs a warning and
  tries the remaining supported hotkeys in order, then shows a tray balloon naming the
  hotkey actually registered.
- If none can be registered, a balloon explains that `Lock Now` in the tray menu still works.
- The tray menu label and balloon text always show the **active** hotkey.
- Hotkey handling can be disabled entirely in Settings.

### Lock overlay

Pressing the active hotkey or choosing **Lock Now** creates **one borderless overlay per
monitor** covering each screen's full bounds, all `TopMost` and excluded from the taskbar and
Alt+Tab list. The primary monitor's overlay takes and keeps focus; overlays re-assert
`TopMost`/foreground every second and rebuild automatically when display settings change.

```
┌──────────────────────────────────────────────────────────────┐
│  [fingerprint] RidgeKey                          [  LOCKED ] │
│                                                              │
│                           22:41                              │
│                   Thursday, 24 December 2026                 │
│                                                              │
│                     ((  fingerprint  ))                      │
│                                                              │
│            Place your finger on the scanner                  │
│   Your fingerprint templates are encrypted for this user.    │
│                                                              │
│                  (  Use Windows lock  )                      │
│          Ctrl+Alt+Del always opens Windows security          │
└──────────────────────────────────────────────────────────────┘
```

- **Top-left:** fingerprint mark + `RidgeKey` wordmark.
- **Top-right:** `LOCKED` pill badge.
- **Clock/date:** 24-hour `HH:mm` and long local date (`dddd, d MMMM yyyy`), refreshed every
  second; the whole layout scales from a 1440×900 reference (minimum 0.55×).
- **Center:** large fingerprint emblem; its tint and ambient glow follow the current status
  tone (`Accent`, warning, error, or success).
- **Status line + caption:** capture/device messages (below) and
  `Your fingerprint templates are encrypted for this Windows user.`
- **Bottom:** pill button `Use Windows lock` (closes the overlay and calls
  `LockWorkStation`) and the reminder `Ctrl+Alt+Del always opens Windows security`.

Status tones and example messages:

| Tone | Message |
|---|---|
| Normal | `Place your finger on the scanner` |
| Normal | `Scanner reconnected — place your finger on the scanner` |
| Warning | `Scanner not connected — plug in the MFS100 scanner` |
| Warning | `Scanner disconnected — reconnect the MFS100 or use Windows lock` |
| Warning | `Scanner error — reconnect the MFS100 or use Windows lock` |
| Warning | `Low-quality read — place your finger flat and cover the scanner` |
| Warning | `Low-quality read — press firmly and try again` |
| Error | `Fingerprint not recognized — try again (2/5)` (counts toward the limit) |
| Success | Match → overlay closes; no success text is left on screen |

Behaviour while locked:

- **Capture loop:** continuously calls the MFS100 `AutoCapture` for the probe; reads below the
  minimum quality are discarded and **not** counted as failed attempts. A capture is matched
  against all enrolled templates via `MatchISO`; any score at or above the match threshold
  unlocks immediately and closes the overlay.
- **Failed attempts:** an unrecognized fingerprint shows the retry message and increments the
  counter. Reaching the limit (default **5**) closes the overlay and falls back to the real
  Windows lock screen via `LockWorkStation`.
- **Scanner missing/disconnected:** the loop waits, keeps the overlay up, and shows the
  warning messages; reconnect resumes capture automatically. `Use Windows lock` is always
  available.
- **Keyboard hook:** installed only while locked. It blocks `Win` alone, all `Win` combinations
  except `Win+L`, `Alt+Tab`, `Alt+Esc`, `Alt+F4`, `Alt+Space`, `Ctrl+Esc`, and
  `Ctrl+Shift+Esc`. `Win+L` is deliberately passed through to the real Windows lock screen as
  a fallback. `Ctrl+Alt+Del` is a secure attention sequence and can never be blocked.
- **Alt+F4 / window close:** ignored while the overlay is active; only a match, the fallback
  button, or the failure limit closes it.
- If no fingerprint is enrolled, locking is refused (no overlay is shown).

### Enrollment wizard

`Enroll Fingerprint…` opens a centered modal dialog (~580×560) with the fingerprint emblem,
heading `Enroll Fingerprint`, prompt, three sample progress dots, status area, and one action
button.

Flow:

1. Prompt: `Place the same finger on the scanner three times. Each read must meet the quality bar.`
2. For each of the 3 samples the status shows
   `Sample 1 of 3 — place your finger on the scanner` (numbered 1–3).
3. A valid capture fills one cyan dot and shows
   `Sample 1 captured (quality 74)` with `Lift your finger, then place the same finger again.`
   for about 1.2 s.
4. Quality/device feedback is shown inline, e.g.:
   - `Sample 1 of 3 — quality 42 is below 60` → press firmly and retry
   - `Sample 1 of 3 — low-quality read` → place finger flat and cover the scanner
   - scanner not connected / disconnected / error → reconnect messaging
5. After 3 samples: `Checking that the three samples match…`. All three pairwise `MatchISO`
   scores must reach the configured threshold.
6. **Mismatch:** `Samples did not match consistently. Clean the scanner, use the same finger,
   and try again.` The button becomes `Try Again`, which restarts from sample 1.
7. **Success:** `Fingerprint enrolled successfully. Choose Lock Now from the tray menu or press
   your RidgeKey hotkey to use it.` The dialog saves the DPAPI-encrypted store and the button
   becomes `Done`.

Controls: while running the button reads `Cancel`; clicking it or pressing `Esc` shows
`Cancelling…` and closes as soon as the current capture call returns. Save failures show
`Could not save the encrypted template.` with details. Up to **3 fingers** can be enrolled,
each as 3 template samples.

### Fingerprint verification dialog

Shown before sensitive tray actions when at least one fingerprint is enrolled: **Exit**,
**Settings**, **Manage Fingerprints**, and adding another fingerprint. It is a modal
560×500 window with the emblem, a context title/prompt, status line, and `Cancel` button.

- Scans continuously; a matching enrolled finger shows `Fingerprint verified.` and proceeds.
- Unrecognized fingers show `Fingerprint not recognized — try again (n/N)`; after the limit the
  dialog says `Too many failed attempts. Close this dialog and try again.` and the button
  changes to `Close`.
- Scanner state/low-quality messages match the lock overlay wording.
- Cancelling or pressing `Esc` stops the loop and closes once the in-flight capture returns;
  the protected action does not run.

### Manage fingerprints dialog

A modal ~500×390 window titled `Enrolled fingerprints`, with the subtitle
`Up to 3 fingers can be enrolled. Delete one to replace it.`

- Each finger is a rounded row showing its label (`Fingerprint 1`, `Fingerprint 2`, …), the
  line `3 encrypted template samples • added 24 Dec 2026`, and a red-tinted `Delete` pill.
- **Delete** asks for confirmation (`Delete "Fingerprint 1"?` with a warning that unlocking
  with it will stop working), then removes the finger and rewrites the encrypted store.
- Removing the last finger leaves `No fingerprints are enrolled yet.` and the next lock attempt
  is refused until a new finger is enrolled.
- `Close` dismisses the dialog.

### Settings dialog

A modal 540×566 dark dialog with numeric fields, a hotkey dropdown, three checkboxes, and
`Reset Defaults`, `Cancel`, `Save` buttons. `Enter` saves, `Esc` cancels. Settings are saved
to `settings.ini`; changes apply to future locks and verifications (autostart and hotkey are
re-applied immediately on save).

| Control | Range / default | Purpose |
|---|---|---|
| Match threshold (MatchISO) | 500–9000, step 100; default **1400** | Higher is stricter. 1400 is the vendor sample value, not yet tuned on this scanner |
| Minimum capture quality | 20–100; default **60** | Reads below this are ignored and not counted as failures |
| Capture timeout (seconds) | 2–30; default **8** | Wait per finger placement attempt |
| Failed attempts before Windows lock | 1–20; default **5** | After this many unrecognized fingerprints, Windows locks |
| Global hotkey | dropdown of the 4 supported hotkeys; default **Ctrl+Alt+Shift+L** | Preferred hotkey; RidgeKey falls back if it is taken |
| Enable the global hotkey | default **on** | Turns global hotkey registration off/on |
| Lock automatically when Windows resumes from sleep | default **off** | Engages the overlay on resume when a finger is enrolled |
| Start RidgeKey when I sign in | default **off** | Per-user startup entry (`RidgeKey.exe --autostart`) |

`Reset Defaults` only reloads the defaults into the form; nothing is written until `Save`.
If saving fails, an error dialog appears and the dialog stays open.

### Notifications and standard messages

- **Balloons:** scanner not connected at startup; saved templates unreadable (a
  `templates.bin.bak` backup is kept); no fingerprints enrolled yet; RidgeKey ready; hotkey
  changed or unavailable; fingerprint enrolled.
- **Message boxes** (title `RidgeKey`): no fingerprint enrolled prompt; maximum of 3 fingers
  reached; no fingerprints to manage; lock overlay could not start; settings save failure;
  missing/failed-to-load Mantra MFS100 SDK (names the expected install path); fatal startup
  error; unhandled UI error (reminds the user they can choose `Use Windows lock` or press
  `Ctrl+Alt+Del`).
- **Single instance:** launching a second copy exits immediately without changing the first.

### Data and logs

| Data | Location | Protection |
|---|---|---|
| Fingerprint templates | `%LOCALAPPDATA%\RidgeKey\templates.bin` | JSON gallery of up to 3 fingers × 3 samples, encrypted with DPAPI `CurrentUser` + app entropy; atomic replace |
| Unreadable-store backup | `%LOCALAPPDATA%\RidgeKey\templates.bin.bak` | Previous/corrupt file preserved for recovery |
| Settings | `%LOCALAPPDATA%\RidgeKey\settings.ini` | Plain INI-style keys (`match_threshold`, `min_quality`, `capture_timeout_seconds`, `max_failed_attempts`, `autostart`, `hotkey_enabled`, `lock_on_resume`, `hotkey`) |
| Logs | `%LOCALAPPDATA%\RidgeKey\logs\ridgekey-YYYYMMDD.log` | Daily, 7-day retention; never logs templates, images, raw data, or passwords |

### Running

Prerequisites and setup: [docs/DEV-SETUP.md](docs/DEV-SETUP.md). With the MFS100 driver and
SDK installed at the default path:

```powershell
dotnet build RidgeKey.sln -c Debug
dotnet test
dotnet run --project src\RidgeKey.App -c Debug
```

Command-line switches:

| Switch | Effect |
|---|---|
| `--autostart` | Quiet startup (warnings only, no "ready" balloon); used by the sign-in entry |
| `--self-test` | Headless hardware smoke test: exit code `0` scanner connected, `2` not connected, `3` exception |

## Notes

- Biometric templates and credentials are stored only on the local machine and are excluded from git.
- Windows lock-screen integration is opt-in; the normal password sign-in remains available as fallback.
- Phase 1 is a privacy/quick-lock overlay, not a security boundary: `Ctrl+Alt+Del` and
  `Win+L` always reach real Windows security, and killing the process removes the overlay.
