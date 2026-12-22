$ErrorActionPreference = 'Stop'

$allowed = @('Apache-2.0', 'BSD-2-Clause', 'BSD-3-Clause', 'GPL-3.0-only', 'ISC', 'LGPL-2.1-only', 'LGPL-3.0-only', 'MIT', 'MPL-2.0')
$report = Get-Content -Raw THIRD-PARTY-LICENSES.md
$projects = @('WinSmoothPro.csproj', 'tests/WinSmoothPro.Tests.csproj')

foreach ($project in $projects) {
    [xml]$xml = Get-Content -Raw $project
    foreach ($reference in $xml.SelectNodes('//PackageReference')) {
        $name = [string]$reference.GetAttribute('Include')
        if ([string]::IsNullOrWhiteSpace($name)) { continue }
        if ($report -notmatch [regex]::Escape('`' + $name + '`')) {
            throw "Package '$name' is missing from THIRD-PARTY-LICENSES.md"
        }
    }
}

foreach ($line in ($report -split "`r?`n")) {
    if ($line -match '\| `[^`]+` \| [^|]+ \| [^|]+ \| ([^|]+) \|') {
        $license = $Matches[1].Trim()
        if ($license -notin $allowed) {
            throw "Incompatible or unapproved license '$license' found in THIRD-PARTY-LICENSES.md"
        }
    }
}

Write-Host 'Third-party license check passed.'
