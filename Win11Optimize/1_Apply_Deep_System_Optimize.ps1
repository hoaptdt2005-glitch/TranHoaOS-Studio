#Requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-Administrator {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Vui long chay script voi quyen Administrator.'
    }
}

function Set-RegVal {
    param([string]$Path, [string]$Name, $Value, [string]$Type = 'DWord')
    if (-not (Test-Path $Path)) { New-Item -Path $Path -Force | Out-Null }
    New-ItemProperty -Path $Path -Name $Name -Value $Value -PropertyType $Type -Force | Out-Null
}

try {
    Start-Transcript -Path (Join-Path $PSScriptRoot 'last_run.log') -Force | Out-Null
    Assert-Administrator
    Write-Host '=== Windows 11 Deep System Optimization (Gaming & Anti-Cheat Safe) ===' -ForegroundColor Cyan

    # 1. Disable Widgets (News & Interests) cleanly via Machine Policy
    Set-RegVal 'HKLM:\SOFTWARE\Policies\Microsoft\Dsh' 'AllowNewsAndInterests' 0
    Write-Host '[OK] Da tat Widgets thoi tiet & News (Policy).' -ForegroundColor Green

    # 2. Disable Bing Web Search in Start Menu via Machine Policy
    Set-RegVal 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Explorer' 'DisableSearchBoxSuggestions' 1
    Write-Host '[OK] Da tat goi y Bing trong Start Search.' -ForegroundColor Green

    # 3. Permanently disable Microsoft Edge Startup Boost & Background Mode
    $edgePol = 'HKLM:\SOFTWARE\Policies\Microsoft\Edge'
    Set-RegVal $edgePol 'StartupBoostEnabled' 0
    Set-RegVal $edgePol 'BackgroundModeEnabled' 0
    Write-Host '[OK] Da tat vinh vien Edge Startup Boost & Background Mode.' -ForegroundColor Green

    # 4. Disable Lock Screen Acrylic blur + set crisp 1920x1080 Lock Screen image
    Set-RegVal 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System' 'DisableAcrylicBackgroundOnLogon' 1
    $lockImgSrc = 'C:\Users\admin\.gemini\antigravity\scratch\DualBootLogo\assets\splash_preview_1920x1080.png'
    if (Test-Path -LiteralPath $lockImgSrc) {
        $lockImgDest = 'C:\ProgramData\Win11Optimize\lockscreen_1920x1080.png'
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $lockImgDest) | Out-Null
        Copy-Item -LiteralPath $lockImgSrc -Destination $lockImgDest -Force
        $csp = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP'
        Set-RegVal $csp 'LockScreenImagePath' $lockImgDest 'String'
        Set-RegVal $csp 'LockScreenImageUrl' $lockImgDest 'String'
        Set-RegVal $csp 'LockScreenImageStatus' 1
        Write-Host "[OK] Da dat anh Lock Screen 1920x1080 net cang (tat blur): $lockImgDest" -ForegroundColor Green
    }

    # 5. Disable unnecessary Telemetry services (keeps Defender, TPM, Update, Xbox, Anti-Cheat 100% intact)
    foreach ($svcName in @('DiagTrack', 'dmwappushservice')) {
        $svc = Get-Service -Name $svcName -ErrorAction SilentlyContinue
        if ($svc) {
            if ($svc.Status -ne 'Stopped') { Stop-Service -Name $svcName -Force -ErrorAction SilentlyContinue }
            Set-Service -Name $svcName -StartupType Disabled -ErrorAction SilentlyContinue
            Write-Host "[OK] Da tat dich vu Telemetry: $svcName" -ForegroundColor Green
        }
    }
    Set-RegVal 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection' 'AllowTelemetry' 0

    # 6. Enable Hardware-Accelerated GPU Scheduling (HAGS) for NVIDIA GPU
    Set-RegVal 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers' 'HwSchMode' 2
    Write-Host '[OK] Da bat Hardware-Accelerated GPU Scheduling (HAGS = 2).' -ForegroundColor Green

    # 7. Enable Ultimate Performance Power Plan
    $plans = powercfg /list | Out-String
    if ($plans -notmatch 'Ultimate Performance|Hiệu năng tối đa') {
        $dup = (powercfg /duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61 | Out-String)
        if ($dup -match '([0-9a-fA-F\-]{36})') {
            powercfg /setactive $Matches[1] | Out-Null
            Write-Host "[OK] Da kich hoat Ultimate Performance ($($Matches[1]))." -ForegroundColor Green
        }
    } else {
        Write-Host '[OK] Power Plan hieu nang cao da san sang.' -ForegroundColor Green
    }

    # 8. Safe cleanup of temporary files
    $freedBytes = 0
    foreach ($tmp in @($env:TEMP, 'C:\Windows\Temp')) {
        if (Test-Path -LiteralPath $tmp) {
            Get-ChildItem -LiteralPath $tmp -Force -ErrorAction SilentlyContinue | ForEach-Object {
                try {
                    $size = if ($_.PSIsContainer) { 0 } else { $_.Length }
                    Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction Stop
                    $freedBytes += $size
                } catch { }
            }
        }
    }
    Write-Host ("[OK] Da don file tam an toan (~{0} MB)." -f [math]::Round($freedBytes / 1MB, 1)) -ForegroundColor Green

    # 9. Restart Explorer to apply Widgets/Policy immediately
    Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) {
        Start-Process explorer.exe
    }

    # 10. Optional UI polish tools via winget
    Write-Host ''
    $installTtb = Read-Host 'Ban co muon cai them TranslucentTB (Taskbar trong suot cuc dep voi Lively Wallpaper) qua winget? (Y/N)'
    if ($installTtb -match '^(y|yes)$') {
        & winget.exe install --id CharlesMilette.TranslucentTB --accept-package-agreements --accept-source-agreements
    }

    $installWh = Read-Host 'Ban co muon cai them Windhawk (tuy bien sau Taskbar/Start Menu kieu toi gian)? (Y/N)'
    if ($installWh -match '^(y|yes)$') {
        & winget.exe install --id RamenSoftware.Windhawk --accept-package-agreements --accept-source-agreements
    }

    Write-Host ''
    Write-Host '=== HOAN TAT TOI UU HE THONG! Khoi dong lai may 1 lan de ap dung day du HAGS & Policy. ===' -ForegroundColor Cyan
} catch {
    Write-Host "[ERROR] $($_.Exception.Message)" -ForegroundColor Red
    exit 1
} finally {
    Stop-Transcript -ErrorAction SilentlyContinue | Out-Null
}
