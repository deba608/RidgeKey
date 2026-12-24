# Phase 2 Design — Windows Logon Integration

Covers requirements FR-2.x. High-level diagram: [../PROJECT.md](../PROJECT.md) §7.

> Phase 2 changes the Windows sign-in path. Every step here assumes the password provider
> stays enabled and a tested uninstall/recovery path exists **before** first install.

## 1. Components

| Component | Language / Arch | Runs as | Role |
|---|---|---|---|
| `RidgeKey.CredentialProvider.dll` | C++ / x64 | Inside `LogonUI.exe` (SYSTEM) | Tile, UI fields, credential serialization |
| `RidgeKey.Service.exe` | C# / x86 | Windows service, LocalSystem | Hosts MFS100 SDK, matches, releases credential |
| `RidgeKey.Setup.exe` | C# / x86 | Elevated, interactive | Enroll for logon, store credential |
| `install.ps1` / `uninstall.ps1` | PowerShell | Elevated | Register/unregister everything |

## 2. Credential Provider

- Start from Microsoft's *Credential Provider V2 sample* (Windows SDK samples).
- Implements `ICredentialProvider`, `ICredentialProviderCredential2`,
  `ICredentialProviderSetUserArray` (to bind the tile to the enrolled user).
- Supported usage scenarios: `CPUS_LOGON`, `CPUS_UNLOCK_WORKSTATION`. Return `E_NOTIMPL` for
  `CPUS_CHANGE_PASSWORD` and `CPUS_CREDUI`.
- Fields: tile image, large text "RidgeKey", status text, "Scan fingerprint" command link.
- One tile per user that LogonUI lists; the service releases the password only for the user that
  ran setup.
- On selection: a background thread calls the service `verify` op over the pipe. On a match it calls
  `ICredentialProviderEvents::CredentialsChanged`. LogonUI then enumerates again, and
  `GetCredentialCount` returns that tile as the default with auto-logon set, which makes LogonUI
  call `GetSerialization` (ADR-013).
- `GetSerialization`: builds `KERB_INTERACTIVE_UNLOCK_LOGON` with `KerbWorkstationUnlockLogon`
  for unlock and `KerbInteractiveLogon` for logon; packed like
  the sample's `KerbInteractiveUnlockLogonPack` (string pointers are offsets into the buffer);
  auth package from `LsaLookupAuthenticationPackage(NEGOSSP_NAME)`.
- The password is held from the match until `GetSerialization`, for at most 5 s, then zeroed with
  `SecureZeroMemory`.
- Total pipe deadline ≤ 15 s, covering connect, write and read; on any error the tile shows a message and does nothing else.

## 3. Verification Service

- .NET Windows service, x86 (SDK constraint), LocalSystem, start type Automatic (Delayed).
- Owns the scanner exclusively while a verify is in progress. Phase 1 tray app must release the
  device when the service requests it, or Phase 2 replaces Phase 1's capture (ADR-005).
- Named pipe `\\.\pipe\RidgeKey.Verify`:
  - ACL: SYSTEM full control only (`D:P(A;;GA;;;SY)`); rejects all other clients.
  - Additional check: `GetNamedPipeClientProcessId` → process image must be
    `%SystemRoot%\System32\LogonUI.exe`.
- Protocol (length-prefixed JSON):

| Request | Response |
|---|---|
| `{ "op": "status" }` | `{ "device": "connected", "enrolled": true }` |
| `{ "op": "verify", "user": "<SID>", "timeoutMs": 10000 }` | `{ "result": "match", "domain": "...", "user": "...", "password": "..." }` or `{ "result": "nomatch" \| "timeout" \| "nodevice" \| "locked_out" \| "needs_setup" }` |
| `{ "op": "cancel" }` | `{ "result": "ok" }` |

- Lockout: 5 failures in 5 min → `locked_out` for 15 min.

## 4. Stored Data

| File | Content | Protection |
|---|---|---|
| `%PROGRAMDATA%\RidgeKey\logon-templates.bin` | ISO templates for logon | DPAPI LocalMachine + entropy; ACL SYSTEM + Administrators |
| `%PROGRAMDATA%\RidgeKey\credential.bin` | user SID, domain, username, password | DPAPI LocalMachine + entropy; ACL SYSTEM only |

Templates for logon are separate from Phase 1's CurrentUser store because the service (SYSTEM)
cannot unprotect CurrentUser DPAPI data.

## 5. Setup Flow (`RidgeKey.Setup.exe`, elevated)

1. Check service is running and scanner connected.
2. Enroll fingerprint (same 3-sample flow as Phase 1) via the service.
3. Ask for the Windows password; validate with `LogonUser(LOGON32_LOGON_INTERACTIVE)`.
4. Send to service over an admin-only setup pipe (`\\.\pipe\RidgeKey.Setup`, ACL
   Administrators + SYSTEM); the service writes `credential.bin`.
5. Show "Lock your PC (Win+L) to test".

## 6. Password Change Handling

- On verify, if `LogonUI` reports logon failure after serialization (`ReportResult` with
  `STATUS_LOGON_FAILURE`), the provider tells the service `{ "op": "invalidate" }`; the service
  marks the credential stale and returns `needs_setup` until setup runs again.

## 7. Registration

```
HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\Credential Providers\{CLSID}
    (Default) = "RidgeKey"
HKCR\CLSID\{CLSID}
    (Default) = "RidgeKey"
HKCR\CLSID\{CLSID}\InprocServer32
    (Default) = "C:\Program Files\RidgeKey\RidgeKey.CredentialProvider.dll"
    ThreadingModel = "Apartment"
```
CLSID is generated once at M7 and recorded in DECISIONS.md.

## 8. Recovery

If the lock screen misbehaves:
1. Sign in with the **password** tile (always available).
2. Run `uninstall.ps1` elevated.

If sign-in itself is broken:
1. Boot to Safe Mode (Shift + Restart → Troubleshoot → Advanced → Startup Settings → 4).
   Third-party credential providers and the service do not load in Safe Mode by default.
2. Delete the `Credential Providers\{CLSID}` registry key, or run `uninstall.ps1`.
3. Reboot.

Test this recovery path before first real install (TEST-PLAN.md TC-2.9).

## 9. Development Strategy

- Develop and test the provider in a **Hyper-V Windows 11 VM** first. Hyper-V has no simple
  USB passthrough for arbitrary devices, so run a **mock service** (returns a fixed match) in
  the VM and test with the real scanner only on the laptop after the VM tests pass.
- Debug the provider by attaching to `LogonUI.exe` from a remote debugger, or log to
  `%PROGRAMDATA%\RidgeKey\logs\cp.log` (no secrets).
