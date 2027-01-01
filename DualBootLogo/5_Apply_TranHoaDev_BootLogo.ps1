#Requires -RunAsAdministrator
$ErrorActionPreference = "Stop"

$srcBmp = "C:\Users\admin\.gemini\antigravity\scratch\DualBootLogo\assets\splash.bmp"
if (!(Test-Path $srcBmp)) {
    Write-Host "[LOI] Khong tim thay file logo: $srcBmp" -ForegroundColor Red
    exit 1
}

Write-Host "=== CAP NHAT LOGO KHOI DONG UEFI TRANHOADEV ===" -ForegroundColor Cyan
$mounted = $false
try {
    mountvol S: /S
    $mounted = $true
    $destDir = "S:\EFI\HackBGRT"
    if (!(Test-Path $destDir)) {
        Write-Host "[LOI] Chua cai HackBGRT tai $destDir. Hay chay 1_Install_DualBootLogo.bat truoc." -ForegroundColor Red
        exit 1
    }
    Copy-Item -Path $srcBmp -Destination "$destDir\splash.bmp" -Force
    $f = Get-Item "$destDir\splash.bmp"
    Write-Host "[OK] Da ghi de thanh cong logo TranHoaDev ($($f.Length) bytes) vao S:\EFI\HackBGRT\splash.bmp" -ForegroundColor Green
    Write-Host "     Khi khoi dong lai may, logo TranHoaDev se hien NGAY DAU TIEN truoc man hinh nhap mat khau!" -ForegroundColor Yellow
}
finally {
    if ($mounted) {
        mountvol S: /D | Out-Null
    }
}
