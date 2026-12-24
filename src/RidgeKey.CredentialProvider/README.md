# RidgeKey.CredentialProvider (Phase 2, M7)

Native **x64 C++ COM DLL** loaded by `LogonUI.exe` to present the **RidgeKey** tile on the
Windows sign-in and lock screen.

- **CLSID:** `{48D1F75E-9B8F-4FBA-BEF3-982D357E6D38}` (recorded in `docs/DECISIONS.md` ADR-012)
- **Pipe:** `\\.\pipe\RidgeKey.Verify` (4-byte LE length prefix + UTF-8 JSON, max 16 KB)
- **Scenarios:** `CPUS_LOGON`, `CPUS_UNLOCK_WORKSTATION` (`E_NOTIMPL` for others)
- **Logs:** `C:\ProgramData\RidgeKey\logs\cp.log` (never logs passwords or templates)

## Build Prerequisites

Install **Desktop development with C++** in Visual Studio Installer with:
- MSVC **x64/x86** build tools
- **Windows 11 SDK** (provides `credentialprovider.h`, `ntsecapi.h`, etc.)

The project uses the default toolset of the installed Visual Studio.

## Build

```powershell
msbuild src\RidgeKey.CredentialProvider\RidgeKey.CredentialProvider.vcxproj /p:Configuration=Release /p:Platform=x64
```

## Test

```powershell
.\scripts\test-provider.ps1
```

Builds with MinGW-w64 g++ (MSYS2 UCRT64) and runs the provider against a fake LogonUI and a fake
service. It needs no administrator rights and registers nothing. Do not install the DLL it builds.

## Install / Register (via M8 scripts)

Test in a Hyper-V Windows 11 VM first and verify Safe Mode recovery ([RECOVERY.md](../../docs/RECOVERY.md)).

```powershell
.\scripts\install.ps1 `
  -CredentialProviderDll src\RidgeKey.CredentialProvider\x64\Release\RidgeKey.CredentialProvider.dll `
  -CredentialProviderClsid '{48D1F75E-9B8F-4FBA-BEF3-982D357E6D38}'
```
