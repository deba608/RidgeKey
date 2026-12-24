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
- **Context:** Vendor binary with unclear redistribution terms; repo is private but should stay
  clean.
- **Decision:** MSBuild property `MantraSdkDir` defaulting to
  `C:\Program Files\Mantra\MFS100\Driver\MFS100Test`; reference with `Private=true` so it is
  copied to output.
- **Consequences:** Building requires the driver package installed. CI can only build with a
  stub or skip SDK projects.

## ADR-005: In Phase 2 the service owns the scanner

- **Status:** Proposed (decide at M6)
- **Context:** Only one process can use the MFS100 at a time. Phase 1 app and Phase 2 service
  both need it.
- **Decision:** When Phase 2 is installed, the tray app talks to the service over a user pipe
  for capture/match instead of loading the SDK itself.
- **Consequences:** `IFingerprintDevice` gets a second implementation (`ServiceDevice`). The user
  pipe must not expose the credential.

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

## Open Questions

| # | Question | Decide by |
|---|---|---|
| Q1 | Final `matchThreshold` and `minQuality` values | M2 |
| Q2 | Store one best sample or all 3 samples as a gallery per finger | M2 |
| Q3 | Does the SDK work on `net10.0-windows` x86 (would supersede ADR-001)? | M1 |
| Q4 | Microsoft account or local account for this laptop's Phase 2 credential | Before M7 |
| Q5 | Code-sign the provider DLL (self-signed cert) or not | M8 |
| Q6 | Credential provider CLSID | M7 |
