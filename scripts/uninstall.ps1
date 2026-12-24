<#
.SYNOPSIS
    Uninstalls RidgeKey Phase 2 components (Credential Provider and verification service).

.DESCRIPTION
    Must be run elevated (Administrator). Reverses scripts\install.ps1:
      1. Unregisters the Credential Provider from the registry (if -CredentialProviderClsid
         is supplied, or any Credential Providers entry whose default value is "RidgeKey").
      2. Stops and deletes the RidgeKeyService Windows service.
      3. Removes "C:\Program Files\RidgeKey".
      4. Optionally removes "%PROGRAMDATA%\RidgeKey" when -RemoveData is specified.

    The standard Windows password provider is never touched.

.PARAMETER InstallDir
    Installation folder to remove. Defaults to "C:\Program Files\RidgeKey".

.PARAMETER DataDir
    Data folder to remove when -RemoveData is set. Defaults to "$env:ProgramData\RidgeKey".

.PARAMETER CredentialProviderClsid
    Optional explicit CLSID to unregister (e.g. "{XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX}").
    If omitted, the script scans Credential Providers for entries named "RidgeKey".

.PARAMETER RemoveData
    Also delete stored logon templates, credential blob, and service logs under DataDir.

.PARAMETER WhatIf
    Preview actions without modifying the system.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [string]$InstallDir = 'C:\Program Files\RidgeKey',
    [string]$DataDir = "$env:ProgramData\RidgeKey",
    [string]$CredentialProviderClsid,
    [switch]$RemoveData
)

$ErrorActionPreference = 'Stop'

$ServiceName = 'RidgeKeyService'
$ProviderRegRoot = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\Credential Providers'
$ClsidRegRoot = 'Registry::HKEY_CLASSES_ROOT\CLSID'

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Assert-ClsidFormat([string]$Clsid) {
    if ($Clsid -notmatch '^\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}$') {
        throw "Invalid CLSID format: '$Clsid'. Expected '{XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX}'."
    }
}

if (-not $WhatIfPreference -and -not (Test-IsAdministrator)) {
    throw 'uninstall.ps1 must be run from an elevated (Administrator) PowerShell prompt.'
}

# 1. Determine which CLSID(s) to unregister
$clsidsToRemove = @()
if (-not [string]::IsNullOrWhiteSpace($CredentialProviderClsid)) {
    Assert-ClsidFormat $CredentialProviderClsid
    $clsidsToRemove += $CredentialProviderClsid
} elseif (Test-Path -LiteralPath $ProviderRegRoot) {
    Get-ChildItem -LiteralPath $ProviderRegRoot -ErrorAction SilentlyContinue | ForEach-Object {
        $defaultVal = (Get-ItemProperty -LiteralPath $_.PSPath -ErrorAction SilentlyContinue).'(default)'
        if ($defaultVal -eq 'RidgeKey') {
            $clsidsToRemove += $_.PSChildName
        }
    }
}

foreach ($clsid in $clsidsToRemove) {
    $cpKey = Join-Path $ProviderRegRoot $clsid
    $clsidKey = Join-Path $ClsidRegRoot $clsid

    if (Test-Path -LiteralPath $cpKey) {
        if ($PSCmdlet.ShouldProcess($cpKey, 'Remove Credential Provider registry key')) {
            Remove-Item -LiteralPath $cpKey -Recurse -Force
        }
    }
    if (Test-Path -LiteralPath $clsidKey) {
        if ($PSCmdlet.ShouldProcess($clsidKey, 'Remove COM CLSID registry key')) {
            Remove-Item -LiteralPath $clsidKey -Recurse -Force
        }
    }
}

# 2. Stop and delete RidgeKeyService
$svc = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($svc) {
    if ($svc.Status -ne 'Stopped') {
        if ($PSCmdlet.ShouldProcess($ServiceName, 'Stop Windows service')) {
            Stop-Service -Name $ServiceName -Force
            $svc.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(15))
        }
    }
    if ($PSCmdlet.ShouldProcess($ServiceName, 'Delete Windows service')) {
        & sc.exe delete $ServiceName | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "sc.exe delete failed with exit code $LASTEXITCODE." }
    }
} else {
    Write-Host "Service '$ServiceName' is not installed."
}

# 3. Remove installation directory
if (Test-Path -LiteralPath $InstallDir) {
    if ($PSCmdlet.ShouldProcess($InstallDir, 'Remove installation directory')) {
        Remove-Item -LiteralPath $InstallDir -Recurse -Force
    }
}

# 4. Optionally remove data directory
if ($RemoveData -and (Test-Path -LiteralPath $DataDir)) {
    if ($PSCmdlet.ShouldProcess($DataDir, 'Remove RidgeKey data directory (templates, credential blob, logs)')) {
        Remove-Item -LiteralPath $DataDir -Recurse -Force
    }
}

Write-Host 'RidgeKey uninstall complete.'
if (-not $RemoveData -and (Test-Path -LiteralPath $DataDir)) {
    Write-Host "Data directory preserved at '$DataDir'. Re-run with -RemoveData to delete it."
}
