# RidgeKey — Developer Setup

Current machine state is recorded in [../PROJECT.md](../PROJECT.md) §4 and §6. This guide is
for setting up from scratch or after a reinstall.

## 1. Hardware Prerequisites

1. Install **Microsoft Visual C++ 2013 Redistributable (x86)** (12.0.40664).
2. Install **MFS100Driver 9.2.0.0** → driver `MYUSB`, files in
   `C:\Program Files\Mantra\MFS100\Driver\`.
3. Plug in the MFS100. Device Manager should show `USB\VID_2C0F&PID_1005` with status OK.
4. Optional: **Mantra RD Service 1.0.8** (service `MantraAVDM`). Not required by RidgeKey; only
   for RD/Aadhaar-style clients.
5. Verify with `C:\Program Files\Mantra\MFS100\Driver\MFS100Test\MANTRA.MFS100.Test.exe`:
   capture a finger and see an image.

Check the device from PowerShell:

```powershell
Get-PnpDevice -InstanceId 'USB\VID_2C0F&PID_1005*' | Format-List Status, FriendlyName, InstanceId
```

## 2. Toolchain

| Tool | Needed for |
|---|---|
| .NET SDK 10 | Building SDK-style projects (including `net48` targets) |
| .NET Framework 4.8 Developer Pack / targeting pack | `net48` projects (ADR-001) |
| Visual Studio Build Tools 18 with "Desktop development with C++" + Windows SDK | Phase 2 credential provider |
| Git, GitHub CLI | Source control |

Install the .NET Framework 4.8 targeting pack via the VS Build Tools installer
(component `Microsoft.Net.Component.4.8.TargetingPack`) if `dotnet build` reports
`MSB3644`.

## 3. Clone and Build

```powershell
git clone https://github.com/deba608/RidgeKey.git
```

```powershell
cd RidgeKey
```

```powershell
dotnet build RidgeKey.sln -c Release
```

Use `-c Debug` for a debug build. Exit the running RidgeKey tray app before rebuilding, because
Windows locks the app's own DLLs while it runs.

## 4. SDK Reference

- The SDK is **not committed**. Projects reference it from
  `C:\Program Files\Mantra\MFS100\Driver\MFS100Test\MANTRA.MFS100.dll` via an MSBuild property
  `MantraSdkDir` (ADR-004). Override if installed elsewhere:

```powershell
dotnet build -p:MantraSdkDir="D:\Mantra\MFS100Test"
```

- The native `MFS100Dll.dll` must be next to the exe or on `PATH`; the build copies it.

## 5. Run

```powershell
dotnet run --project src\RidgeKey.App -c Release
```

Or launch `src\RidgeKey.App\bin\Release\net48\RidgeKey.exe` (the desktop shortcut points here).
The app has no main window: use the tray icon (right-click for the menu, double-click to lock).
The default lock hotkey is `Ctrl+Alt+Shift+L`.

App data: `%LOCALAPPDATA%\RidgeKey\` (`templates.bin`, `settings.ini`, `logs\`, `calibration\`).
To reset enrollment, exit the app and delete that folder.

## 6. Tests and calibration

```powershell
dotnet test RidgeKey.sln -c Release
```

Unit tests cover the matcher, threshold advisor, DPAPI template store, settings, and native
imports (`RidgeKey.Core.Tests`), and the verification service's engine, lockout, framing, storage
and real in-process named pipes with a fake scanner (`RidgeKey.Service.Tests`). Hardware checks
are manual:

```powershell
# 1. Headless scanner smoke test: exit 0 = connected, 2 = not connected, 3 = error
.\src\RidgeKey.App\bin\Release\net48\RidgeKey.exe --self-test

# 2. Accuracy / threshold calibration (exit RidgeKey first; uses the scanner interactively)
dotnet run --project tools\RidgeKey.Calibrate -c Release -- --genuine 50 --impostor 200
```

The calibration tool records genuine and impostor `MatchISO` scores and recommends a threshold
with zero false accepts; details and pass criteria are in [TEST-PLAN.md](TEST-PLAN.md) §2.
Each accepted read is saved immediately to a CSV under `%LOCALAPPDATA%\RidgeKey\calibration\`
(local only, never committed). If you stop early or close the window, continue the same CSV
with `--resume` (e.g. `dotnet run --project tools\RidgeKey.Calibrate -c Release -- --resume
--genuine 50 --impostor 200`). The Phase 1 run record lives in
[test-runs/2026-12-24-phase1.md](test-runs/2026-12-24-phase1.md).

### Credential provider tests (Phase 2, M7)

```powershell
.\scripts\test-provider.ps1
```

Builds the provider with MinGW-w64 g++ (MSYS2 UCRT64) and runs it against a fake LogonUI and a fake
service. It needs no Visual Studio, administrator rights or scanner, and registers nothing. The
release DLL must be built with MSVC (see the
[provider README](../src/RidgeKey.CredentialProvider/README.md)).

### Verification service console host (Phase 2, M6)

Never install or register `RidgeKey.Service` on this laptop for a smoke test: use the console
host. It runs as you, uses the dev pipes `RidgeKey.Verify.Dev` / `RidgeKey.Setup.Dev`, keeps data
in `%LOCALAPPDATA%\RidgeKey\service-dev\`, and never stores or returns a Windows password
(ADR-010). Exit the RidgeKey tray app first so the scanner is free, then build:

```powershell
dotnet build src\RidgeKey.Service -c Release
```

Terminal 1, start the host (Ctrl+C stops it):

```powershell
.\src\RidgeKey.Service\bin\Release\net48\RidgeKey.Service.exe --console
```

Terminal 2, run the checks in this order:

```powershell
.\src\RidgeKey.Service\bin\Release\net48\RidgeKey.Service.exe --call status --dev
```

```powershell
.\src\RidgeKey.Service\bin\Release\net48\RidgeKey.Service.exe --call enroll --dev --label "Right index"
```

```powershell
.\src\RidgeKey.Service\bin\Release\net48\RidgeKey.Service.exe --call verify --dev
```

```powershell
.\src\RidgeKey.Service\bin\Release\net48\RidgeKey.Service.exe --call list_fingers --dev
```

Expected: `status` shows `"device":"connected"`; `enroll` captures 3 samples and prints
`"result":"ok"` with an `id`; `verify` prints `"result":"match"` for the enrolled finger (no
password) and `"result":"nomatch"` for another finger; the fifth wrong finger in 5 minutes prints
`"result":"locked_out"`. Other ops: `cancel`, `enroll_reset`, `delete_finger --id <id>`,
`test_verify`. Exit code 0 means `ok` or `match`. Service log:
`%LOCALAPPDATA%\RidgeKey\service-dev\logs\service-YYYYMMDD.log` (op names and results only). To
reset, stop the host and delete `%LOCALAPPDATA%\RidgeKey\service-dev\`.

## 7. Phase 2 VM

- Hyper-V Windows 11 VM with a local account that has a password.
- Take a checkpoint **before** every provider install.
- Use a mock service inside the VM. It is not written yet. It must be installed as
  `RidgeKeyService`, because the provider refuses any other pipe server (ADR-013).

## 8. Troubleshooting

| Symptom | Fix |
|---|---|
| `BadImageFormatException` loading SDK | Process is not x86; set `PlatformTarget=x86` |
| `Init()` returns non-zero | Scanner unplugged or driver missing; check Device Manager |
| `msvcr120.dll` not found | Install VC++ 2013 x86 redistributable |
| `MSB3644` reference assemblies for .NET Framework 4.8 not found | Install the 4.8 targeting pack |
| `MSB3026` / `MSB3027` cannot copy `RidgeKey.Core.dll` | Exit the running RidgeKey tray app, then rebuild |
| Calibration says RidgeKey is running / no finger enrolled | Exit RidgeKey from the tray, and enroll a finger first |
| Preferred hotkey taken by another app | RidgeKey falls back to the next candidate; pick another in Settings |
