$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not [string]::IsNullOrWhiteSpace($env:TEMP) -and -not $env:TEMP.StartsWith('C:\', [StringComparison]::OrdinalIgnoreCase)) {
    $tmpDir = Join-Path $env:TEMP 'AIQuotaBar_tests'
} else {
    $tmpDir = Join-Path $root '.tmp\tests'
}
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null
$env:TEMP = $tmpDir
$env:TMP  = $tmpDir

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

$sources = @()
$sources += Get-ChildItem -Path (Join-Path $root 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
$sources += Join-Path $root 'tests\AIQuotaBarTests.cs'

$testExe = Join-Path $tmpDir 'AIQuotaBarTests.exe'
$argsList = @(
    '/nologo',
    '/warn:4',
    '/target:exe',
    '/platform:x64',
    '/utf8output',
    '/main:AIQuotaBar.Tests.TestRunner',
    "/out:$testExe"
)
foreach ($r in $refs) { $argsList += "/reference:$r" }
$argsList += $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Failed to compile test runner ($LASTEXITCODE)"
}

& $testExe
if ($LASTEXITCODE -ne 0) {
    throw "AIQuotaBar test suite failed ($LASTEXITCODE)"
}
