param(
    [Parameter(Mandatory=$true)][string]$Version,
    [Parameter(Mandatory=$true)][string]$ExeSha256,
    [Parameter(Mandatory=$true)][string]$ZipSha256
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

$scoop = Join-Path $root 'scoop\aiquotabar.json'
$scText = Get-Content $scoop -Raw
$scText = $scText -replace '"version":\s*"[^"]+"', "`"version`": `"$Version`""
$scText = $scText -replace 'download/v[^/]+/', "download/v$Version/"
$scText = $scText -replace '"hash":\s*"[^"]+"', "`"hash`": `"$($ZipSha256.ToLowerInvariant())`""
Set-Content -Path $scoop -Value $scText -Encoding UTF8

foreach ($wf in @('winget\WenNinghan.AIQuotaBar.yaml', 'winget\WenNinghan.AIQuotaBar.installer.yaml', 'winget\WenNinghan.AIQuotaBar.locale.en-US.yaml')) {
    $fp = Join-Path $root $wf
    $t = Get-Content $fp -Raw
    $t = $t -replace 'PackageVersion:\s*\S+', "PackageVersion: $Version"
    $t = $t -replace 'download/v[^/]+/', "download/v$Version/"
    $t = $t -replace 'InstallerSha256:\s*\S+', "InstallerSha256: $($ExeSha256.ToUpperInvariant())"
    Set-Content -Path $fp -Value $t -Encoding UTF8
}

Write-Host "Updated Scoop and WinGet manifests to v$Version"
