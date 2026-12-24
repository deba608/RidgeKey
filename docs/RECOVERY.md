# RidgeKey — Recovery Guide

How to recover Windows sign-in if RidgeKey Phase 2 (`RidgeKeyService` or `RidgeKey.CredentialProvider.dll`) misbehaves.

> The standard Windows password credential provider is **never** disabled by `install.ps1`.
> Verify Scenario 2 below before installing any future M7 Credential Provider build on a primary machine.

## Scenario 1: Lock screen works, but RidgeKey tile fails

1. Click **Sign-in options** on the Windows lock screen and choose the **Password** tile.
2. Sign in normally with your Windows password.
3. Open an **elevated (Administrator) PowerShell** prompt.
4. Run:
   ```powershell
   .\scripts\uninstall.ps1
   ```
   To also remove stored logon templates, credential blob, and service logs under `%PROGRAMDATA%\RidgeKey`:
   ```powershell
   .\scripts\uninstall.ps1 -RemoveData
   ```
5. Lock the PC (`Win+L`) to confirm the RidgeKey tile is gone.

## Scenario 2: Sign-in screen itself is broken or hangs

Third-party Credential Providers and non-essential services do not load in Safe Mode by default.

1. From the sign-in screen, click the **Power** icon, hold **Shift**, and click **Restart**.
2. Go to **Troubleshoot → Advanced options → Startup Settings → Restart**.
3. Press **4** (or **F4**) for **Enable Safe Mode**.
4. Sign in with your Windows password.
5. Open an **elevated (Administrator) PowerShell** prompt and run:
   ```powershell
   C:\Users\Dev\Desktop\RidgeKey\scripts\uninstall.ps1
   ```
   Or remove the registry entry manually if the repo is unavailable:
   ```powershell
   # List Credential Providers to find the RidgeKey CLSID
   Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\Credential Providers' |
     ForEach-Object {
       $d = (Get-ItemProperty $_.PSPath).'(default)'
       if ($d -eq 'RidgeKey') { Write-Host "$($_.PSChildName) -> $d" }
     }

   # Delete the matching CLSID (replace {CLSID} with the value printed above)
   Remove-Item 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\Credential Providers\{CLSID}' -Recurse -Force
   Remove-Item 'Registry::HKEY_CLASSES_ROOT\CLSID\{CLSID}' -Recurse -Force

   # Disable the service
   sc.exe stop RidgeKeyService
   sc.exe delete RidgeKeyService
   ```
6. Reboot normally.

## Scenario 3: `uninstall.ps1` cannot delete the DLL because it is in use

If `LogonUI.exe` still holds a handle to `RidgeKey.CredentialProvider.dll`:

1. Remove the registry keys first (`uninstall.ps1` does this before deleting files).
2. Reboot — Windows will not load the DLL on the next boot.
3. Delete `C:\Program Files\RidgeKey\` from an elevated prompt.

## Dry-Run Check (Safe Preview)

Both scripts support `-WhatIf` so you can preview every action without Administrator rights or making any system changes:

```powershell
.\scripts\install.ps1 -WhatIf
.\scripts\uninstall.ps1 -WhatIf
```

## Pre-Install Checklist (Before M7 Credential Provider Install)

- [ ] Confirm you know your Windows account **password** (not just PIN).
- [ ] Run `.\scripts\uninstall.ps1 -WhatIf` and verify the output is clean.
- [ ] Test booting into Safe Mode once (verify **F4** works on this laptop with BitLocker recovery key handy if BitLocker is enabled).
- [ ] Confirm `MFS100` scanner unplug/replug does not leave `RidgeKeyService` hung.
