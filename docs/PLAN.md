# RidgeKey — Project Plan

> Status: Phase 1 implemented; fingerprint lock/unlock, wrong-finger retry, `Use Windows lock`,
> and single-instance behaviour verified on hardware (see
> [test-runs/2026-12-24-phase1.md](test-runs/2026-12-24-phase1.md)). Accuracy calibration (M2) was
> skipped by owner decision on 2026-12-24 (`1400` remains untuned). Pending: scanner replug test
> and remaining Phase 1 test cases. Phase 2 started before those were closed (owner decision):
> M6 `RidgeKey.Service` is built and unit-tested (console host only; not installed, and the
> enroll/verify-over-IPC hardware smoke test is still open). M7 is written but not built with MSVC
> or run in the real lock screen, and M8 still lacks the setup tool, so M9 has not started. Last updated: 2026-12-24.

## 1. Goal

Unlock a personal Windows 11 laptop with a fingerprint on a Mantra MFS100 USB scanner, without
weakening normal Windows sign-in.

## 2. Scope

### In scope
- **Phase 1 — RidgeKey Lock:** tray app with a custom full-screen lock overlay, unlocked by a
  registered fingerprint. Enrollment, encrypted template storage, hotkey, autostart.
- **Phase 2 — Logon integration:** a Windows Credential Provider plus a local verification
  service, so the real lock screen / sign-in screen accepts a fingerprint. Password stays as
  fallback.
- Install / uninstall scripts and recovery instructions.

### Out of scope
- Aadhaar / UIDAI authentication (MFS100 is an L0 device; see PROJECT.md §3).
- Multiple users, domain-joined machines, remote/RDP logon.
- Scanners other than the MFS100.
- Windows Hello biometric framework (WBF) driver development.

## 3. Deliverables

| ID | Deliverable | Phase |
|---|---|---|
| D1 | `RidgeKey.sln` with `RidgeKey.Core`, `RidgeKey.App`, test project | 1 |
| D2 | Enrollment flow + DPAPI template store | 1 |
| D3 | Lock overlay + hotkey + capture/match loop | 1 |
| D4 | Settings, autostart, logging | 1 |
| D5 | `RidgeKey.Service` (x86, LocalSystem) with named-pipe API | 2 |
| D6 | `RidgeKey.CredentialProvider` (x64 native COM DLL) | 2 |
| D7 | `install.ps1` / `uninstall.ps1` + recovery guide | 2 |
| D8 | Updated docs, test report per milestone | 1–2 |

## 4. Milestones

| # | Milestone | Exit criteria | Depends on |
|---|---|---|---|
| M0 | Environment ready | Driver, VC++ 2013 x86, RD Service installed; repo created | — |
| M1 | Solution scaffold | Solution builds x86; SDK reference loads; `IsConnected()` returns true from a console smoke test | M0 |
| M2 | Capture + match spike | Capture ISO template; same-finger match score and different-finger score logged for ≥ 20 trials | M1 |
| M3 | Enrollment | 3-sample enrollment, cross-match check, DPAPI-encrypted store, re-enroll and delete | M2 |
| M4 | Lock overlay | Tray menu, Ctrl+Alt+Shift+L, multi-monitor overlay, keyboard hook, fingerprint unlock | M3 |
| M5 | Phase 1 hardening | Settings UI, autostart, logging, device unplug/replug, sleep/resume handled; Phase 1 test plan passes | M4 |
| M6 | Verification service | Service hosts SDK, pipe API with ACL, enroll/verify over IPC | M5 |
| M7 | Credential provider | Tile on lock screen, triggers verify, serializes credential, password fallback works | M6 |
| M8 | Install + recovery | Scripts install/uninstall cleanly; Safe Mode recovery verified | M7 |
| M9 | Phase 2 release | Phase 2 test plan passes on this laptop; docs updated | M8 |

M6 status (2026-12-24): code and 54 unit/pipe tests done (ADR-008 to ADR-011). Open: hardware
smoke test of enroll and verify over the pipe with the console host
([DEV-SETUP.md](DEV-SETUP.md) §6). The service is not installed or registered on the laptop.

M8 status (2026-12-24): `scripts/install.ps1`, `scripts/uninstall.ps1`, and
[RECOVERY.md](RECOVERY.md) drafted and dry-run verified with `-WhatIf`. Not executed on the
laptop yet. Open: `RidgeKey.Setup.exe`, a real install and uninstall, and the Safe Mode recovery test.
Known issue: `install.ps1` run from Windows PowerShell 5.1 registers the service path without
quotes; use PowerShell 7 until that is fixed.

M7 status (2026-12-24): the provider in `src/RidgeKey.CredentialProvider/` (ADR-012, ADR-013)
compiles with MinGW g++ and passes 11 native tests against a fake LogonUI and a fake service
(`scripts/test-provider.ps1`). **Not yet built with MSVC** (this laptop is missing `cl.exe` and the
Windows SDK) and **not yet loaded by the real LogonUI**. Open: MSVC build, VM test (TC-2.1 to
TC-2.3), tile image, and `RidgeKey.Setup.exe` (PHASE2-DESIGN.md §5), without which no password can
be stored.

## 5. Work Breakdown

### Phase 1
1. **Scaffold (M1)**
   - Create solution and projects (see [DECISIONS.md](DECISIONS.md) ADR-001 for target framework).
   - Reference `MANTRA.MFS100.dll` from a `lib/` path that is git-ignored or loaded from the
     Mantra install folder at runtime (ADR-004).
   - Console smoke test: `Init`, `GetDeviceInfo`, `Uninit`.
2. **Spike (M2)**
   - Measure capture time, quality/NFIQ values, `MatchISO` score distribution.
   - Pick initial match threshold and minimum capture quality; record in DECISIONS.md.
3. **Enrollment (M3)**
   - `IFingerprintDevice` wrapper over the SDK (testable, mockable).
   - `TemplateStore` with DPAPI CurrentUser + optional entropy.
   - Enrollment wizard: 3 captures, pairwise match, save.
4. **Lock (M4)**
   - Tray icon and menu; `RegisterHotKey` for Ctrl+Alt+Shift+L (configurable, with fallback candidates).
   - One overlay form per monitor, TopMost, borderless.
   - `WH_KEYBOARD_LL` hook active only while locked.
   - Background capture loop with cancellation and retry message.
5. **Hardening (M5)**
   - Settings: threshold, quality, timeout, hotkey, autostart.
   - Logging without biometric data.
   - Device attach/detach events; power events (`SystemEvents.PowerModeChanged`).
   - Lockout after N failed matches → Windows lock (`LockWorkStation`).

### Phase 2
6. **Service (M6)** — Windows service, x86 host for SDK, named pipe with SYSTEM-only ACL,
   request/response protocol, rate limiting. Built as `src/RidgeKey.Service` with tests in
   `tests/RidgeKey.Service.Tests`; protocol in ADR-008, logon store in ADR-009, console host in
   ADR-010, lockout in ADR-011. Not installed or registered (that is M8).
7. **Credential provider (M7)** — C++ COM DLL implementing `ICredentialProvider` and
   `ICredentialProviderCredential`; based on the Microsoft V2 sample; calls the service,
   serializes `KERB_INTERACTIVE_UNLOCK_LOGON`.
8. **Install + recovery (M8)** — registry registration, service install, credential setup
   tool, uninstall, documented Safe Mode rollback.
9. **Release (M9)** — full test pass, docs update, tag `v1.0.0`.

## 6. Schedule (estimate, part-time)

| Week | Work |
|---|---|
| 1 | M1 scaffold, M2 spike |
| 2 | M3 enrollment |
| 3 | M4 lock overlay |
| 4 | M5 hardening, Phase 1 test pass, tag `v0.1.0` |
| 5–6 | M6 service |
| 7–8 | M7 credential provider |
| 9 | M8 install/recovery |
| 10 | M9 Phase 2 test pass, tag `v1.0.0` |

Estimates assume evenings/weekends. Phase 2 is the riskiest part; re-plan after M6.

## 7. Definition of Done (per milestone)

- Code builds with no warnings treated as errors in the release configuration.
- Unit tests pass; relevant manual test cases in [TEST-PLAN.md](TEST-PLAN.md) pass.
- No biometric data, credentials, or logs committed.
- Docs updated (PROJECT.md roadmap, DECISIONS.md if a decision was made).
- Committed with Conventional Commits; milestone tagged where noted.

## 8. Branching and Releases

- `main` stays buildable. Work on `feat/<milestone>-<topic>` branches, merge via PR.
- Tags: `v0.1.0` (Phase 1), `v1.0.0` (Phase 2).
- Phase 2 binaries are never installed on the laptop without a tested uninstall path.
