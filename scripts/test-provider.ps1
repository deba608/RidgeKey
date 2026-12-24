<#
.SYNOPSIS
    Builds and runs the credential provider tests with MinGW-w64 g++.
.DESCRIPTION
    Needs no Visual Studio, administrator rights or scanner, and registers nothing with Windows.
    Also links the DLL with g++ as a compile check. That DLL is for testing only: the release build
    uses MSVC (see src\RidgeKey.CredentialProvider\README.md).
.PARAMETER Gxx
    Path to g++.exe. Defaults to the one on PATH, then MSYS2 UCRT64.
#>
param([string]$Gxx)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Gxx) {
    $found = Get-Command g++.exe -ErrorAction SilentlyContinue
    $Gxx = if ($found) { $found.Source } else { 'C:\msys64\ucrt64\bin\g++.exe' }
}
if (-not (Test-Path -LiteralPath $Gxx)) { throw "g++ not found at '$Gxx'. Install MSYS2 UCRT64 gcc or pass -Gxx." }
$env:PATH = (Split-Path -Parent $Gxx) + ';' + $env:PATH

$src = Join-Path $root 'src\RidgeKey.CredentialProvider'
$out = Join-Path $root 'tests\RidgeKey.CredentialProvider.Tests\bin'
New-Item -ItemType Directory -Path $out -Force | Out-Null

$flags = '-std=c++17', '-O1', '-Wall', '-Wextra', '-Werror', '-Wno-cast-function-type', '-static',
         '-DWIN32_LEAN_AND_MEAN', '-DUNICODE', '-D_UNICODE', '-D_WIN32_WINNT=0x0A00'
$sources = (Get-ChildItem -LiteralPath $src -Filter *.cpp).FullName
$libs = '-lsecur32', '-lshlwapi', '-ladvapi32', '-lole32', '-luuid'
$dll = Join-Path $out 'RidgeKey.CredentialProvider.test.dll'
$exe = Join-Path $out 'RidgeKey.CredentialProvider.Tests.exe'

& $Gxx @flags -shared @sources (Join-Path $src 'RidgeKey.CredentialProvider.def') -o $dll @libs
if ($LASTEXITCODE -ne 0) { throw 'DLL build failed.' }
& $Gxx @flags (Join-Path $root 'tests\RidgeKey.CredentialProvider.Tests\main.cpp') @sources -o $exe @libs
if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }

& $exe
exit $LASTEXITCODE
