<#
.SYNOPSIS
    Creates a convenient Desktop shortcut for WinSmoothPro.exe.

.EXAMPLE
    .\create-desktop-shortcut.ps1 -ExePath "C:\Tools\WinSmoothPro-v1.2.1-win-x64-portable.exe"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$resolvedExe = (Resolve-Path -Path $ExePath).Path
$desktop = [Environment]::GetFolderPath("Desktop")
$shortcutPath = Join-Path $desktop "WinSmooth Pro.lnk"

$wshShell = New-Object -ComObject WScript.Shell
$shortcut = $wshShell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $resolvedExe
$shortcut.WorkingDirectory = Split-Path -Parent $resolvedExe
$shortcut.Description = "WinSmooth Pro — Compact Windows 10 & 11 Performance & Cleanup Utility"
$shortcut.Save()

Write-Host "Desktop shortcut created: $shortcutPath" -ForegroundColor Green
