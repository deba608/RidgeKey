# RidgeKey

<p align="center">
  <img src="assets/ridgekey-logo.png" alt="RidgeKey logo: cyan fingerprint on a deep navy rounded tile" width="140" height="140">
</p>

<p align="center">
  <b>Unlock your Windows PC with a fingerprint on a Mantra MFS100 USB scanner.</b>
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-22D3EE"></a>
  <img alt="Platform: Windows 10/11" src="https://img.shields.io/badge/platform-Windows%2010%2F11-0D1B2E">
  <img alt=".NET Framework 4.8 x86" src="https://img.shields.io/badge/.NET%20Framework-4.8%20x86-512BD4">
  <img alt="Status: Phase 1 working" src="https://img.shields.io/badge/status-Phase%201%20working-34D399">
</p>

RidgeKey is a small Windows tray app that puts a full-screen lock overlay over every monitor
and removes it when you touch an enrolled finger to a **Mantra MFS100** optical scanner.
Fingerprint templates never leave your machine: they are encrypted with Windows DPAPI for your
user account. No Windows password is stored.

## Features

- **Tray app + global hotkey** — `Ctrl+Alt+Shift+L` (configurable), tray double-click, or *Lock Now*.
- **Multi-monitor lock overlay** — borderless, top-most, rebuilt on display changes.
- **Fingerprint unlock** — continuous capture with ISO template matching (`MatchISO`).
- **Enrollment wizard** — up to 3 fingers, 3 samples each, consistency-checked.
- **Keyboard shortcut blocking** — `Win`, `Alt+Tab`, `Alt+F4`, `Ctrl+Esc` and similar are blocked while locked.
- **Safe fallbacks** — *Use Windows lock* button, `Win+L` pass-through, automatic Windows lock
  after 5 failed matches.
- **Protected actions** — Exit, Settings and Manage require a fingerprint once one is enrolled.
- **Private by design** — DPAPI-encrypted templates, no biometric data or passwords in logs.

## Requirements

| Item | Version |
|---|---|
| OS | Windows 10 / 11 (x64; the app runs as x86) |
| Scanner | Mantra MFS100 (`USB\VID_2C0F&PID_1005`) |
| Driver + SDK | Mantra MFS100 driver package (provides `MANTRA.MFS100.dll` 9.0.2.5) |
| Runtime | .NET Framework 4.8 (built into Windows 10 1903+ and Windows 11) |
| VC++ runtime | Microsoft Visual C++ 2013 Redistributable (x86) |
| Build | .NET SDK 8+ with the .NET Framework 4.8 targeting pack |

The Mantra SDK is **not included** in this repository. The build references it from the driver
install folder (`C:\Program Files\Mantra\MFS100\Driver\MFS100Test`); override with
`-p:MantraSdkDir=<path>`.

## Quick start

```powershell
git clone https://github.com/deba608/RidgeKey.git
cd RidgeKey
dotnet build RidgeKey.sln -c Release
dotnet test
.\src\RidgeKey.App\bin\Release\net48\RidgeKey.exe
```

1. Right-click the tray icon → **Enroll Fingerprint…** and scan the same finger 3 times.
2. Press `Ctrl+Alt+Shift+L` to lock.
3. Touch the enrolled finger to the scanner to unlock.

Full setup and troubleshooting: [docs/DEV-SETUP.md](docs/DEV-SETUP.md).

| Switch | Effect |
|---|---|
| `--autostart` | Quiet startup (warnings only); used by the sign-in entry |
| `--self-test` | Headless scanner check: exit `0` connected, `2` not connected, `3` error |

Tune the match threshold for your scanner and fingers with the calibration tool (exit RidgeKey
first): `dotnet run --project tools\RidgeKey.Calibrate`. See
[docs/TEST-PLAN.md](docs/TEST-PLAN.md) §2.

## Project status

- [x] Planning and design docs
- [x] Phase 1 — RidgeKey Lock: tray app, enrollment, encrypted store, lock overlay, keyboard hook, settings
- [x] Phase 1 — end-to-end fingerprint lock/unlock verified on hardware (MFS100, 2026-12-24)
- [ ] Phase 1 — scanner unplug/replug test while locked (needs hands-on test)
- [ ] Phase 1 - accuracy test and match-threshold calibration (M2) - **skipped by owner** on 2026-12-24; default `1400` remains untuned (calibration tool available)
- [ ] Phase 1 - remaining acceptance cases (scanner unplug/replug, key blocking, 5-failure lockout, displays/power, idle) - see [test record](docs/test-runs/2026-12-24-phase1.md)
- [ ] Phase 2 — Windows sign-in / lock-screen integration (credential provider + verification service)

Roadmap and milestones: [docs/PLAN.md](docs/PLAN.md).

## Security

Phase 1 is a **privacy / quick-lock overlay, not a security boundary**: `Ctrl+Alt+Del` always
reaches Windows security, and ending the process removes the overlay. Use `Win+L` when you need
the real Windows lock. The MFS100 has no liveness detection. Threat model and limitations:
[docs/SECURITY.md](docs/SECURITY.md).

## Data locations

| Data | Path |
|---|---|
| Encrypted templates | `%LOCALAPPDATA%\RidgeKey\templates.bin` |
| Settings | `%LOCALAPPDATA%\RidgeKey\settings.ini` |
| Logs (7 days) | `%LOCALAPPDATA%\RidgeKey\logs\` |

To reset, exit RidgeKey and delete `%LOCALAPPDATA%\RidgeKey\`.

## Documentation

| Document | Contents |
|---|---|
| [PROJECT.md](PROJECT.md) | Hardware IDs, installed software, SDK surface, architecture |
| [docs/UI-GUIDE.md](docs/UI-GUIDE.md) | Logo, UX principles, tray menu, overlay, dialogs, settings, messages |
| [docs/PLAN.md](docs/PLAN.md) | Scope, milestones, schedule |
| [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) | Functional and non-functional requirements |
| [docs/PHASE1-DESIGN.md](docs/PHASE1-DESIGN.md) / [docs/PHASE2-DESIGN.md](docs/PHASE2-DESIGN.md) | Component designs |
| [docs/SECURITY.md](docs/SECURITY.md) | Threat model |
| [docs/TEST-PLAN.md](docs/TEST-PLAN.md) | Test cases and exit criteria |
| [docs/test-runs/2026-12-24-phase1.md](docs/test-runs/2026-12-24-phase1.md) | Phase 1 run record: passed and pending cases, calibration log |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Architecture decision records |

## License

[MIT](LICENSE) © 2026 deba608.

RidgeKey is an independent project and is not affiliated with or endorsed by Mantra Softech.
Mantra, MFS100 and the MFS100 SDK belong to their respective owners and are subject to their
own license terms.
