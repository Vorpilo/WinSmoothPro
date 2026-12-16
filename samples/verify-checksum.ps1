<#
.SYNOPSIS
    Verifies the SHA-256 checksum of a downloaded WinSmoothPro executable against SHA256SUMS.txt.

.EXAMPLE
    .\verify-checksum.ps1 -ExePath ".\WinSmoothPro-v1.0.0-win-x64.exe" -ChecksumFile ".\SHA256SUMS.txt"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath,

    [Parameter(Mandatory = $true)]
    [string]$ChecksumFile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not (Test-Path $ExePath)) {
    throw "Executable not found: $ExePath"
}
if (-not (Test-Path $ChecksumFile)) {
    throw "Checksum file not found: $ChecksumFile"
}

$exeName = Split-Path -Leaf $ExePath
$actualHash = (Get-FileHash -Path $ExePath -Algorithm SHA256).Hash.ToUpperInvariant()

$expectedLine = Get-Content -Path $ChecksumFile | Where-Object { $_ -match [regex]::Escape($exeName) } | Select-Object -First 1
if (-not $expectedLine) {
    throw "No checksum entry found for '$exeName' in $ChecksumFile"
}

$expectedHash = ($expectedLine -split '\s+')[0].Trim().ToUpperInvariant()

Write-Host "File:     $exeName"
Write-Host "Expected: $expectedHash"
Write-Host "Actual:   $actualHash"

if ($actualHash -eq $expectedHash) {
    Write-Host "`n[PASS] SHA-256 checksum matches!" -ForegroundColor Green
    exit 0
}
else {
    Write-Host "`n[FAIL] Checksum mismatch! Do not run this file." -ForegroundColor Red
    exit 1
}
