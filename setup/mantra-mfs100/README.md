# RidgeKey + Mantra MFS100 — Complete Setup & Installation Guide

This guide covers everything needed to set up the **Mantra MFS100** fingerprint scanner and
run/build **RidgeKey** on Windows.

> RidgeKey is a Windows tray app that locks the screen with a full-screen overlay and unlocks
> it when an enrolled finger is matched on a Mantra MFS100 scanner. Fingerprint templates are
> stored locally and encrypted with Windows DPAPI (CurrentUser). No passwords or biometric data
> are logged.

---

## 1. What you need

### Hardware
- **Mantra MFS100** USB optical fingerprint scanner
  - USB VID/PID: `VID_2C0F&PID_1005`
  - Shows in Device Manager as `MFS100` / `MYUSB` when the driver is installed

### PC / OS
- Windows 10 or Windows 11 (x64). RidgeKey itself runs as an x86 (`net48`) app.
- A local Windows account (password sign-in available for fallback).

### Files in this repo
- `setup/mantra-mfs100/MFS100Driver_9.2.0.0.exe` — Mantra MFS100 driver/SDK installer (v9.2.0.0, Mantra Softech India Pvt Ltd).

---

## 2. Install the Mantra MFS100 driver & SDK (required)

This installs the device driver, the MFS100 SDK/DLLs used by RidgeKey, and test tools.

1. **Close any app using the scanner** (RidgeKey, Mantra test tools, RD Service clients).
2. Run the installer **as Administrator**:

   ```text
   setup\mantra-mfs100\MFS100Driver_9.2.0.0.exe
   ```

3. Complete the setup wizard (default options are fine).
4. Plug in the MFS100 USB scanner.

### What the installer places on disk (default)

| Path | Contents |
|---|---|
| `C:\Program Files\Mantra\MFS100\Driver\` | Driver packages, SDK/test app, redistributables, uninstaller |
| `C:\Program Files\Mantra\MFS100\Driver\MFS100Test\` | `MANTRA.MFS100.dll` (SDK, 9.0.2.5), `MFS100Dll.dll`, `iengine_ansi_iso.dll`, `MANTRA.MFS100.Test.exe` |
| `C:\Program Files\Mantra\MFS100\Driver\Driver\` | USB driver (`MFS100.sys/.inf/.cat`) for Win7/8/10 x86+x64 |
| `C:\Program Files\Mantra\MFS100\Driver\Redist\` | VC++ redistributable installers |

### Verify the driver

PowerShell:

```powershell
Get-PnpDevice -InstanceId 'USB\VID_2C0F&PID_1005*' | Format-List Status, FriendlyName, InstanceId
```

Expected: `Status : OK`, `FriendlyName : MFS100`.

You can also confirm the scanner works with the vendor test app:

```text
C:\Program Files\Mantra\MFS100\Driver\MFS100Test\MANTRA.MFS100.Test.exe
```

Click Init/Start Capture and confirm a fingerprint image appears.

### Uninstall (if ever needed)

```text
"C:\Program Files\Mantra\MFS100\Driver\unins000.exe"
```

Or Settings → Apps → **MFS100Driver version 9.2.0.0**.

---

## 3. Install VC++ 2013 x86 runtime (required)

The MFS100 native DLL depends on the **Visual C++ 2013 Redistributable (x86)**.

- Recommended: **x86** `vcredist_x86.exe` (12.0.40664 / 2013 Update 5).
- The MFS100 driver package includes redistributables under:
  `C:\Program Files\Mantra\MFS100\Driver\Redist\` (after driver install).

Check whether it is already installed:

```powershell
Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
  Where-Object { $_.DisplayName -match 'Visual C\+\+ 2013 Redistributable \(x86\)' } |
  Select-Object DisplayName, DisplayVersion
```

Expected: `Microsoft Visual C++ 2013 Redistributable (x86) - 12.0.40664`.

If missing, install `vcredist_x86.exe` (x86). RidgeKey is an x86 process.

---

## 4. (Optional) Mantra RD Service

RidgeKey **does not require** Mantra RD Service. RD Service is only for Aadhaar/RD-client
workflows. If it is installed, it may hold the device in some setups; exit/stop it before
using RidgeKey if you see scanner-in-use errors.

Typical install (if present on a machine):
- Service: `MantraAVDM` (Mantra Registered Device Service, production 1.0.8)
- Path: `C:\Program Files\Mantra\RDService\MFS100\`
- Uninstall: `"C:\Program Files\Mantra\RDService\MFS100\unins000.exe"`

Check status:

```powershell
Get-Service -Name 'MantraAVDM' -ErrorAction SilentlyContinue | Format-List Name,Status,StartType
```

---

## 5. Build RidgeKey (from source)

### Toolchain

| Tool | Why |
|---|---|
| .NET SDK (10.x works) | Builds the solution (`net48` target via reference assemblies package) |
| .NET Framework 4.8 targeting pack | `net48` compile target (install via VS Build Tools: `Microsoft.Net.Component.4.8.TargetingPack` if you see `MSB3644`) |
| Git | Clone the repo |

### Clone

```powershell
git clone https://github.com/deba608/RidgeKey.git
cd RidgeKey
```

### Build

```powershell
dotnet build RidgeKey.sln -c Release
```

> Exit the running RidgeKey tray app before rebuilding (Windows locks the app DLL while it runs).

The MFS100 SDK is referenced from the installed Mantra location by default:

```text
C:\Program Files\Mantra\MFS100\Driver\MFS100Test
```

Override if needed:

```powershell
dotnet build RidgeKey.sln -c Release -p:MantraSdkDir="D:\Mantra\MFS100Test"
```

Build output:

```text
src\RidgeKey.App\bin\Release\net48\RidgeKey.exe
```

The build copies the required native DLLs (`MFS100Dll.dll`, `iengine_ansi_iso.dll`, `MANTRA.MFS100.dll`) next to the exe.

### Run tests

```powershell
dotnet test RidgeKey.sln -c Release
```

---

## 6. Run RidgeKey

```powershell
.\src\RidgeKey.App\bin\Release\net48\RidgeKey.exe
```

Or run `dotnet run --project src\RidgeKey.App -c Release`.

RidgeKey has no main window — it lives in the system tray.

### First-time setup
1. Right-click the tray icon → **Enroll Fingerprint...** and scan the same finger 3 times.
2. Press **Ctrl+Alt+Shift+L** (default hotkey) to lock.
3. Touch the enrolled finger to unlock.

### Useful commands

```powershell
# Headless scanner check: exit 0 = connected, 2 = not connected, 3 = error
.\src\RidgeKey.App\bin\Release\net48\RidgeKey.exe --self-test

# Accuracy / threshold calibration (exit RidgeKey first)
dotnet run --project tools\RidgeKey.Calibrate -c Release -- --genuine 50 --impostor 200
```

### Data locations (local, per-user)

| Data | Path |
|---|---|
| Encrypted templates | `%LOCALAPPDATA%\RidgeKey\templates.bin` |
| Settings | `%LOCALAPPDATA%\RidgeKey\settings.ini` |
| Logs | `%LOCALAPPDATA%\RidgeKey\logs\ridgekey-YYYYMMDD.log` |
| Calibration CSV (local only) | `%LOCALAPPDATA%\RidgeKey\calibration\` |

To reset: exit RidgeKey and delete `%LOCALAPPDATA%\RidgeKey\`.

---

## 7. Desktop shortcut (optional)

Create a shortcut pointing to:

```text
<repo>\src\RidgeKey.App\bin\Release\net48\RidgeKey.exe
```

Set "Start in" to the same folder. Use the icon:

```text
<repo>\src\RidgeKey.App\Assets\ridgekey.ico
```

Or use **Settings → Start RidgeKey when I sign in** inside the app.

---

## 8. Troubleshooting

| Symptom | Fix |
|---|---|
| `BadImageFormatException` loading SDK | Process is not x86; RidgeKey must build/run as `x86` / `net48` |
| `Init()` returns non-zero / scanner not connected | Plug in MFS100, check Device Manager for `USB\VID_2C0F&PID_1005`, reinstall driver |
| `msvcr120.dll` not found | Install VC++ 2013 **x86** redistributable |
| `MSB3644` .NETFramework 4.8 reference assemblies not found | Install .NET Framework 4.8 targeting pack |
| `MSB3026/MSB3027` cannot copy DLL during build | Exit the running RidgeKey tray app, then rebuild |
| Hotkey not registering | Another app owns the combo (e.g. AMD overlay uses Ctrl+Alt+L); RidgeKey falls back/lets you change it in Settings |
| Calibration says RidgeKey is running | Exit RidgeKey from tray before running calibration (scanner can be used by one process) |
| Scanner works in Mantra test but not RidgeKey | Confirm RidgeKey is using the same SDK path and native DLLs are next to the exe |

---

## 9. Security / privacy notes

- Phase 1 is a **convenience/privacy lock overlay**, not a Windows logon security boundary.
  `Ctrl+Alt+Del` always opens Windows security; Task Manager can end the process. Use `Win+L`
  for the real Windows lock when you need OS-level security.
- MFS100 has no liveness detection — protect against physical spoofing as appropriate.
- Fingerprint templates are DPAPI-encrypted for the current Windows user and stored only in
  `%LOCALAPPDATA%\RidgeKey\`.
- Do not commit `templates.bin`, calibration CSVs, logs, or any biometric data.

---

## 10. Repo layout

```text
src/RidgeKey.App/        WinForms tray/overlay app
src/RidgeKey.Core/       Device, matching, DPAPI storage, settings, logging
tests/RidgeKey.Core.Tests/  Unit tests
tools/RidgeKey.Calibrate/   Match-threshold calibration tool
setup/mantra-mfs100/     Mantra MFS100 driver installer + this setup guide reference
docs/                    Design, requirements, test plan, decisions, security
```

For project internals see [../PROJECT.md](../PROJECT.md) and [../docs/README.md](../docs/README.md).
