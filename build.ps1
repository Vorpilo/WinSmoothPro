[CmdletBinding()]
param(
    [switch]$Release
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Require-DotNet10 {
    if (-not (Get-Command 'dotnet' -ErrorAction SilentlyContinue)) {
        Write-Error "Missing required tool 'dotnet' (.NET 10 SDK). Install with: winget install Microsoft.DotNet.SDK.10"
        exit 1
    }
    $sdks = (& dotnet --list-sdks)
    if ($LASTEXITCODE -ne 0 -or -not ($sdks | Where-Object { $_ -match '^10\.' })) {
        Write-Error ".NET 10 SDK is required. Install with: winget install Microsoft.DotNet.SDK.10"
        exit 1
    }
}

function Invoke-Checked {
    param(
        [string]$Label,
        [scriptblock]$Command
    )
    Write-Host $Label
    & $Command
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Step failed ($Label) with exit code $LASTEXITCODE."
        exit $LASTEXITCODE
    }
}

Require-DotNet10

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $repoRoot
try {
    $dotnetVersion = (& dotnet --version).Trim()
    Write-Host "Toolchain: .NET SDK $dotnetVersion"

    [xml]$csproj = Get-Content -Raw (Join-Path $repoRoot 'WinSmoothPro.csproj')
    $versionNode = $csproj.SelectSingleNode('//PropertyGroup/Version')
    $version = if ($versionNode) { $versionNode.InnerText.Trim() } else { '' }
    if ([string]::IsNullOrWhiteSpace($version)) {
        throw 'WinSmoothPro.csproj must define <Version>. It is the single source of the app version.'
    }
    $tag = "v$version"
    $msixVersion = "$version.0"

    Write-Host "Verifying version synchronization ($tag / $msixVersion)..."
    $versionChecks = @(
        @{ File = 'app.manifest'; Pattern = "version=`"$([regex]::Escape($msixVersion))`"" },
        @{ File = 'msix\Package.appxmanifest'; Pattern = "Version=`"$([regex]::Escape($msixVersion))`"" },
        @{ File = 'README.md'; Pattern = "WinSmoothPro-$([regex]::Escape($tag))-win-x64-portable\.exe" },
        @{ File = 'CHANGELOG.md'; Pattern = "## \[$([regex]::Escape($version))\]" }
    )
    foreach ($check in $versionChecks) {
        $content = Get-Content -Raw (Join-Path $repoRoot $check.File)
        if ($content -notmatch $check.Pattern) {
            Write-Error "Version mismatch in $($check.File): expected $tag ($msixVersion)."
            exit 1
        }
    }
    $releaseWorkflow = Get-Content -Raw (Join-Path $repoRoot '.github\workflows\release.yml')
    if ($releaseWorkflow -match "(\`$tag\s*=\s*`"v\d|default:\s*'v\d)") {
        Write-Error 'release.yml must not hard-code a version. It reads WinSmoothPro.csproj.'
        exit 1
    }

    $licenseScript = Join-Path $repoRoot '.github\tools\check-third-party-licenses.ps1'
    if (Test-Path $licenseScript) {
        Write-Host 'Checking third-party licenses...'
        & $licenseScript
    }

    Invoke-Checked 'Restoring WinSmoothPro...' { dotnet restore WinSmoothPro.csproj }
    Invoke-Checked 'Restoring unit tests...' { dotnet restore tests\WinSmoothPro.Tests.csproj }

    Write-Host 'Checking for vulnerable NuGet packages...'
    foreach ($proj in @('WinSmoothPro.csproj', 'tests\WinSmoothPro.Tests.csproj')) {
        $vulnOut = (& dotnet list $proj package --vulnerable --include-transitive)
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        if ($vulnOut -match 'has the following vulnerable packages') {
            Write-Output $vulnOut
            Write-Error "Vulnerable NuGet packages detected in $proj."
            exit 1
        }
    }

    Invoke-Checked 'Checking code formatting...' { dotnet format WinSmoothPro.csproj --verify-no-changes --no-restore }
    Invoke-Checked 'Verifying Microsoft Store build (Release)...' { dotnet build WinSmoothPro.csproj -c Release -p:StoreEdition=true --no-restore }
    Invoke-Checked 'Building WinSmoothPro (Release)...' { dotnet build WinSmoothPro.csproj -c Release --no-restore }
    Invoke-Checked 'Running xUnit tests...' { dotnet test tests\WinSmoothPro.Tests.csproj -c Release --no-restore }

    $appExe = Join-Path $repoRoot 'bin\Release\net10.0-windows\WinSmoothPro.exe'
    Write-Host "Build and tests passed: $appExe"

    if (-not $Release) {
        return
    }

    $releaseDir = Join-Path $repoRoot 'release-assets'
    $liteDir = Join-Path $repoRoot 'publish\win-x64-lite'
    $portableDir = Join-Path $repoRoot 'publish\win-x64-portable'
    $msixStage = Join-Path $repoRoot 'msix-stage'

    foreach ($dir in @($releaseDir, $liteDir, $portableDir, $msixStage)) {
        if (Test-Path $dir) {
            Remove-Item -Recurse -Force $dir
        }
    }
    New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null

    Invoke-Checked "Publishing Lite EXE ($tag)..." {
        dotnet publish WinSmoothPro.csproj `
            -c Release `
            -r win-x64 `
            --self-contained false `
            -p:UpdateEdition=lite `
            -p:Version=$version `
            -p:PublishSingleFile=true `
            -p:IncludeNativeLibrariesForSelfExtract=false `
            -p:EnableCompressionInSingleFile=false `
            -p:DebugType=none `
            -p:DebugSymbols=false `
            -o $liteDir
    }

    Invoke-Checked "Publishing Portable EXE ($tag)..." {
        dotnet publish WinSmoothPro.csproj `
            -c Release `
            -r win-x64 `
            --self-contained true `
            -p:Version=$version `
            -p:PublishSingleFile=true `
            -p:IncludeNativeLibrariesForSelfExtract=true `
            -p:EnableCompressionInSingleFile=true `
            -p:UpdateEdition=portable `
            -p:DebugType=none `
            -p:DebugSymbols=false `
            -p:SatelliteResourceLanguages=en `
            -o $portableDir
    }

    Copy-Item (Join-Path $liteDir 'WinSmoothPro.exe') (Join-Path $releaseDir "WinSmoothPro-$tag-win-x64-lite.exe") -Force
    Copy-Item (Join-Path $portableDir 'WinSmoothPro.exe') (Join-Path $releaseDir "WinSmoothPro-$tag-win-x64-portable.exe") -Force

    $makeappx = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin\*\x64\makeappx.exe' -ErrorAction SilentlyContinue | Select-Object -Last 1
    if ($makeappx) {
        Invoke-Checked "Publishing self-contained layout for Store MSIX ($msixVersion)..." {
            dotnet publish WinSmoothPro.csproj `
                -c Release `
                -r win-x64 `
                --self-contained true `
                -p:Version=$version `
                -p:StoreEdition=true `
                -p:PublishSingleFile=false `
                -p:DebugType=none `
                -p:DebugSymbols=false `
                -p:SatelliteResourceLanguages=en `
                -o $msixStage
        }

        $stageAssets = Join-Path $msixStage 'Assets'
        New-Item -ItemType Directory -Force -Path $stageAssets | Out-Null
        Copy-Item (Join-Path $repoRoot 'Assets\*.png') $stageAssets -Force
        Copy-Item (Join-Path $repoRoot 'LICENSE') (Join-Path $msixStage 'LICENSE') -Force
        Copy-Item (Join-Path $repoRoot 'THIRD-PARTY-LICENSES.md') (Join-Path $msixStage 'THIRD-PARTY-LICENSES.md') -Force
        Remove-Item (Join-Path $stageAssets 'StoreIcon300x300.png') -ErrorAction SilentlyContinue

        $manifestText = (Get-Content -Raw (Join-Path $repoRoot 'msix\Package.appxmanifest')) -creplace '(\s)Version="[^"]+"', "`${1}Version=`"$msixVersion`""
        if ($manifestText -notmatch 'MinVersion="10\.0\.19041\.0"') {
            Write-Error 'AppxManifest MinVersion check failed.'
            exit 1
        }
        [System.IO.File]::WriteAllText(
            (Join-Path $msixStage 'AppxManifest.xml'),
            $manifestText,
            (New-Object System.Text.UTF8Encoding($false))
        )

        $msixOut = Join-Path $releaseDir "WinSmoothPro-$tag-win-x64.msix"
        Invoke-Checked "Packing MSIX ($msixOut)..." {
            & $makeappx.FullName pack /d $msixStage /p $msixOut /o
        }
    } else {
        Write-Warning 'Windows SDK makeappx.exe not found; skipped MSIX packaging. Install Windows SDK for MSIX: winget install Microsoft.WindowsSDK.10.0.26100'
    }

    $checksumLines = Get-ChildItem (Join-Path $releaseDir '*') -Include *.exe,*.msix | Sort-Object Name | ForEach-Object {
        $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash
        "$hash  $($_.Name)"
    }
    $checksumPath = Join-Path $releaseDir 'SHA256SUMS.txt'
    $checksumLines | Out-File -Encoding ascii $checksumPath

    Write-Host ''
    Write-Host "Release artifacts written to: $releaseDir"
    Get-ChildItem $releaseDir | Sort-Object Name | ForEach-Object {
        Write-Host ("  {0,-42} {1,6:N2} MB" -f $_.Name, ($_.Length / 1MB))
    }
}
finally {
    Pop-Location
}
