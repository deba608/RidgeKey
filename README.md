# RidgeKey

<p align="center">
  <img src="assets/ridgekey-logo.png" alt="RidgeKey logo: cyan fingerprint on a deep navy rounded tile" width="140" height="140">
</p>

<p align="center">
  <b>Unlock your Windows PC with a fingerprint on a Mantra MFS100 USB scanner.</b>
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-22D3EE"></a>
  <img alt="Version: 0.2.0" src="https://img.shields.io/badge/version-0.2.0-0EA5E9">
  <img alt="Platform: Windows 10/11" src="https://img.shields.io/badge/platform-Windows%2010%2F11-0D1B2E">
  <img alt=".NET Framework 4.8 x86" src="https://img.shields.io/badge/.NET%20Framework-4.8%20x86-512BD4">
  <img alt="Status: Phase 2 in progress" src="https://img.shields.io/badge/status-Phase%202%20in%20progress-34D399">
</p>

RidgeKey is a small Windows tray app that puts a full-screen lock overlay over every monitor
and removes it when you touch an enrolled finger to a **Mantra MFS100** optical scanner.
Fingerprint templates never leave your machine: they are encrypted with Windows DPAPI for your
user account. The Windows password used for Credential Provider sign-in is stored with DPAPI
encryption and can be removed at any time.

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
- [x] Phase 1 — end-to-end fingerprint lock/unlock verified on hardware (MFS100, 2026-12-24; tagged [`v0.1.0`](https://github.com/deba608/RidgeKey/releases/tag/v0.1.0))
- [x] Phase 1 — macOS-style UI refresh (`feat/macos-ui` merged into `main`)
- [ ] Phase 1 — scanner unplug/replug test while locked (needs hands-on test)
- [ ] Phase 1 — accuracy test and match-threshold calibration (M2) — **skipped by owner** on 2026-12-24; default `1400` remains untuned (calibration tool available)
- [ ] Phase 1 — remaining acceptance cases (scanner unplug/replug, key blocking, 5-failure lockout, displays/power, idle) — see [test record](docs/test-runs/2026-12-24-phase1.md)
- [x] Phase 2 (M6) — `RidgeKey.Service` built and unit-tested (54 tests; console host only, not installed)
- [ ] Phase 2 (M6) — enroll/verify hardware smoke test over the named pipe
- [x] Phase 2 (M7) — C++ x64 Credential Provider written and tested against a fake lock screen and service (11 native tests; ADR-012, ADR-013)
- [ ] Phase 2 (M7) — MSVC build (needs MSVC x64 + Windows 11 SDK), tile image, and test on a real lock screen in a VM
- [x] Phase 2 (M8) — `scripts/install.ps1`, `scripts/uninstall.ps1`, and [docs/RECOVERY.md](docs/RECOVERY.md) drafted & `-WhatIf` verified (not installed)
- [x] Phase 2 (M8) — `RidgeKey.Setup.exe` adds a sign-in fingerprint and checks and stores the Windows password (tested with a fake scanner; not used with the installed service yet)
- [ ] Phase 2 (M8) — real install/uninstall and Safe Mode recovery test in a VM
- [ ] Phase 2 (M9) — end-to-end lock-screen test and `v1.0.0` release

Roadmap and milestones: [docs/PLAN.md](docs/PLAN.md).

## Phase 2 scripts (preview)

`scripts/install.ps1` and `scripts/uninstall.ps1` manage `RidgeKeyService`, `RidgeKey.Setup.exe` and
`RidgeKey.CredentialProvider.dll`. You can preview actions safely without Administrator rights:

```powershell
.\scripts\install.ps1 -WhatIf
.\scripts\uninstall.ps1 -WhatIf
```

> **Not ready to install.** The provider has never run in the real Windows lock screen, and the
> service and setup tool have never been installed.

Always review [docs/RECOVERY.md](docs/RECOVERY.md) (Safe Mode rollback) and test in a VM before
registering a Credential Provider on your primary machine.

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
| [docs/RECOVERY.md](docs/RECOVERY.md) | Phase 2 uninstall & Safe Mode recovery guide |
| [src/RidgeKey.CredentialProvider/README.md](src/RidgeKey.CredentialProvider/README.md) | M7 C++ Credential Provider build & install notes |
| [docs/SECURITY.md](docs/SECURITY.md) | Threat model |
| [docs/TEST-PLAN.md](docs/TEST-PLAN.md) | Test cases and exit criteria |
| [docs/test-runs/2026-12-24-phase1.md](docs/test-runs/2026-12-24-phase1.md) | Phase 1 run record: passed and pending cases, calibration log |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Architecture decision records |

## License

[MIT](LICENSE) © 2026 deba608.

RidgeKey is an independent project and is not affiliated with or endorsed by Mantra Softech.
Mantra, MFS100 and the MFS100 SDK belong to their respective owners and are subject to their
own license terms.
