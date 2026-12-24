# RidgeKey — Project Details

> Unlock a Windows laptop with a fingerprint on a **Mantra MFS100** scanner.
> Last updated: 2026-12-24

## 1. Overview

RidgeKey is a personal biometric unlock system for Windows built around the Mantra MFS100
fingerprint scanner. It has two deliverables:

| Phase | Deliverable | What it does |
|---|---|---|
| **Phase 1** | RidgeKey Lock (tray app) | Custom full-screen lock overlay, triggered from a tray icon or global hotkey, unlocked by a registered fingerprint. No password is stored. |
| **Phase 2** | Windows logon integration | Credential Provider + background verification service that lets the real Windows sign-in / lock screen be unlocked with a fingerprint. Normal password sign-in remains as fallback. |

## 2. Repository

| Item | Value |
|---|---|
| Local path | `C:\Users\Dev\Desktop\RidgeKey` |
| GitHub | https://github.com/deba608/RidgeKey (**public**, MIT license) |
| Remote | `origin` → `https://github.com/deba608/RidgeKey.git` |
| Default branch | `main` |
| Owner | `deba608` (`pdebashish608@gmail.com`) |

## 3. Target Hardware

| Field | Value |
|---|---|
| Model | Mantra **MFS100** optical fingerprint scanner |
| Connection | USB (USB 2.0) |
| Vendor ID | `2C0F` (Mantra Softech) |
| Product ID | `1005` |
| Hardware ID | `USB\VID_2C0F&PID_1005` |
| Instance ID | `USB\VID_2C0F&PID_1005\8757E22C06B4` |
| Serial number | `8757E22C06B4` |
| USB port | `Port_#0001.Hub_#0001` |
| Device status | `OK` — working properly |
| Device class | USB |

> MFS100 is a legacy **L0** device. UIDAI currently requires L1-certified devices for Aadhaar
> authentication, so Aadhaar-based use may be rejected by the server. Local fingerprint
> capture and matching work normally.

## 4. Installed Software (current laptop state)

### Driver
| Field | Value |
|---|---|
| Package | MFS100Driver 9.2.0.0 (`C:\Users\Dev\Downloads\MFS100Driver_9.2.0.0.exe`) |
| Install path | `C:\Program Files\Mantra\MFS100\Driver\` |
| Driver version | 2.2.5.18 (12-02-2018) |
| Provider | Mantra Softech (I) Pvt Ltd |
| INF | `oem34.inf` (`mfs100.inf`) |
| Service | `MYUSB` |
| Signer | Mantra Softech (India) Pvt Ltd (Authenticode valid) |

Bundled test tool: `C:\Program Files\Mantra\MFS100\Driver\MFS100Test\MANTRA.MFS100.Test.exe`
(contains the SDK, sample data in `FingerData\`, and matching library).

### VC++ prerequisite
- Missing prerequisite fixed: **Microsoft Visual C++ 2013 Redistributable (x86) 12.0.40664**
  (`msvcr120.dll`, `msvcp120.dll` present in `SysWOW64`).

### Mantra RD Service
| Field | Value |
|---|---|
| Package | Mantra RD Service **1.0.8** (Mantra Registered Device Service Production) |
| Install path | `C:\Program Files\Mantra\RDService\MFS100\` |
| Windows service | `MantraAVDM` ("Mantra AVDM") — Running, Automatic, LocalSystem |
| Host process | `MantraAVDMHost.exe` |
| Local endpoints | `https://127.0.0.1:11100`, `https://127.0.0.1:8005` |
| Config | `<Settings env="P" />` |
| Logs | `C:\ProgramData\mantra\crd\log\YYYYMMDDHH.txt` |
| Signature | Mantra Softech (India) Pvt Ltd (Authenticode valid) |

Note: RD Service 1.0.8 is the last build available for MFS100 and was fetched from Mantra's
official download domain (`mantratec.com/Download/Uploads/Setup/MantraRDService_1.0.8.exe`);
the legacy links on `servico.mantratecapp.com` currently return 404.

## 5. SDK Surface

`MANTRA.MFS100.dll` — v9.0.2.5, **x86**, .NET Framework 4.8, public key token `fedab34666068406`
(same folder as the test tool; native helper `MFS100Dll.dll` is x86).

Key API (`MANTRA.MFS100` class):

- `Init()` / `Uninit()` / `IsConnected()` / `GetDeviceInfo()` / `GetSDKVersion()`
- `StartCapture(quality, timeout, showPreview)` with `OnCaptureCompleted` / `OnPreview` events
- `AutoCapture(out FingerData, timeout, showPreview, detectFinger)`
- `MatchISO(probeISO, galleryISO, out score)` and `MatchANSI(probeANSI, galleryANSI, out score)`
- Attachment events: `OnMFS100Attached`, `OnMFS100Detached`

Data objects:
- `DeviceInfo`: `SerialNo`, `Model`, `Make`, `Width`, `Height`
- `FingerData`: `FingerImage`, `Quality`, `Nfiq`, `RawData`, `ISOTemplate`, `ISOImage`,
  `ANSITemplate`, `WSQImage`, `Resolution`, ...

## 6. Development Environment

| Tool | Version / Path |
|---|---|
| OS | Windows 11 Pro 10.0.26300 (64-bit) |
| .NET SDK | 10.0.405 (`C:\Program Files\dotnet\dotnet.exe`) |
| .NET runtimes | Microsoft.NETCore.App 10.0.16, WindowsDesktop.App 10.0.16 |
| Visual Studio Build Tools | 18 (`C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools`) |
| GCC | MSYS2 UCRT64 (`C:\msys64\ucrt64\bin\gcc.exe`) |
| Python | 3.14 (`C:\Python314\python.exe`) |
| Node.js | `C:\Program Files\nodejs\node.exe` |
| Git | 2.55.0.windows.3 |
| GitHub CLI | 2.97.0, logged in as `deba608` (repo scope) |

Architecture note: because the MFS100 SDK is **x86 / .NET Framework 4.8**, Phase 1 targets an
x86 process (or a small x86 capture helper). Phase 2's verification service must host the SDK
in an x86 process.

## 7. Architecture

### Phase 1 — RidgeKey Lock (in progress)

```
RidgeKey.App (WinForms tray app, x86)
 ├─ Tray icon / menu: Lock Now, Enroll Fingerprint, Manage Fingerprints, Settings, Exit
 ├─ Global hotkey: Ctrl+Alt+Shift+L by default (RegisterHotKey; configurable with fallback)
 ├─ Enrollment
 │    ├─ Capture 3 samples via MANTRA.MFS100 SDK
 │    ├─ Verify samples match each other (MatchISO)
 │    └─ Store ISO template encrypted with DPAPI (CurrentUser)
 ├─ Lock overlay
 │    ├─ Borderless TopMost window covering the full virtual screen
 │    ├─ Low-level keyboard hook blocks Win/Alt+Tab/Alt+F4/Ctrl+Esc while locked
 │    ├─ Capture loop → MatchISO against stored template (score ≥ threshold)
 │    └─ Match → hide overlay; mismatch → retry message
 └─ Autostart option in Startup folder (optional)
```

Limitations: Ctrl+Alt+Del always reaches Windows security; Win+L still goes to the Windows
lock screen. No Windows password is stored in Phase 1.

### Phase 2 — Windows logon integration (planned)

```
LogonUI.exe (SYSTEM secure desktop)
 └─ RidgeKey.CredentialProvider (x64 native COM DLL, ICredentialProvider)
      └─ named pipe IPC → RidgeKey.Service (LocalSystem, x86 helper hosting MANTRA SDK)
                            ├─ captures + matches fingerprint template
                            └─ on match, releases stored credential to provider
Provider → KERB_INTERACTIVE_LOGON / MSV1_0 serialization → LSA logon
```

- Windows password (or credential) must be stored reversibly, encrypted with DPAPI
  (**LocalMachine** scope, ACL-locked to SYSTEM/Administrators) because the credential
  provider runs on the secure desktop as SYSTEM.
- The standard password credential provider stays enabled as fallback.
- Registration: CLSID as an inproc COM server + entry under
  `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\Credential Providers`.
- Risk is contained: removing the registry key / uninstalling DLL restores default behaviour;
  testing must keep the password fallback usable.

## 8. Security Model

- Biometric templates are stored only locally under `%LOCALAPPDATA%\RidgeKey\`, DPAPI-encrypted.
- No plaintext password is stored in Phase 1.
- Phase 2 stores a reversible credential by necessity; protected with machine-scope DPAPI and
  restricted NTFS ACLs. Administrators/SYSTEM can still recover it — document this trade-off.
- Match threshold chosen conservatively; false-accept is the primary risk of biometric unlock.
- Logs must never contain templates, images, or passwords.

## 9. Data Locations

| Data | Path |
|---|---|
| Template + settings | `%LOCALAPPDATA%\RidgeKey\` (`templates.bin`, `settings.ini`) |
| App logs | `%LOCALAPPDATA%\RidgeKey\logs\ridgekey-YYYYMMDD.log` |
| Calibration scores | `%LOCALAPPDATA%\RidgeKey\calibration\calibration-*.csv` (local only, never committed) |
| Phase 2 credential blob | `%PROGRAMDATA%\RidgeKey\` (planned) |
| Mantra RD logs | `C:\ProgramData\mantra\crd\log\` |

## 10. Roadmap

Detailed milestones (M0–M9), schedule and definition of done: [docs/PLAN.md](docs/PLAN.md).

- [x] Project folder + git local repo + GitHub repo (public, MIT)
- [x] Hardware driver + VC++ 2013 x86 runtime + RD Service 1.0.8 installed
- [x] Phase 1: scaffold solution and implement RidgeKey Lock
- [x] Phase 1: enrollment + DPAPI storage (code + unit tests)
- [x] Phase 1: lock overlay, hotkey, capture/match loop (code; SDK self-test passes)
- [x] Phase 1: unlock flow verified on this laptop (2026-12-24: lock, wrong-finger retry, fingerprint unlock, Use Windows lock, single instance; tagged `v0.1.0`, source now at `0.2.0`)
- [x] Phase 1: macOS-style UI refresh (`feat/macos-ui` merged into `main`)
- [ ] Phase 1: accuracy test + match-threshold calibration (M2) - skipped by owner 2026-12-24; threshold `1400` stays untuned and FAR is unmeasured
- [ ] Phase 1: scanner unplug/replug test (TC-1.12/1.13) and remaining TC-1.x (key blocking, 5-failure fallback, displays/power, idle) - progress in [docs/test-runs/2026-12-24-phase1.md](docs/test-runs/2026-12-24-phase1.md)
- [x] Phase 2 M6: verification service `RidgeKey.Service` (x86, named pipes with ACLs, enroll/verify, lockout; 54 unit/pipe tests, console host). Not installed; hardware smoke test via `--console` still open
- [x] Phase 2 M7: C++ x64 Credential Provider written (`src/RidgeKey.CredentialProvider/`, CLSID `{48D1F75E-9B8F-4FBA-BEF3-982D357E6D38}`, ADR-012, ADR-013); 11 native tests pass with a fake LogonUI and service
- [ ] Phase 2 M7: MSVC build (requires MSVC x64 + Windows 11 SDK), tile image, and VM test with the real LogonUI
- [x] Phase 2 M8: `scripts/install.ps1`, `scripts/uninstall.ps1`, and [docs/RECOVERY.md](docs/RECOVERY.md) drafted & `-WhatIf` verified (not installed)
- [x] Phase 2 M8: `RidgeKey.Setup.exe` (fingerprint, password check and storage; ADR-014), tested with a fake scanner
- [ ] Phase 2 M8: real install/uninstall, setup with a real password, and Safe Mode recovery test
- [ ] Phase 2 M9: end-to-end lock-screen test and `v1.0.0` release

## 11. Git Conventions

- Conventional Commits (`feat:`, `fix:`, `chore:`, `docs:`, `refactor:`).
- Never commit biometric data, credentials, `bin/`, `obj/`, `publish/`, `.vs/`, or logs
  (enforced in `.gitignore`).
