param(
    [string]$Output = (Join-Path $PSScriptRoot '..\..\artifacts\verification\tray-lifecycle'),
    [switch]$SkipBuild,
    [string]$Python = 'C:\Development\XAIHT\Tlamatini\python\python.exe'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
. (Join-Path $root 'scripts\Assert-Visible.ps1')
Assert-VisibleDevelopmentConsole
$Output = [IO.Path]::GetFullPath($Output)
$profileRoot = [IO.Path]::GetFullPath((Split-Path -Parent $env:USERPROFILE)).TrimEnd('\') + '\'
if (($Output.TrimEnd('\') + '\').StartsWith($profileRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use application-owned verification storage outside Windows user profiles.'
}
New-Item -ItemType Directory -Path $Output -Force | Out-Null
$oldUser = $env:TLACHIHUANI_USER_DIR
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
$oldPhotos = $env:TLACHIHUANI_CHECKS_PHOTOS
$oldPython = $env:TLACHIHUANI_CHECKS_PYTHON
$oldShoter = $env:TLACHIHUANI_CHECKS_SHOTER
try {
    if (!(Test-Path -LiteralPath $Python -PathType Leaf)) { throw "Screenshot Python is missing: $Python" }
    $env:TLACHIHUANI_CHECKS_PHOTOS = Join-Path $Output 'photos'
    $env:TLACHIHUANI_CHECKS_PYTHON = $Python
    $env:TLACHIHUANI_CHECKS_SHOTER = Join-Path $root 'tests\integration\rc_shoter_photo.py'
    $env:TLACHIHUANI_USER_DIR = Join-Path $Output 'isolated-user'
    $env:TEMP = $env:TMP = Join-Path $Output 'scratch'
    New-Item -ItemType Directory -Path $env:TEMP -Force | Out-Null
    Push-Location $root
    try {
        if (-not $SkipBuild) {
            & dotnet build Tlachihuani.slnx --configuration Release --no-restore
            if ($LASTEXITCODE -ne 0) { throw 'Source build failed.' }
        }
        $checks = Join-Path $root 'tests\Tlachihuani.Checks\bin\Release\net10.0-windows\Tlachihuani.Checks.exe'
        & $checks --tray-start-checks
        if ($LASTEXITCODE -ne 0) { throw 'All-component startup checks failed.' }
        foreach ($mode in @('desktop', '96dpi')) {
            & $checks --tray-exit-checks (Join-Path $Output $mode) $mode
            if ($LASTEXITCODE -ne 0) { throw "Visible exit checks failed: $mode" }
        }
        Write-Host 'PASS: all-component startup, visible exit choices, background continuity, restoration, cancellation and failure recovery.' -ForegroundColor Green
        Write-Host "Screenshots: $Output"
    } finally { Pop-Location }
} finally {
    $env:TLACHIHUANI_USER_DIR = $oldUser
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
    $env:TLACHIHUANI_CHECKS_PHOTOS = $oldPhotos
    $env:TLACHIHUANI_CHECKS_PYTHON = $oldPython
    $env:TLACHIHUANI_CHECKS_SHOTER = $oldShoter
}
