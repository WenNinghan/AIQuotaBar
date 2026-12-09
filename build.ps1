param(
    [string]$OutPath = ""
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not [string]::IsNullOrWhiteSpace($env:TEMP) -and -not $env:TEMP.StartsWith('C:\', [StringComparison]::OrdinalIgnoreCase)) {
    $tmpDir = $env:TEMP
} else {
    $tmpDir = Join-Path $root '.tmp'
}
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null
$env:TEMP = $tmpDir
$env:TMP  = $tmpDir

$srcDir = Join-Path $root 'src'
$outExe = if ([string]::IsNullOrWhiteSpace($OutPath)) { Join-Path $root 'AIQuotaBar.exe' } else { $OutPath }
$manifest = Join-Path $root 'app.manifest'
$sysRoot = if ([string]::IsNullOrWhiteSpace($env:SystemRoot)) { 'C:\Windows' } else { $env:SystemRoot }
$fw = Join-Path $sysRoot 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'

if (-not (Test-Path $csc)) {
    throw "Could not find .NET Framework 4.x compiler at $csc"
}

$refs = @(
    "$fw\System.dll",
    "$fw\System.Core.dll",
    "$fw\System.Drawing.dll",
    "$fw\System.Windows.Forms.dll",
    "$fw\System.Web.Extensions.dll",
    "$fw\System.Xaml.dll",
    "$fw\WPF\WindowsBase.dll",
    "$fw\WPF\PresentationCore.dll",
    "$fw\WPF\PresentationFramework.dll",
    "$fw\WPF\UIAutomationClient.dll",
    "$fw\WPF\UIAutomationTypes.dll"
)

$sources = Get-ChildItem -Path $srcDir -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }

$argsList = @(
    '/nologo',
    '/warn:4',
    '/target:winexe',
    '/optimize+',
    '/platform:x64',
    '/utf8output',
    "/out:$outExe"
)
if (Test-Path $manifest) {
    $argsList += "/win32manifest:$manifest"
}
foreach ($r in $refs) {
    $argsList += "/reference:$r"
}
$argsList += $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}
$item = Get-Item $outExe
$sizeKb = [Math]::Round($item.Length / 1024.0, 1)
Write-Host "Build succeeded: $outExe ($($item.Length) bytes / $sizeKb KB)"
