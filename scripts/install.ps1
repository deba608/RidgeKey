<#
.SYNOPSIS
    Installs RidgeKey Phase 2 components (verification service and optional Credential Provider).

.DESCRIPTION
    Must be run elevated (Administrator). Copies RidgeKey.Service binaries to
    "C:\Program Files\RidgeKey", prepares "%PROGRAMDATA%\RidgeKey" with restricted
    NTFS ACLs (SYSTEM + Administrators only), and registers/starts the
    RidgeKeyService Windows service (Automatic, Delayed Start).

    If -CredentialProviderDll and -CredentialProviderClsid are provided (once M7
    is built), also registers the COM Credential Provider DLL for Windows logon.
    The standard Windows password provider is never disabled.

.PARAMETER ServiceSourceDir
    Folder containing built Release files for RidgeKey.Service.
    Defaults to src\RidgeKey.Service\bin\Release\net48 relative to the repo root.

.PARAMETER InstallDir
    Target installation folder. Defaults to "C:\Program Files\RidgeKey".

.PARAMETER DataDir
    Target data folder for logon templates and credentials.
    Defaults to "$env:ProgramData\RidgeKey".

.PARAMETER CredentialProviderDll
    Optional path to RidgeKey.CredentialProvider.dll (M7). If omitted, only
    RidgeKey.Service is installed.

.PARAMETER CredentialProviderClsid
    CLSID string (e.g. "{XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX}") for the
    Credential Provider. Required when -CredentialProviderDll is specified.

.PARAMETER NoStart
    Register the service without starting it immediately.

.PARAMETER WhatIf
    Preview actions without modifying the system.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [string]$ServiceSourceDir,
    [string]$InstallDir = 'C:\Program Files\RidgeKey',
    [string]$DataDir = "$env:ProgramData\RidgeKey",
    [string]$CredentialProviderDll,
    [string]$CredentialProviderClsid,
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'

$ServiceName = 'RidgeKeyService'
$ServiceDisplayName = 'RidgeKey Fingerprint Verification Service'
$ServiceDescription = 'Hosts the Mantra MFS100 SDK and verifies fingerprints for RidgeKey.'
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

function Set-RestrictedDirectoryAcl([string]$Path) {
    $acl = New-Object System.Security.AccessControl.DirectorySecurity
    $acl.SetAccessRuleProtection($true, $false) # disable inheritance, drop inherited rules

    $systemSid = New-Object System.Security.Principal.SecurityIdentifier([System.Security.Principal.WellKnownSidType]::LocalSystemSid, $null)
    $adminsSid = New-Object System.Security.Principal.SecurityIdentifier([System.Security.Principal.WellKnownSidType]::BuiltinAdministratorsSid, $null)
    $inherit = [System.Security.AccessControl.InheritanceFlags]::ContainerInherit -bor [System.Security.AccessControl.InheritanceFlags]::ObjectInherit
    $prop = [System.Security.AccessControl.PropagationFlags]::None
    $allow = [System.Security.AccessControl.AccessControlType]::Allow
    $full = [System.Security.AccessControl.FileSystemRights]::FullControl

    $acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule($systemSid, $full, $inherit, $prop, $allow)))
    $acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule($adminsSid, $full, $inherit, $prop, $allow)))
    Set-Acl -Path $Path -AclObject $acl
}

if (-not $WhatIfPreference -and -not (Test-IsAdministrator)) {
    throw 'install.ps1 must be run from an elevated (Administrator) PowerShell prompt.'
}

if ([string]::IsNullOrWhiteSpace($ServiceSourceDir)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $ServiceSourceDir = Join-Path $repoRoot 'src\RidgeKey.Service\bin\Release\net48'
}

$serviceExeSource = Join-Path $ServiceSourceDir 'RidgeKey.Service.exe'
if (-not (Test-Path -LiteralPath $serviceExeSource -PathType Leaf)) {
    throw "RidgeKey.Service.exe not found at '$serviceExeSource'. Build Release first: dotnet build src/RidgeKey.Service/RidgeKey.Service.csproj -c Release"
}

$registerProvider = -not [string]::IsNullOrWhiteSpace($CredentialProviderDll)
if ($registerProvider) {
    if (-not (Test-Path -LiteralPath $CredentialProviderDll -PathType Leaf)) {
        throw "Credential Provider DLL not found at '$CredentialProviderDll'."
    }
    if ([string]::IsNullOrWhiteSpace($CredentialProviderClsid)) {
        throw '-CredentialProviderClsid is required when -CredentialProviderDll is specified.'
    }
    Assert-ClsidFormat $CredentialProviderClsid
}

# 1. Stop existing service if present so binaries can be overwritten
$existingService = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($existingService -and $existingService.Status -ne 'Stopped') {
    if ($PSCmdlet.ShouldProcess($ServiceName, 'Stop existing service')) {
        Stop-Service -Name $ServiceName -Force
        $existingService.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(15))
    }
}

# 2. Copy service binaries to InstallDir
if ($PSCmdlet.ShouldProcess($InstallDir, "Copy RidgeKey.Service files from '$ServiceSourceDir'")) {
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    Get-ChildItem -LiteralPath $ServiceSourceDir -File | Where-Object {
        $_.Extension -in '.exe', '.dll', '.config'
    } | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $InstallDir $_.Name) -Force
    }
}

# 3. Create restricted data directory
if ($PSCmdlet.ShouldProcess($DataDir, 'Create data folder and apply SYSTEM + Administrators ACL')) {
    New-Item -ItemType Directory -Path $DataDir -Force | Out-Null
    Set-RestrictedDirectoryAcl -Path $DataDir
}

# 4. Register (or update) RidgeKeyService
$installedExe = Join-Path $InstallDir 'RidgeKey.Service.exe'
$binPathQuoted = '"' + $installedExe + '"'
if (-not $existingService) {
    if ($PSCmdlet.ShouldProcess($ServiceName, "Create Windows service pointing to $binPathQuoted")) {
        & sc.exe create $ServiceName binPath= $binPathQuoted start= delayed-auto obj= LocalSystem DisplayName= $ServiceDisplayName | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "sc.exe create failed with exit code $LASTEXITCODE." }
    }
} else {
    if ($PSCmdlet.ShouldProcess($ServiceName, "Update Windows service binPath to $binPathQuoted")) {
        & sc.exe config $ServiceName binPath= $binPathQuoted start= delayed-auto obj= LocalSystem DisplayName= $ServiceDisplayName | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "sc.exe config failed with exit code $LASTEXITCODE." }
    }
}

if ($PSCmdlet.ShouldProcess($ServiceName, 'Set service description and failure recovery')) {
    & sc.exe description $ServiceName $ServiceDescription | Out-Host
    & sc.exe failure $ServiceName reset= 86400 actions= restart/5000/restart/15000/""/0 | Out-Host
}

# 5. Optional: copy and register Credential Provider DLL (M7)
if ($registerProvider) {
    $installedDll = Join-Path $InstallDir 'RidgeKey.CredentialProvider.dll'
    if ($PSCmdlet.ShouldProcess($installedDll, "Copy Credential Provider DLL from '$CredentialProviderDll'")) {
        Copy-Item -LiteralPath $CredentialProviderDll -Destination $installedDll -Force
    }

    $clsidKey = Join-Path $ClsidRegRoot $CredentialProviderClsid
    $inprocKey = Join-Path $clsidKey 'InprocServer32'
    $cpKey = Join-Path $ProviderRegRoot $CredentialProviderClsid

    if ($PSCmdlet.ShouldProcess($cpKey, "Register Credential Provider $CredentialProviderClsid")) {
        New-Item -Path $clsidKey -Force | Out-Null
        Set-ItemProperty -Path $clsidKey -Name '(Default)' -Value 'RidgeKey'

        New-Item -Path $inprocKey -Force | Out-Null
        Set-ItemProperty -Path $inprocKey -Name '(Default)' -Value $installedDll
        Set-ItemProperty -Path $inprocKey -Name 'ThreadingModel' -Value 'Apartment'

        New-Item -Path $cpKey -Force | Out-Null
        Set-ItemProperty -Path $cpKey -Name '(Default)' -Value 'RidgeKey'
    }
}

# 6. Start service unless -NoStart was passed
if (-not $NoStart) {
    if ($PSCmdlet.ShouldProcess($ServiceName, 'Start Windows service')) {
        Start-Service -Name $ServiceName
        $svc = Get-Service -Name $ServiceName
        Write-Host "Service '$ServiceName' status: $($svc.Status)"
    }
}

Write-Host 'RidgeKey install complete.'
if (-not $registerProvider) {
    Write-Host 'Note: Credential Provider was not registered (no -CredentialProviderDll specified; M7 pending).'
}
