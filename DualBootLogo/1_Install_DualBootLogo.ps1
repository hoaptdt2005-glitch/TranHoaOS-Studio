#Requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-Administrator {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Vui long chay script voi quyen Administrator (Right-click -> Run as administrator).'
    }
}

function Test-BmpHeader {
    param([Parameter(Mandatory)][string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "Khong tim thay file anh BMP: $Path"
    }
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 54 -or $bytes[0] -ne 0x42 -or $bytes[1] -ne 0x4D) {
        throw "File khong phai dinh dang BMP hop le: $Path"
    }
    $pixelOffset = [BitConverter]::ToUInt32($bytes, 10)
    $width       = [BitConverter]::ToInt32($bytes, 18)
    $height      = [Math]::Abs([BitConverter]::ToInt32($bytes, 22))
    $bpp         = [BitConverter]::ToUInt16($bytes, 28)
    $compression = [BitConverter]::ToUInt32($bytes, 30)

    if ($pixelOffset -ne 54 -or $bpp -ne 24 -or $compression -ne 0) {
        throw "BMP khong dung chuan UEFI (can 24-bit khong nen, header 54 byte). Hien tai: offset=$pixelOffset, bpp=$bpp, comp=$compression"
    }
    Write-Host "[OK] splash.bmp hop le: ${width}x${height}, 24-bit uncompressed, 54-byte header." -ForegroundColor Green
}

function Test-BitLockerSafety {
    try {
        $vol = Get-BitLockerVolume -MountPoint 'C:' -ErrorAction Stop
        if ($vol.ProtectionStatus -eq 'On' -or $vol.VolumeStatus -ne 'FullyDecrypted') {
            Write-Host ''
            Write-Host '[CANH BAO] O C: dang bat BitLocker!' -ForegroundColor Red
            Write-Host 'Thay doi UEFI boot khi bat BitLocker se doi BitLocker Recovery Key.' -ForegroundColor Yellow
            Write-Host 'Hay sao luu Recovery Key va tam tat BitLocker truoc khi cai dat.' -ForegroundColor Yellow
            throw 'Dung cai dat de bao ve du lieu BitLocker.'
        }
        Write-Host '[OK] O C: khong bat BitLocker.' -ForegroundColor Green
    } catch [System.Management.Automation.CommandNotFoundException] {
        $out = & manage-bde.exe -status C: 2>&1 | Out-String
        if ($out -match 'Protection On|Encryption in Progress|Used Space Only Encrypted|Fully Encrypted') {
            throw 'O C: dang bat BitLocker. Hay sao luu Recovery Key va tat tam truoc khi cai dat.'
        }
        Write-Host '[OK] O C: khong phat hien BitLocker.' -ForegroundColor Green
    }
}

function New-GamingModeShortcut {
    param(
        [Parameter(Mandatory)][string]$TargetBat
    )
    $desktop = [Environment]::GetFolderPath('Desktop')
    $lnkPath = Join-Path $desktop 'Gaming Mode (Clean Boot).lnk'
    $shell = New-Object -ComObject WScript.Shell
    $sc = $shell.CreateShortcut($lnkPath)
    $sc.TargetPath = $TargetBat
    $sc.WorkingDirectory = Split-Path -Parent $TargetBat
    $sc.Description = 'Khoi dong lai vao Windows Boot Manager nguyen ban (sach 100% cho Anti-Cheat)'
    $sc.IconLocation = 'shell32.dll,238'
    $sc.Save()
    Write-Host "[OK] Da tao shortcut Desktop: $lnkPath" -ForegroundColor Green
}

try {
    Assert-Administrator

    $root       = $PSScriptRoot
    $hackDir    = Join-Path $root 'HackBGRT\HackBGRT-2.6.0'
    $setupExe   = Join-Path $hackDir 'setup.exe'
    $assetBmp   = Join-Path $root 'assets\splash.bmp'
    $targetBmp  = Join-Path $hackDir 'splash.bmp'
    $backupDir  = Join-Path $root ("backups\" + (Get-Date -Format 'yyyyMMdd_HHmmss'))

    Write-Host '=== Dual UEFI Boot Logo Installer (HackBGRT v2.6.0 + Clean Gaming Mode) ===' -ForegroundColor Cyan

    if ($env:firmware_type -ne 'UEFI') {
        throw "He thong khong o che do UEFI (hien tai: $($env:firmware_type))."
    }
    Write-Host '[OK] Che do firmware: UEFI' -ForegroundColor Green

    $sb = try { Confirm-SecureBootUEFI } catch { "Khong doc duoc ($($_.Exception.Message))" }
    Write-Host "[INFO] Secure Boot hien tai: $sb (khuyen nghi: True / Windows UEFI mode)" -ForegroundColor Cyan

    Test-BitLockerSafety
    Test-BmpHeader -Path $assetBmp

    if (-not (Test-Path -LiteralPath $setupExe)) {
        throw "Khong tim thay HackBGRT setup.exe tai: $setupExe"
    }

    # 1. Backup BCD & Firmware Boot Order
    New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
    $bcdBackup = Join-Path $backupDir 'bcd_backup.bcd'
    & bcdedit.exe /export $bcdBackup | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Khong the backup BCD (exit code $LASTEXITCODE)." }
    & bcdedit.exe /enum firmware | Out-File -FilePath (Join-Path $backupDir 'firmware_before.txt') -Encoding UTF8
    Write-Host "[OK] Da sao luu BCD & UEFI boot order tai: $backupDir" -ForegroundColor Green

    # 2. Copy verified 1920x1080 24-bit BMP into HackBGRT folder
    Copy-Item -LiteralPath $assetBmp -Destination $targetBmp -Force
    Write-Host "[OK] Da cap nhat splash.bmp vao thu muc HackBGRT." -ForegroundColor Green

    # 3. Install HackBGRT as a SEPARATE UEFI boot entry (does NOT overwrite Microsoft bootmgfw.efi)
    Write-Host '[STEP] Dang cai dat HackBGRT (che do EFI Entry doc lap, khong ghi de Windows Boot Manager)...' -ForegroundColor Yellow
    Push-Location $hackDir
    try {
        & $setupExe batch disable install enable-bcdedit
        if ($LASTEXITCODE -ne 0) {
            throw "HackBGRT setup.exe bao loi (exit code $LASTEXITCODE). Kiem tra setup-log.txt trong $hackDir."
        }
    } finally {
        Pop-Location
    }

    & bcdedit.exe /enum firmware | Out-File -FilePath (Join-Path $backupDir 'firmware_after.txt') -Encoding UTF8
    Write-Host '[OK] Cai dat HackBGRT thanh cong!' -ForegroundColor Green

    # 4. Create 1-Click Gaming Mode Desktop shortcut
    $gamingBat = Join-Path $root '2_Restart_Gaming_Mode.bat'
    if (Test-Path -LiteralPath $gamingBat) {
        New-GamingModeShortcut -TargetBat $gamingBat
    }

    Write-Host ''
    Write-Host '================ HUONG DAN LAN KHOI DONG DAU TIEN (SECURE BOOT) ================' -ForegroundColor Cyan
    Write-Host 'Lan Restart dau tien sau khi cai, man hinh xanh Shim se hien ra 1 lan duy nhat:' -ForegroundColor White
    Write-Host '  1. Hien "Verification failed: (0x1A) Security Violation" -> Nhan Enter chon [OK]' -ForegroundColor Yellow
    Write-Host '  2. Hien "Press any key to perform MOK management" -> Nhan 1 phim bat ky trong 5 giay' -ForegroundColor Yellow
    Write-Host '  3. Chon: Enroll hash from disk -> chon o EFI -> EFI/ -> HackBGRT/ -> grubx64.efi' -ForegroundColor Yellow
    Write-Host '  4. Chon: Continue -> Yes -> Reboot' -ForegroundColor Yellow
    Write-Host ''
    Write-Host 'Khi muon choi game (Valorant/LoL/FACEIT/EA):' -ForegroundColor Green
    Write-Host '  -> Bam dup shortcut "Gaming Mode (Clean Boot)" tren Desktop!' -ForegroundColor White
    Write-Host '  -> May se reboot thang vao Windows Boot Manager goc cua Microsoft (sach 100%).' -ForegroundColor White
    Write-Host '================================================================================' -ForegroundColor Cyan
} catch {
    Write-Host "[ERROR] $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
