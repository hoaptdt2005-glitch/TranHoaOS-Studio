#Requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-Administrator {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Vui long chay script voi quyen Administrator.'
    }
}

function Get-WindowsBootManagerId {
    $raw = (& bcdedit.exe /enum firmware | Out-String)
    if ($LASTEXITCODE -ne 0) {
        throw "Khong the doc UEFI firmware boot entries (bcdedit exit code $LASTEXITCODE)."
    }

    # Split into entry blocks separated by blank lines
    $blocks = $raw -split "(\r?\n){2,}"
    foreach ($block in $blocks) {
        if ($block -match '(?im)^\s*path\s+\\EFI\\Microsoft\\Boot\\bootmgfw\.efi\s*$') {
            if ($block -match '(?im)^\s*identifier\s+(\{[^\}]+\})\s*$') {
                return $Matches[1]
            }
        }
    }

    # Fallback: {bootmgr} standard alias if present
    if ($raw -match '(?im)^\s*identifier\s+\{bootmgr\}\s*$') {
        return '{bootmgr}'
    }

    throw 'Khong tim thay Windows Boot Manager (\EFI\Microsoft\Boot\bootmgfw.efi) trong UEFI firmware.'
}

try {
    Assert-Administrator

    Write-Host '=== Gaming Mode (One-Shot Clean UEFI Boot) ===' -ForegroundColor Cyan
    $winBootId = Get-WindowsBootManagerId
    Write-Host "[OK] Tim thay Windows Boot Manager nguyen ban: $winBootId" -ForegroundColor Green

    # Set one-shot bootsequence ONLY for the next reboot.
    # Subsequent normal boots automatically return to the default displayorder (HackBGRT).
    & bcdedit.exe /set '{fwbootmgr}' bootsequence $winBootId | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Khong the thiet lap bootsequence (bcdedit exit code $LASTEXITCODE)."
    }

    Write-Host '[OK] Da dat lan khoi dong ke tiep la Windows Boot Manager sach 100%.' -ForegroundColor Green
    Write-Host '     (Lan bat may tiep theo sau khi choi game se tu dong quay lai Boot Logo dep.)' -ForegroundColor DarkGray
    Write-Host ''
    $ans = Read-Host 'Khoi dong lai ngay bay gio de vao Gaming Mode? (Y/N)'
    if ($ans -match '^(y|yes)$') {
        Write-Host 'Dang khoi dong lai vao Clean Gaming Mode...' -ForegroundColor Yellow
        & shutdown.exe /r /t 2 /c 'Switching to Clean UEFI Gaming Mode'
    } else {
        Write-Host 'Da luu cau hinh. Lan Restart tiep theo se tu dong vao Clean Gaming Mode.' -ForegroundColor Cyan
    }
} catch {
    Write-Host "[ERROR] $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
