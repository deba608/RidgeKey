# RidgeKey — Requirements

Priority: **M** = must, **S** = should, **C** = could.

## 1. Functional — Phase 1 (RidgeKey Lock)

| ID | Pri | Requirement |
|---|---|---|
| FR-1.1 | M | The app runs in the system tray with menu items: Lock Now, Enroll Fingerprint, Settings, Exit. |
| FR-1.2 | M | The user can enroll one fingerprint by capturing 3 samples; enrollment fails if samples do not match each other. |
| FR-1.3 | S | The user can enroll up to 3 fingers and delete any enrolled finger. |
| FR-1.4 | M | Ctrl+Alt+Shift+L (configurable; Ctrl+Alt+L optional) and "Lock Now" show a full-screen overlay covering every monitor. |
| FR-1.5 | M | While locked, Win, Alt+Tab, Alt+F4, Ctrl+Esc and Alt+Esc are blocked. |
| FR-1.6 | M | While locked, the app captures continuously and unlocks when a capture matches an enrolled template at or above the threshold. |
| FR-1.7 | M | A failed match shows a retry message without revealing the score. |
| FR-1.8 | M | After N consecutive failed matches (default 5), the app calls `LockWorkStation` and hides the overlay. |
| FR-1.9 | M | If the scanner is missing or disconnects while locked, the overlay offers "Use Windows lock" which calls `LockWorkStation`. |
| FR-1.10 | S | "Exit" and "Settings" require a fingerprint match when a template is enrolled. |
| FR-1.11 | S | Optional autostart at sign-in. |
| FR-1.12 | S | Optional auto-lock after Windows resumes from sleep. |
| FR-1.13 | C | Optional auto-lock after N minutes of user inactivity. |

## 2. Functional — Phase 2 (Logon integration)

| ID | Pri | Requirement |
|---|---|---|
| FR-2.1 | M | A "RidgeKey" tile appears on the Windows lock screen and sign-in screen. |
| FR-2.2 | M | Selecting the tile (or auto-start, if configured) requests a fingerprint capture from the service. |
| FR-2.3 | M | On match, the provider submits the stored credential and Windows unlocks / signs in. |
| FR-2.4 | M | The standard password provider remains available at all times. |
| FR-2.5 | M | A setup tool stores the user's Windows password, verifying it with `LogonUser` before saving. |
| FR-2.6 | M | When the Windows password changes, fingerprint logon fails safely and the tile prompts to re-run setup. |
| FR-2.7 | M | `uninstall.ps1` removes the provider registration, service, and stored credential. |
| FR-2.8 | S | Service enforces a lockout after N failed verifications within a time window. |
| FR-2.9 | C | Event log entries for successful and failed fingerprint logons. |

## 3. Non-Functional

| ID | Pri | Requirement |
|---|---|---|
| NFR-1 | M | Unlock time from finger placement to overlay hidden ≤ 2 s (median). |
| NFR-2 | M | False accept rate observed in testing: 0 in ≥ 200 impostor attempts. |
| NFR-3 | S | False reject rate ≤ 10% at the chosen threshold. |
| NFR-4 | M | Templates encrypted at rest with DPAPI; never written to logs. |
| NFR-5 | M | No plaintext password stored anywhere. Phase 2 credential is DPAPI LocalMachine-encrypted with SYSTEM/Administrators-only ACL. |
| NFR-6 | M | Idle tray app uses < 1% CPU and < 80 MB RAM. |
| NFR-7 | M | Phase 2 failure (crash, service down, scanner unplugged) never blocks password sign-in. |
| NFR-8 | M | Runs on Windows 11 x64 with the MFS100 SDK as installed (x86, .NET Framework 4.8). |
| NFR-9 | S | Logs rotate daily, keep 7 days. |
| NFR-10 | S | All user-facing errors are actionable ("Scanner not connected — plug in the MFS100"). |

## 4. Constraints

- SDK `MANTRA.MFS100.dll` is x86 / .NET Framework 4.8 → any process that loads it must be x86.
- LogonUI loads credential providers into a 64-bit process → the provider must be x64 native and
  must not load the SDK directly.
- Single user, single machine, local account or Microsoft account with a password.
- The MFS100 is L0; no vendor updates expected (RD Service 1.0.8 is final).

## 5. Assumptions

- The scanner stays plugged into the same USB port most of the time.
- Microsoft account sign-in uses a password (not passwordless-only); otherwise Phase 2 cannot
  serialize a credential.
- The user has local administrator rights for Phase 2 installation.
