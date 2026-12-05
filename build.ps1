$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$tmpDir = Join-Path $root '.tmp'
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null
$env:TEMP = $tmpDir
$env:TMP  = $tmpDir

$srcDir = Join-Path $root 'src'
$outExe = Join-Path $root 'AIQuotaBar.exe'
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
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

$sources = Get-ChildItem -Path $srcDir -Filter '*.cs' | ForEach-Object { $_.FullName }

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:x64',
    '/utf8output',
    "/out:$outExe"
)
foreach ($r in $refs) {
    $argsList += "/reference:$r"
}
$argsList += $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}
Write-Host "Build succeeded: $outExe"
