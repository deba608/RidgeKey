# RidgeKey — Security Model and Threat Model

## 1. Security Goals

1. Biometric templates never leave the machine and are encrypted at rest.
2. RidgeKey never makes normal Windows sign-in weaker or unavailable.
3. Phase 1 is a **privacy screen**, not a security boundary. Phase 2 is a real logon method and
   must be at least as hard to bypass as the password it stores.

## 2. Assets

| Asset | Where | Sensitivity |
|---|---|---|
| Fingerprint templates (ISO) | `%LOCALAPPDATA%\RidgeKey\templates.bin`, `%PROGRAMDATA%\RidgeKey\logon-templates.bin` | High — biometric, cannot be rotated |
| Windows password (Phase 2) | `%PROGRAMDATA%\RidgeKey\credential.bin` | Critical |
| Settings | `%LOCALAPPDATA%\RidgeKey\settings.ini` | Low (threshold tampering matters — see T5) |
| Logs | `...\RidgeKey\logs\` | Low, must not contain the above |

## 3. Threats

| ID | Threat | Phase | Mitigation | Residual risk |
|---|---|---|---|---|
| T1 | Attacker at the keyboard bypasses overlay with Ctrl+Alt+Del → Task Manager → kill app | 1 | Cannot be prevented in user mode. Document. Optional: lock with `LockWorkStation` after N failures | **Accepted.** Phase 1 is not a security boundary |
| T2 | Attacker uses Win+L / Ctrl+Alt+Del → Switch user | 1 | Falls to Windows lock screen, still protected by password | Low |
| T3 | Spoofed fingerprint (gummy/latent print) | 1, 2 | Conservative threshold; MFS100 has no liveness detection | **Medium**, inherent to L0 optical sensor |
| T4 | Template theft by malware running as the user | 1 | DPAPI CurrentUser — malware as the same user *can* unprotect | Medium; template alone does not unlock anything without the app |
| T5 | Malware lowers `matchThreshold` in settings to accept any finger | 1, 2 | Phase 1: same-user malware already owns the session. Phase 2: service reads threshold from `%PROGRAMDATA%` (admin-only ACL), not user settings | Low |
| T6 | Local process connects to the verify pipe and requests the password | 2 | Pipe ACL SYSTEM-only + client image check (`LogonUI.exe`) | Low |
| T7 | Admin/SYSTEM reads `credential.bin` | 2 | DPAPI LocalMachine is decryptable by any admin/SYSTEM code | **Accepted.** Admin already owns the machine |
| T8 | Offline attack: disk removed, DPAPI LocalMachine blob decrypted with SYSTEM hive keys | 2 | Enable **BitLocker** on the OS volume (strongly recommended) | Medium without BitLocker, Low with it |
| T9 | Brute force: repeated attempts with many fingers | 1, 2 | Phase 1 fallback after N failures; Phase 2 service lockout 5/5 min → 15 min | Low |
| T10 | Credential provider crash / hang blocks sign-in | 2 | Password provider stays enabled; timeouts; Safe Mode recovery | Low |
| T11 | Malicious DLL replaces provider | 2 | Install to `C:\Program Files\RidgeKey\` (admin-only write); optionally sign the DLL | Low |
| T12 | Secrets leak via logs, crash dumps, or git | all | Logging rules; `.gitignore`; zero password buffers; disable full dumps for the service | Low |
| T13 | Another process creates the verify pipe first and poses as the service | 2 | The provider checks that the server is the running `RidgeKeyService` and connects at identification level (ADR-013) | Low |

## 4. Controls Checklist

- [ ] DPAPI with app-specific entropy for every stored blob.
- [ ] NTFS ACLs set by installer on `%PROGRAMDATA%\RidgeKey\` (SYSTEM full, Administrators full, Users none).
- [ ] Pipe ACL + client process check.
- [ ] Lockout in Phase 1 (fallback lock) and Phase 2 (service).
- [ ] No secrets or templates in logs; scores only at Debug level.
- [ ] Password buffers zeroed after use (C++ `SecureZeroMemory`, C# avoid `string` where possible, clear `byte[]`).
- [ ] Password provider never filtered (no `ICredentialProviderFilter` that hides it).
- [ ] BitLocker recommended in install docs.
- [ ] Uninstall removes all stored data.

## 5. Known Limitations (user-facing)

- Phase 1 can be closed via Task Manager by anyone at the keyboard; use Win+L for real security.
- The MFS100 has no liveness detection; a good fake fingerprint may be accepted.
- An administrator on this machine can recover the stored Windows password in Phase 2.
- After a Windows password change, fingerprint logon stops until setup is re-run.

## 6. Reporting

This is a personal open-source project. Report security issues privately through
**Security → Report a vulnerability** (GitHub private vulnerability reporting) on
https://github.com/deba608/RidgeKey, not in public issues.
