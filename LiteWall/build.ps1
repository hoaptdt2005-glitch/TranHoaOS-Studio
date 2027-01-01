$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'

if (-not (Test-Path -LiteralPath $csc)) {
    throw "Khong tim thay C# compiler tai $csc"
}

$outExe = Join-Path $root 'LiteWall.exe'
$sources = @(
    (Join-Path $root 'Win32DesktopHost.cs'),
    (Join-Path $root 'FullscreenMonitor.cs'),
    (Join-Path $root 'ConfigStore.cs'),
    (Join-Path $root 'Program.cs')
)

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/out:$outExe",
    "/reference:$wpf\PresentationCore.dll",
    "/reference:$wpf\PresentationFramework.dll",
    "/reference:$wpf\WindowsBase.dll",
    '/reference:System.Xaml.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll'
) + $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Bien dich LiteWall.exe that bai (exit code $LASTEXITCODE)."
}

$fi = Get-Item $outExe
Write-Host ("[OK] Bien dich thanh cong: {0} ({1} KB)" -f $fi.FullName, [math]::Round($fi.Length / 1KB, 1)) -ForegroundColor Green
