#Requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host '[ERROR] Vui long chay script voi quyen Administrator.' -ForegroundColor Red
    exit 1
}

Write-Host '=== Khoi phuc cai dat Windows 11 ve mac dinh ===' -ForegroundColor Yellow

# Remove Machine Policies added by optimizer
$removeItems = @(
    @{ Path='HKLM:\SOFTWARE\Policies\Microsoft\Dsh'; Name='AllowNewsAndInterests' },
    @{ Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\Explorer'; Name='DisableSearchBoxSuggestions' },
    @{ Path='HKLM:\SOFTWARE\Policies\Microsoft\Edge'; Name='StartupBoostEnabled' },
    @{ Path='HKLM:\SOFTWARE\Policies\Microsoft\Edge'; Name='BackgroundModeEnabled' },
    @{ Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\System'; Name='DisableAcrylicBackgroundOnLogon' },
    @{ Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection'; Name='AllowTelemetry' }
)
foreach ($item in $removeItems) {
    if (Test-Path $item.Path) {
        Remove-ItemProperty -Path $item.Path -Name $item.Name -ErrorAction SilentlyContinue
    }
}

# Remove custom Lock Screen CSP policy
if (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP') {
    Remove-Item -Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP' -Recurse -Force -ErrorAction SilentlyContinue
}

# Restore Win 11 default right-click context menu
if (Test-Path 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}') {
    Remove-Item -Path 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}' -Recurse -Force -ErrorAction SilentlyContinue
}

# Re-enable Telemetry service
Set-Service -Name 'DiagTrack' -StartupType Automatic -ErrorAction SilentlyContinue
Start-Service -Name 'DiagTrack' -ErrorAction SilentlyContinue

# Restore Balanced Power Plan
powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e 2>$null

# Import latest HKCU backup if present
$bkRoot = Join-Path $PSScriptRoot 'backups'
if (Test-Path -LiteralPath $bkRoot) {
    $latest = Get-ChildItem -LiteralPath $bkRoot -Directory | Sort-Object Name -Descending | Select-Object -First 1
    if ($latest) {
        Get-ChildItem -LiteralPath $latest.FullName -Filter '*.reg' | ForEach-Object {
            & reg.exe import $_.FullName 2>$null | Out-Null
        }
        Write-Host "[OK] Da khoi phuc HKCU tu backup: $($latest.FullName)" -ForegroundColor Green
    }
}

Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) {
    Start-Process explorer.exe
}
Write-Host '[OK] Da khoi phuc ve cai dat goc thanh cong!' -ForegroundColor Green
