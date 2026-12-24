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
dotnet build RidgeKey.sln -c Debug
```

(Solution is created at milestone M1; commands apply from then on.)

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
dotnet run --project src\RidgeKey.App
```

App data: `%LOCALAPPDATA%\RidgeKey\`. To reset enrollment, exit the app and delete that folder.

## 6. Tests

```powershell
dotnet test
```

Hardware tests are marked with a `Hardware` category and are skipped unless
`RIDGEKEY_HARDWARE_TESTS=1` is set.

## 7. Phase 2 VM

- Hyper-V Windows 11 VM with a local account that has a password.
- Take a checkpoint **before** every provider install.
- Use the mock service build (`-p:UseMockDevice=true`) inside the VM.

## 8. Troubleshooting

| Symptom | Fix |
|---|---|
| `BadImageFormatException` loading SDK | Process is not x86; set `PlatformTarget=x86` |
| `Init()` returns non-zero | Scanner unplugged or driver missing; check Device Manager |
| `msvcr120.dll` not found | Install VC++ 2013 x86 redistributable |
| `MSB3644` reference assemblies for .NET Framework 4.8 not found | Install the 4.8 targeting pack |
