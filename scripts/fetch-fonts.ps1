# Fetches the Vazirmatn font files (v33.003, SIL Open Font License 1.1)
# into src/IranDesk.UI/Assets/Fonts/ so the UI project builds with its fonts.
#
# Why: .ttf files are binary assets and are not stored in this git repository.
# Run this script once right after cloning, before building the solution.

$ErrorActionPreference = 'Stop'

$dest = Join-Path $PSScriptRoot '..\src\IranDesk.UI\Assets\Fonts'
New-Item -ItemType Directory -Force -Path $dest | Out-Null

$fonts = @('Regular', 'Medium', 'SemiBold', 'Bold')
$base  = 'https://raw.githubusercontent.com/rastikerdar/vazirmatn/master/fonts/ttf'

foreach ($f in $fonts) {
    $name = "Vazirmatn-$f.ttf"
    $out  = Join-Path $dest $name
    if ((Test-Path $out) -and ((Get-Item $out).Length -gt 100000)) {
        Write-Host "[skip] $name already exists"
        continue
    }
    Write-Host "[get ] $name"
    Invoke-WebRequest -Uri "$base/$name" -OutFile $out
}

Write-Host ''
Write-Host 'Done. Fonts are ready in src/IranDesk.UI/Assets/Fonts/'
