# RidgeKey — Risk Register

Likelihood / Impact: L = low, M = medium, H = high.

| ID | Risk | L | I | Mitigation | Owner | Status |
|---|---|---|---|---|---|---|
| R1 | SDK (`MANTRA.MFS100.dll`, .NET Framework 4.8) does not load in a modern .NET (net8+/net10) process | H | H | Target `net48` x86 for SDK-hosting projects (ADR-001); verify in M1 smoke test | deba608 | Open |
| R2 | SDK not thread-safe → crashes or hangs | M | M | Single dedicated SDK thread; serialize all calls | deba608 | Open |
| R3 | `MatchISO` scores do not separate genuine vs impostor well | M | H | M2 calibration tool exists but was skipped by owner 2026-12-24: threshold `1400` untuned, FAR unmeasured; re-run calibration before relying on FAR | deba608 | Open |
| R4 | Overlay bypassed via Task Manager | H | M | Accepted (SECURITY.md T1); fallback `LockWorkStation` | deba608 | Accepted |
| R5 | Credential provider bug locks owner out of Windows | M | H | VM-first development, password provider always on, Safe Mode recovery tested first | deba608 | Open |
| R6 | Microsoft account / passwordless sign-in cannot be serialized | M | H | Confirm account has a password before M7; use local password if needed | deba608 | Open |
| R7 | Phase 1 app and Phase 2 service contend for the scanner | M | M | ADR-005: service owns the device in Phase 2; app becomes a client | deba608 | Open |
| R8 | Driver/RD Service break after a Windows feature update | M | M | Keep installers in a safe local folder; document reinstall steps in DEV-SETUP.md | deba608 | Open |
| R9 | MFS100 hardware failure | L | M | Password fallback; scanner is cheap to replace with same model | deba608 | Open |
| R10 | Offline theft of `credential.bin` | L | H | BitLocker; ACLs | deba608 | Open |
| R11 | Biometric data accidentally committed | L | H | `.gitignore`; data stored outside repo; pre-commit check | deba608 | Open |
| R12 | Phase 2 scope larger than estimated (C++ COM, LogonUI debugging) | H | M | Re-plan after M6; base on Microsoft sample; Phase 1 is useful alone | deba608 | Open |

Review the register at every milestone exit.
