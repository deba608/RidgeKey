# RidgeKey — Architecture Decision Records

Format: context → decision → consequences. Status: Proposed, Accepted, Superseded.

## ADR-001: Target .NET Framework 4.8 x86 for SDK-hosting projects

- **Status:** Accepted (solution builds and SDK smoke test passes on `net48` x86)
- **Context:** `MANTRA.MFS100.dll` is a .NET Framework 4.8 x86 assembly with a native x86
  helper. Loading .NET Framework assemblies into .NET 8+/10 sometimes works but is unsupported
  and fails on APIs removed from modern .NET.
- **Decision:** `RidgeKey.Core`, `RidgeKey.App`, `RidgeKey.Service` and `RidgeKey.Setup` target
  `net48` with `PlatformTarget=x86`, built with SDK-style projects and the .NET 10 SDK.
  Fallback if M1 shows the SDK works on `net10.0-windows` x86: re-evaluate.
- **Consequences:** C# language version capped unless `LangVersion` is raised (safe for
  syntax-only features). No modern .NET runtime features. One runtime (.NET Framework 4.8 is
  built into Windows 11), so no runtime install needed.

## ADR-002: WinForms for Phase 1 UI

- **Status:** Accepted
- **Context:** Need tray icon, borderless full-screen forms, Win32 hooks. Small UI.
- **Decision:** WinForms.
- **Consequences:** Simple interop with `RegisterHotKey` / `SetWindowsHookEx`; plain look is
  acceptable.

## ADR-003: Store templates with DPAPI, not a custom crypto scheme

- **Status:** Accepted
- **Context:** Need encryption at rest bound to the user/machine without managing keys.
- **Decision:** `ProtectedData` with app-specific entropy. CurrentUser scope for Phase 1;
  LocalMachine scope + ACLs for Phase 2.
- **Consequences:** Same-user malware (Phase 1) or admins (Phase 2) can decrypt. Documented in
  SECURITY.md.

## ADR-004: Reference the Mantra SDK from its install folder, do not commit it

- **Status:** Accepted
- **Context:** Vendor binary with unclear redistribution terms; repo is public, so it must stay
  clean.
- **Decision:** MSBuild property `MantraSdkDir` defaulting to
  `C:\Program Files\Mantra\MFS100\Driver\MFS100Test`; reference with `Private=true` so it is
  copied to output.
- **Consequences:** Building requires the driver package installed. CI can only build with a
  stub or skip SDK projects.

## ADR-005: In Phase 2 the service owns the scanner

- **Status:** Accepted (M6, 2026-12-24)
- **Context:** Only one process can use the MFS100 at a time. Phase 1 app and Phase 2 service
  both need it.
- **Decision:** When Phase 2 is installed, the tray app talks to the service over a user pipe
  for capture/match instead of loading the SDK itself. Until that user pipe exists, the service
  opens the SDK (`Mfs100Device`) only for the length of one operation (status, capture, match)
  and disposes it afterwards, so it does not hold the scanner while idle. Only one scanner
  operation runs at a time; a concurrent request gets `busy`.
- **Consequences:** `IFingerprintDevice` gets a second implementation (`ServiceDevice`). The user
  pipe must not expose the credential. The user pipe and `ServiceDevice` are not built in M6;
  until they are, a scan by the tray app and one by the service can collide, and the service
  reports `nodevice` or a capture error. Whether two processes can `Init()` the MFS100 at the
  same time is not yet tested on the hardware.

## ADR-006: Credential provider based on Microsoft V2 sample, C++ x64

- **Status:** Accepted
- **Context:** LogonUI is a 64-bit native process; managed credential providers are
  unsupported and fragile.
- **Decision:** Native C++ DLL from the Windows SDK V2 sample; no SDK loading inside LogonUI.
- **Consequences:** Two languages in the repo; the provider stays thin and delegates biometric
  work to the service.

## ADR-007: Default global hotkey is Ctrl+Alt+Shift+L

- **Status:** Accepted
- **Context:** `RegisterHotKey(Ctrl+Alt+L)` failed with Win32 error 1409 (hotkey already
  registered) on the target laptop. AMD Radeon software uses Ctrl+Alt+L for performance
  logging; Ctrl+Alt+K, Ctrl+Alt+Shift+L and Ctrl+Shift+L registered successfully in a probe.
- **Decision:** Default `hotkey` is `Ctrl+Alt+Shift+L`. Supported options are
  `Ctrl+Alt+Shift+L`, `Ctrl+Alt+K`, `Ctrl+Alt+Shift+K`, `Ctrl+Alt+L` (user-selectable in
  Settings). If the preferred choice is taken, try the remaining options in order and show a
  tray notice; `Lock Now` in the tray menu always works regardless of hotkey state.
- **Consequences:** Users coming from the original design must use the new default. The tray
  menu displays the active hotkey. No dependence on AMD or AutoHotkey software.

## ADR-008: Service pipe protocol (M6)

- **Status:** Accepted (M6, 2026-12-24)
- **Context:** PHASE2-DESIGN.md §3 defines the verify pipe ops (`status`, `verify`, `cancel`, and
  `invalidate` in §6) and "length-prefixed JSON" without the frame layout. §5 says enrollment runs
  "via the service" over the setup pipe without listing ops.
- **Decision:**
  - Frame: 4-byte little-endian payload length, then UTF-8 JSON. Frames over 16 KiB, zero or
    negative lengths and malformed JSON get `bad_request` and the connection closes.
  - Two pipes. `\\.\pipe\RidgeKey.Verify` (SYSTEM only, client image must be
    `%SystemRoot%\System32\LogonUI.exe`): `status`, `verify`, `cancel`, `invalidate`.
    `\\.\pipe\RidgeKey.Setup` (SYSTEM + elevated Administrators): `status`, `cancel`,
    `enroll_sample`, `enroll_commit`, `enroll_reset`, `list_fingers`, `delete_finger`,
    `set_credential`, `clear_credential`, `test_verify`. An op sent to the wrong pipe gets
    `bad_request`. Both DACLs also deny `NETWORK`, so no remote client can connect.
  - Field names follow the design: requests `op`, `user` (SID), `timeoutMs`; a verify match
    returns `domain`, `user` (account name) and `password`. Extra fields: `label`, `id`,
    `userName`, `password` on requests; `message`, `device`, `enrolled`, `credential`,
    `samples`, `quality`, `fingers`, `id`, `retryAfterSeconds` on responses. Extra results:
    `busy`, `canceled`, `low_quality`, `mismatch`, `full`, `not_found`, `not_allowed`,
    `bad_request`, `error`.
  - Enrollment is three `enroll_sample` calls and one `enroll_commit` on one connection. The
    samples stay inside the service, tied to that connection, and are cleared when it closes.
    `enroll_commit` runs the same pairwise check as Phase 1 and saves the finger.
  - `set_credential` does not validate the password; the setup tool does that with `LogonUser`
    before sending it (design §5). `test_verify` matches like `verify` but never returns the
    credential.
  - Up to 4 connections per pipe, so `cancel` can reach a running `verify`. A connected client
    that sends nothing for 60 s is dropped. `verify` timeouts are clamped to 1–30 s (default 10 s).
  - No response field can carry template bytes, images or scores; the log records op name,
    result and client PID only.
- **Consequences:** The credential provider (M7) and the setup tool (M8) code against this list.
  Adding an op means updating this ADR and both handlers. A process that creates a pipe with the
  same name before the service starts could pose as the service. So clients must open the pipe
  with `SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION` (no impersonation), and the credential
  provider (M7) should check `GetNamedPipeServerProcessId` against the `RidgeKeyService`
  process. The `--call` test client already uses Identification.

## ADR-009: Logon enrollment is separate from Phase 1 enrollment

- **Status:** Accepted (M6, 2026-12-24)
- **Context:** Phase 1 templates are in `%LOCALAPPDATA%\RidgeKey\templates.bin` with DPAPI
  CurrentUser. The service runs as LocalSystem and cannot unprotect them (PHASE2-DESIGN.md §4).
- **Decision:** The service never reads the Phase 1 store and offers no import. Logon fingers are
  enrolled again through the setup pipe into `%PROGRAMDATA%\RidgeKey\logon-templates.bin`, using
  the Phase 1 `TemplateStore` format with DPAPI LocalMachine and separate entropy
  (`TemplateStore.TryLoad`/`Save` overloads with a `DataProtectionScope`). The service reads
  `match_threshold` and `min_quality` from `%PROGRAMDATA%\RidgeKey\settings.ini` (same keys as
  Phase 1), not from the user's settings (SECURITY.md T5). Service logs go to
  `%PROGRAMDATA%\RidgeKey\logs\service-YYYYMMDD.log` (`Log.Configure`).
- **Consequences:** The user enrolls twice (tray app and logon). An import would need code
  running as the user to decrypt and send templates over a pipe, which adds an attack surface
  for little gain. When the service runs as SYSTEM it sets the folder ACL to SYSTEM +
  Administrators, `logon-templates.bin` to SYSTEM + Administrators and `credential.bin` to
  SYSTEM only. The installer (M8) still owns first-time folder creation.

## ADR-010: Console host for development

- **Status:** Accepted (M6, 2026-12-24)
- **Context:** The service must be testable without installing it, because a broken install can
  affect Windows sign-in. A console process runs as the developer, not SYSTEM, so it cannot use
  the SYSTEM-only pipe and must not become a way to read the stored password.
- **Decision:** `RidgeKey.Service.exe --console` runs the same host with: pipe names
  `RidgeKey.Verify.Dev` and `RidgeKey.Setup.Dev`; DACL SYSTEM + current user (still denying
  `NETWORK`); no `LogonUI.exe` image check; data in `%LOCALAPPDATA%\RidgeKey\service-dev\`
  (or `--data-dir`); no ACL changes; and no credential: `verify` never returns one and
  `set_credential` returns `not_allowed`. `RidgeKey.Service.exe --call <op> --dev` is the test
  client. With no arguments and no console, the exe runs as the `RidgeKeyService` Windows service.
- **Consequences:** Hardware smoke tests of enroll and verify run as the user with the tray app
  closed. Credential release is covered by unit tests only until M8 installs the service in the VM.

## ADR-011: Verify lockout details

- **Status:** Accepted (M6, 2026-12-24)
- **Context:** PHASE2-DESIGN.md §3: "5 failures in 5 min → `locked_out` for 15 min".
- **Decision:** Only a captured finger that does not match counts as a failure; timeouts, cancels,
  low quality and scanner errors do not. `verify` and `test_verify` share one counter. The fifth
  failure itself returns `locked_out`, with `retryAfterSeconds`. While locked out the scanner is
  not opened. A match clears the counter. State is in memory, so a service restart clears it.
- **Consequences:** Someone with admin rights can restart the service to reset the lockout; an
  admin already owns the machine (SECURITY.md T7). Persisting the lockout can be added later if
  needed.

## ADR-012: Credential Provider CLSID and scaffold (M7)

- **Status:** Accepted (M7, 2026-12-24)
- **Context:** `LogonUI.exe` identifies third-party Credential Providers by a fixed COM CLSID
  registered under `HKCR\CLSID\{CLSID}` and `Credential Providers\{CLSID}` (PHASE2-DESIGN.md §7).
- **Decision:** Use CLSID `{48D1F75E-9B8F-4FBA-BEF3-982D357E6D38}` for
  `RidgeKey.CredentialProvider.dll` (`src/RidgeKey.CredentialProvider/`). Implement
  `ICredentialProvider`, `ICredentialProviderCredential2`, and `ICredentialProviderSetUserArray`,
  communicating with `RidgeKeyService` over `\\.\pipe\RidgeKey.Verify` using ADR-008 framing.
  Use static CRT (`/MT`) to avoid VC++ runtime DLL dependencies inside `LogonUI.exe`.
- **Consequences:** Resolves Q6. Compilation requires installing MSVC x64 build tools and the
  Windows 11 SDK.

## ADR-013: Credential provider sign-in flow and pipe client rules (M7)

- **Status:** Accepted (M7, 2026-12-24)
- **Context:** The provider runs inside `LogonUI.exe`. A hang or crash there affects the lock screen,
  and the pipe response carries the Windows password.
- **Decision:**
  - A match raises `CredentialsChanged`. The verified tile is then the default with auto-logon, so
    no button press is needed. The password is used once and dropped after 5 s if LogonUI does not
    ask for it.
  - LogonUI threads never wait for a scan. Pipe I/O is overlapped with one total deadline: 15 s for
    `verify` on a worker thread, 1.5 s for `cancel` and `invalidate`. Deselecting the tile only
    signals the worker. `invalidate` is the one call made on a LogonUI thread, so that the next scan
    cannot release the rejected password.
  - Before sending anything, the client checks that the pipe server process is the running
    `RidgeKeyService`. It opens the pipe with `SECURITY_IDENTIFICATION` (ADR-008).
  - Every COM object and worker thread keeps the DLL loaded.
  - `cp.log` is written only if the installer or service has already created the logs folder.
- **Consequences:** The provider does not work with the console host (ADR-010) or with a mock that is
  not registered as `RidgeKeyService`. The VM mock (TC-2.1) must be installed under that name.

## ADR-014: Setup tool (M8)

- **Status:** Accepted (M8, 2026-12-24)
- **Context:** `RidgeKey.Setup.exe` handles the Windows password, runs elevated, and may be started
  with another administrator's account.
- **Decision:**
  - The account is the user signed in to the desktop session, not the elevated process user.
  - `LogonUser` must accept the password **and** return that user's SID before anything is sent. The
    account name form that Windows accepted is the one stored. A Microsoft account is tried as
    `MicrosoftAccount\email` first, then by its local name.
  - Each connection checks that the pipe server process is the running `RidgeKeyService` before any
    request, as the provider does (ADR-013).
  - The password window stops after 3 wrong passwords, because each can count as two failed sign-ins
    towards the Windows account lockout.
  - It is one window with a state and an action per item, not a wizard, so the same window replaces a
    changed password or turns fingerprint sign-in off.
- **Consequences:** The tool cannot talk to the console host (ADR-010). .NET strings cannot be
  wiped, so the password stays in the tool's memory until it exits. Signing in with the
  `MicrosoftAccount\email` form is not proven yet (RISKS.md R6).

## Open Questions

| # | Question | Decide by |
|---|---|---|
| Q1 | Final `matchThreshold` and `minQuality` values | M2 |
| Q2 | Store one best sample or all 3 samples as a gallery per finger | M2 |
| Q3 | Does the SDK work on `net10.0-windows` x86 (would supersede ADR-001)? | M1 |
| Q4 | Microsoft account or local account for this laptop's Phase 2 credential | Before M7 |
| Q5 | Code-sign the provider DLL (self-signed cert) or not | M8 |
| Q6 | ~~Credential provider CLSID~~ → `{48D1F75E-9B8F-4FBA-BEF3-982D357E6D38}` (ADR-012) | M7 |
