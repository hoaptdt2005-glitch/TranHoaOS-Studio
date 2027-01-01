$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'

$outExe = Join-Path $root 'TranHoaOSStudio.exe'
$sources = @(
    (Join-Path $root 'AppPaths.cs'),
    (Join-Path $root 'SystemService.cs'),
    (Join-Path $root 'DisplayPowerService.cs'),
    (Join-Path $root 'AnimatedLockOverlay.cs'),
    (Join-Path $root 'CursorThemeManager.cs'),
    (Join-Path $root 'SoftwareManager.cs'),
    (Join-Path $root 'MaintenanceService.cs'),
    (Join-Path $root 'ThumbCacheService.cs'),
    (Join-Path $root 'AutoUpdater.cs'),
    (Join-Path $root 'PerformanceGovernor.cs'),
    (Join-Path $root 'ProcessProbe.cs'),
    (Join-Path $root 'GamingModeEngine.cs'),
    (Join-Path $root 'DesktopWidgets.cs'),
    (Join-Path $root 'OnlineCatalog.cs'),
    (Join-Path $root 'FeatureCatalog.cs'),
    (Join-Path $root 'ProcessStartupManager.cs'),
    (Join-Path $root 'ProfileManager.cs'),
    (Join-Path $root 'IosControls.cs'),
    (Join-Path $root 'MainWindow.cs'),
    (Join-Path $root 'MainWindow.Dashboard.cs'),
    (Join-Path $root 'MainWindow.Explore.cs'),
    (Join-Path $root 'MainWindow.Theme.cs'),
    (Join-Path $root 'MainWindow.System.cs'),
    (Join-Path $root 'MainWindow.SettingsLab.cs'),
    (Join-Path $root 'Program.cs')
)

$icoPath = Join-Path $root 'brand\TranHoaDev.ico'
$argsList = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/out:$outExe",
    "/win32icon:$icoPath",
    "/reference:$wpf\PresentationCore.dll",
    "/reference:$wpf\PresentationFramework.dll",
    "/reference:$wpf\WindowsBase.dll",
    '/reference:System.Xaml.dll',
    '/reference:System.Web.Extensions.dll',
    '/reference:System.Management.dll',
    '/reference:System.ServiceProcess.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll'
) + $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Bien dich TranHoaOSStudio.exe that bai (exit code $LASTEXITCODE)."
}

# Create Desktop & Start Menu shortcuts
$shell = New-Object -ComObject WScript.Shell
$desktopLnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'TranHoaOS Studio.lnk'
$startMenuLnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'TranHoaOS Studio.lnk'

foreach ($lnk in @($desktopLnk, $startMenuLnk)) {
    $sc = $shell.CreateShortcut($lnk)
    $sc.TargetPath = $outExe
    $sc.WorkingDirectory = $root
    $sc.Description = 'TranHoaOS Studio - Windows 11 iOS Control Center'
    $sc.IconLocation = "$icoPath,0"
    $sc.Save()
}

$fi = Get-Item $outExe
Write-Host ("[OK] Bien dich thanh cong: {0} ({1} KB)" -f $fi.FullName, [math]::Round($fi.Length / 1KB, 1)) -ForegroundColor Green
Write-Host "[OK] Da cai dat shortcut Desktop: $desktopLnk" -ForegroundColor Green
Write-Host "[OK] Da cai dat shortcut Start Menu: $startMenuLnk" -ForegroundColor Green
