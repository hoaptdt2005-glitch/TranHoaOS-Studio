$ErrorActionPreference = 'Stop'
$scratch  = 'C:\Users\admin\.gemini\antigravity\scratch'
$studio   = Join-Path $scratch 'TranHoaOSStudio'
$liteWall = Join-Path $scratch 'LiteWall'
$bootDir  = Join-Path $scratch 'BootIntro'
$dualBoot = Join-Path $scratch 'DualBootLogo'
$winOpt   = Join-Path $scratch 'Win11Optimize'
$outRoot  = Join-Path $scratch 'TranHoaOS_Release'
$stageDir = Join-Path $outRoot '_stage_portable'

if (Test-Path $outRoot) { Remove-Item $outRoot -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

# 1. Core executables
Copy-Item (Join-Path $studio 'TranHoaOSStudio.exe') $stageDir
Copy-Item (Join-Path $liteWall 'LiteWall.exe') $stageDir

# 2. Brand assets (icon, mark, 60fps HTML)
$brandDest = Join-Path $stageDir 'brand'
New-Item -ItemType Directory -Force -Path $brandDest | Out-Null
foreach ($f in @('TranHoaDev.ico', 'TranHoaDev_mark.png', 'TranHoaDev_Signature_Brand.html')) {
    $src = Join-Path $studio "brand\$f"
    if (Test-Path $src) { Copy-Item $src $brandDest }
}

# 3. Hardware-accelerated mpv runtime
$mpvDest = Join-Path $stageDir 'mpv'
New-Item -ItemType Directory -Force -Path $mpvDest | Out-Null
Copy-Item (Join-Path $bootDir 'mpv\*') $mpvDest -Force

# 4. Default 4K live wallpaper + thumbnail (compact 4.5MB)
$wallDest = Join-Path $stageDir 'wallpapers'
New-Item -ItemType Directory -Force -Path $wallDest | Out-Null
$defMp4 = Join-Path $liteWall 'wallpapers\live4k_galaxy-eye-anime-girl-4k-live-wallpaper-1080-p-60-fps.mp4'
if (Test-Path $defMp4) {
    Copy-Item $defMp4 $wallDest
    if (Test-Path "$defMp4.jpg") { Copy-Item "$defMp4.jpg" $wallDest }
}

# 5. DualBootLogo scripts + TranHoaDev UEFI splash assets
$dbDest = Join-Path $stageDir 'DualBootLogo'
New-Item -ItemType Directory -Force -Path (Join-Path $dbDest 'assets') | Out-Null
Copy-Item (Join-Path $dualBoot '*.ps1') $dbDest -ErrorAction SilentlyContinue
Copy-Item (Join-Path $dualBoot '*.bat') $dbDest -ErrorAction SilentlyContinue
Copy-Item (Join-Path $dualBoot 'prepare_boot_image.py') $dbDest -ErrorAction SilentlyContinue
Copy-Item (Join-Path $dualBoot 'assets\splash.bmp') (Join-Path $dbDest 'assets') -ErrorAction SilentlyContinue
Copy-Item (Join-Path $dualBoot 'assets\splash_preview_1920x1080.png') (Join-Path $dbDest 'assets') -ErrorAction SilentlyContinue

# 6. Win11Optimize scripts
$optDest = Join-Path $stageDir 'Win11Optimize'
New-Item -ItemType Directory -Force -Path $optDest | Out-Null
Copy-Item (Join-Path $winOpt '*.ps1') $optDest -ErrorAction SilentlyContinue
Copy-Item (Join-Path $winOpt '*.bat') $optDest -ErrorAction SilentlyContinue

# 7. Clean Uninstaller
$uninst = @'
@echo off
title Go cai dat TranHoaOS Studio
taskkill /F /IM TranHoaOSStudio.exe >nul 2>&1
taskkill /F /IM LiteWall.exe >nul 2>&1
taskkill /F /IM mpv.exe >nul 2>&1
powershell -NoProfile -ExecutionPolicy Bypass -Command "Unregister-ScheduledTask -TaskName 'TranHoaDev_LiteWall_Instant','TranHoaDev_OSStudio_Instant','TranHoaDev_TranslucentTB_Instant' -Confirm:$false -ErrorAction SilentlyContinue"
del "%USERPROFILE%\Desktop\TranHoaOS Studio.lnk" >nul 2>&1
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\TranHoaOS Studio.lnk" >nul 2>&1
echo Da go cai dat thanh cong TranHoaOS Studio! Ban co the xoa thu muc nay.
pause
'@
Set-Content -Path (Join-Path $stageDir 'Uninstall.bat') -Value $uninst -Encoding ASCII

# 8. Build Portable ZIP (Optimal compression)
$portableZip = Join-Path $outRoot 'TranHoaOS_Studio_Portable_v3.1.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $portableZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

# 9. Compile Single-File Self-Extracting Setup EXE with embedded payload.zip + TranHoaDev icon!
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
$setupExe = Join-Path $outRoot 'TranHoaOS_Studio_Setup_v3.1.exe'
$icoPath  = Join-Path $studio 'brand\TranHoaDev.ico'
$setupCs  = Join-Path $studio 'release_builder\SetupInstaller.cs'

& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$setupExe" "/win32icon:$icoPath" "/resource:$portableZip,payload.zip" "/reference:$wpf\PresentationCore.dll" "/reference:$wpf\PresentationFramework.dll" "/reference:$wpf\WindowsBase.dll" /reference:System.Xaml.dll /reference:System.IO.Compression.dll $setupCs
if ($LASTEXITCODE -ne 0) { throw "Bien dich Setup EXE that bai (exit code $LASTEXITCODE)." }

# Compute SHA-256 checksums for distribution verification
$hExe = (Get-FileHash $setupExe -Algorithm SHA256).Hash
$hZip = (Get-FileHash $portableZip -Algorithm SHA256).Hash
$szExe = [math]::Round((Get-Item $setupExe).Length / 1MB, 2)
$szZip = [math]::Round((Get-Item $portableZip).Length / 1MB, 2)

# Clean staging folder
Remove-Item $stageDir -Recurse -Force

Write-Host "[OK] Single-File Setup EXE : $setupExe ($szExe MB) | SHA256: $hExe" -ForegroundColor Green
Write-Host "[OK] Portable ZIP          : $portableZip ($szZip MB) | SHA256: $hZip" -ForegroundColor Cyan
