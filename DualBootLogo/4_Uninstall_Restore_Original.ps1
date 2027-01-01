#Requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host '[ERROR] Vui long chay script voi quyen Administrator.' -ForegroundColor Red
    exit 1
}

$hackDir  = Join-Path $PSScriptRoot 'HackBGRT\HackBGRT-2.6.0'
$setupExe = Join-Path $hackDir 'setup.exe'

if (-not (Test-Path -LiteralPath $setupExe)) {
    Write-Host "[ERROR] Khong tim thay $setupExe" -ForegroundColor Red
    exit 1
}

Write-Host '=== Go bo HackBGRT & Khoi phuc UEFI Boot nguyen ban ===' -ForegroundColor Yellow
Push-Location $hackDir
try {
    & $setupExe batch uninstall
    if ($LASTEXITCODE -ne 0) {
        throw "HackBGRT uninstall bao loi (exit code $LASTEXITCODE)."
    }
} finally {
    Pop-Location
}

# Clear any leftover one-shot bootsequence
& bcdedit.exe /deletevalue '{fwbootmgr}' bootsequence 2>$null | Out-Null

$lnkPath = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Gaming Mode (Clean Boot).lnk'
if (Test-Path -LiteralPath $lnkPath) {
    Remove-Item -LiteralPath $lnkPath -Force
    Write-Host "[OK] Da xoa shortcut: $lnkPath" -ForegroundColor Green
}

Write-Host '[OK] Da go bo hoan toan HackBGRT. He thong da tro ve Windows Boot Manager goc.' -ForegroundColor Green
