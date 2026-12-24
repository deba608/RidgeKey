> Current Phase 1 run record: [test-runs/2026-12-24-phase1.md](test-runs/2026-12-24-phase1.md).

# RidgeKey — Test Plan

## 1. Strategy

| Level | Scope | Tooling |
|---|---|---|
| Unit | `RidgeKey.Core`: Matcher, TemplateStore, settings, lock state machine | xUnit/MSTest with fake `IFingerprintDevice` |
| Integration | Real MFS100 via `Mfs100Device`; service pipe protocol | Test console in `tools/`, manual run (hardware required) |
| Manual / E2E | Tray app, overlay, lock screen | Test cases below on this laptop |
| Biometric accuracy | FAR/FRR at chosen threshold | `tools/RidgeKey.Calibrate`, recorded results |
| Phase 2 sandbox | Credential provider with mock service | Hyper-V Windows 11 VM |

CI (optional, GitHub Actions `windows-latest`): build + unit tests only. Hardware tests are local.

## 2. Biometric Accuracy Test (M2, repeated at M5)

- **Genuine:** enrolled finger, 50 attempts across varied placement, pressure, dry/moist skin.
- **Impostor:** 200 attempts with other fingers (all 9 other fingers of the user, plus other
  people if available).
- Record per-attempt score and quality in a local CSV (not committed).
- Choose threshold with 0 impostor accepts and FRR ≤ 10%. If impossible, prefer 0 FAR and
  record the FRR.
- Status: **skipped by owner decision on 2026-12-24** — lock/unlock was confirmed working on the
  laptop and the owner chose not to run the accuracy test. `1400` therefore remains an untuned
  vendor default and FAR/FRR are unmeasured; record the outcome in
  [test-runs/2026-12-24-phase1.md](test-runs/2026-12-24-phase1.md). Re-run with the calibration
  tool below whenever the threshold needs to be validated or tuned.

### Running the calibration tool

`tools/RidgeKey.Calibrate` automates this test. Exit RidgeKey first (the tool needs the scanner),
then run:

```powershell
dotnet run --project tools\RidgeKey.Calibrate -- --genuine 50 --impostor 200
```

- Step 1 records the best `MatchISO` score of each genuine attempt against all enrolled
  templates; step 2 does the same for non-enrolled fingers. Reads below `min_quality` are not
  counted. `Ctrl+C` stops early and reports what was recorded.
- Every accepted read is appended and flushed immediately to
  `%LOCALAPPDATA%\RidgeKey\calibration\calibration-YYYYMMDD-HHMMSS.csv`, so closing the window
  never loses progress. Scores are never written to the repo or the app log.
- `--resume` loads the most recent CSV and continues it. Use it to run the test in stages, e.g.
  `--genuine 50 --impostor 50` for a first pass, then `--resume --genuine 50 --impostor 200`
  to add the remaining impostor attempts to the same file (assumes the same enrollment).
- The recommendation (`ThresholdAdvisor`) is the highest impostor score plus a margin of
  `max(200, 10%)`, rounded up to a multiple of 100 and clamped to 500–9000. It needs at least
  20 genuine and 50 impostor attempts. 50 impostor attempts is the minimum for a
  recommendation; 200 is the full accuracy-test target (zero observed false accepts in 200
  attempts bounds the false-accept rate to roughly 1.5% at 95% confidence). The tool offers to
  save the threshold to `settings.ini` only when it gives zero false accepts.

## 3. Phase 1 Test Cases

| ID | Case | Expected |
|---|---|---|
| TC-1.1 | Start app with scanner connected | Tray icon appears; no errors |
| TC-1.2 | Start app with scanner unplugged | Tray icon with warning tooltip |
| TC-1.3 | Second app instance | Exits immediately; first instance unaffected |
| TC-1.4 | Enroll with 3 matching samples | Success; `templates.bin` created, not human-readable |
| TC-1.5 | Enroll with mismatched samples | Enrollment rejected with message |
| TC-1.6 | Lock via Ctrl+Alt+Shift+L | Overlay on all monitors |
| TC-1.6a | Hotkey registration when preferred one is taken | Logs warning, registers next candidate, tray balloon notice |
| TC-1.7 | Lock with no template enrolled | Enrollment prompt, no overlay |
| TC-1.8 | Unlock with enrolled finger | Overlay closes ≤ 2 s |
| TC-1.9 | Wrong finger | Retry message; overlay stays |
| TC-1.10 | 5 wrong attempts | `LockWorkStation` called; Windows lock screen shown |
| TC-1.11 | Press Win, Alt+Tab, Alt+F4, Ctrl+Esc while locked | Blocked |
| TC-1.12 | Unplug scanner while locked | Status message; "Use Windows lock" works |
| TC-1.13 | Replug scanner while locked | Capture resumes; unlock works |
| TC-1.14 | Connect/disconnect external monitor while locked | Overlay covers new layout |
| TC-1.15 | Sleep → resume with `lockOnResume=true` | Overlay shown after resume |
| TC-1.16 | Corrupt `templates.bin` | Treated as not enrolled; `.bak` kept |
| TC-1.17 | Copy `templates.bin` to another Windows user | Cannot be decrypted |
| TC-1.18 | Inspect logs after full session | No templates, images or scores at Info level |
| TC-1.19 | Idle 1 hour | CPU < 1%, RAM < 80 MB |

## 4. Phase 2 Test Cases

| ID | Case | Expected |
|---|---|---|
| TC-2.1 | VM: install with mock service | RidgeKey tile on lock screen; mock match unlocks |
| TC-2.2 | VM: stop mock service, lock | Tile shows error; password tile works |
| TC-2.3 | VM: provider DLL deleted while registered | LogonUI shows other providers; password works |
| TC-2.4 | Laptop: setup with correct password | Credential stored; `credential.bin` ACL is SYSTEM-only |
| TC-2.5 | Setup with wrong password | Rejected by `LogonUser` check |
| TC-2.6 | Win+L → RidgeKey tile → enrolled finger | Desktop unlocked |
| TC-2.7 | Reboot → sign-in via fingerprint | Signed in |
| TC-2.8 | Wrong finger ×5 | `locked_out`; password tile still works |
| TC-2.9 | Safe Mode recovery procedure | Provider not loaded; uninstall succeeds; normal boot clean |
| TC-2.10 | Change Windows password, then fingerprint | Fails safely; tile says re-run setup |
| TC-2.11 | Non-SYSTEM process opens `RidgeKey.Verify` pipe | Access denied |
| TC-2.12 | `uninstall.ps1` | Registry keys, service, files removed; lock screen default |
| TC-2.13 | Scanner unplugged at lock screen | Tile shows "Scanner not connected"; password works |

## 5. Exit Criteria

- **Phase 1 (`v0.1.0`):** all TC-1.x pass; accuracy test meets NFR-2; no open High risks in RISKS.md.
- **Phase 2 (`v1.0.0`):** all TC-2.x pass, TC-2.9 passed **before** TC-2.4; BitLocker state documented.

## 6. Test Records

Record each run in `docs/test-runs/YYYY-MM-DD-<milestone>.md` (date, build commit, pass/fail per
case, notes). Do not include biometric data or scores tied to identities of other people.
Current record: [test-runs/2026-12-24-phase1.md](test-runs/2026-12-24-phase1.md).
