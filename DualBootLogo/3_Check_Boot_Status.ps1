#Requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host '[ERROR] Vui long chay script voi quyen Administrator.' -ForegroundColor Red
    exit 1
}

Write-Host '=== Kiem tra trang thai UEFI Boot & HackBGRT ===' -ForegroundColor Cyan
Write-Host "Firmware Type : $($env:firmware_type)"
try {
    Write-Host "Secure Boot   : $(Confirm-SecureBootUEFI)"
} catch {
    Write-Host "Secure Boot   : Khong doc duoc ($($_.Exception.Message))" -ForegroundColor Yellow
}

Write-Host ''
Write-Host '--- UEFI Firmware Boot Entries (bcdedit /enum firmware) ---' -ForegroundColor Cyan
& bcdedit.exe /enum firmware

$setupExe = Join-Path $PSScriptRoot 'HackBGRT\HackBGRT-2.6.0\setup.exe'
if (Test-Path -LiteralPath $setupExe) {
    Write-Host ''
    Write-Host '--- HackBGRT Boot Log ---' -ForegroundColor Cyan
    Push-Location (Split-Path -Parent $setupExe)
    try {
        & $setupExe batch show-boot-log
    } finally {
        Pop-Location
    }
}
