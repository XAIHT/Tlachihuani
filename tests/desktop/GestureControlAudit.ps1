# Tlachihuani - Angela Lopez Mendoza - XAIHT
# Visible source/regression verification. Never opens a camera or changes speaker volume.
param(
    [string]$Output,
    [string]$BaselineCore,
    [string]$Python = 'C:\Development\XAIHT\Tlamatini\python\python.exe',
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
. (Join-Path $root 'scripts\Assert-Visible.ps1')
Assert-VisibleDevelopmentConsole
if (!$Output) { $Output = Join-Path $root ('artifacts\verification\gesture-audit-' + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
$Output = [IO.Path]::GetFullPath($Output)
$profileRoot = [IO.Path]::GetFullPath((Split-Path -Parent $env:USERPROFILE)).TrimEnd('\') + '\'
if (($Output.TrimEnd('\') + '\').StartsWith($profileRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use verification storage outside Windows user profiles.'
}
New-Item -ItemType Directory -Force -Path $Output | Out-Null
$names = @('TLACHIHUANI_USER_DIR','TEMP','TMP','TMPDIR','DOTNET_CLI_HOME','TLACHIHUANI_CHECKS_PHOTOS','TLACHIHUANI_CHECKS_PYTHON','TLACHIHUANI_CHECKS_SHOTER')
$previous = @{}
foreach ($name in $names) { $previous[$name] = [Environment]::GetEnvironmentVariable($name) }
$auditResults = [Collections.Generic.List[object]]::new()
function Step([string]$Name, [string]$Program, [string[]]$Arguments, [int]$Expected = 0) {
    if (Get-Process -Name LogonUI -ErrorAction SilentlyContinue | Where-Object SessionId -eq (Get-Process -Id $PID).SessionId) {
        throw 'Screen is locked. Unlock it to run visible checks.'
    }
    Write-Host "`n=== $Name ===" -ForegroundColor Cyan
    $ErrorActionPreference = 'Continue'
    & $Program @Arguments 2>&1 | ForEach-Object { $_.ToString() } | Tee-Object -FilePath (Join-Path $Output ($Name + '.log'))
    $code = $LASTEXITCODE
    $pass = $code -eq $Expected
    $auditResults.Add([pscustomobject]@{ Check=$Name; Exit=$code; Expected=$Expected; Passed=$pass })
    $auditResults | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Output 'results.json') -Encoding UTF8
    Write-Host "EXIT=$code EXPECTED=$Expected" -ForegroundColor $(if ($pass) { 'Green' } else { 'Red' })
}
Push-Location $root
try {
    $env:TLACHIHUANI_USER_DIR = Join-Path $Output 'isolated-user'
    $env:TEMP = $env:TMP = $env:TMPDIR = Join-Path $Output 'scratch'
    $env:DOTNET_CLI_HOME = Join-Path $Output 'dotnet-home'
    New-Item -ItemType Directory -Force -Path $env:TEMP,$env:DOTNET_CLI_HOME,$env:TLACHIHUANI_USER_DIR | Out-Null
    $env:TLACHIHUANI_CHECKS_PHOTOS = Join-Path $Output 'photos'
    $env:TLACHIHUANI_CHECKS_PYTHON = $Python
    $env:TLACHIHUANI_CHECKS_SHOTER = Join-Path $root 'tests\integration\rc_shoter_photo.py'
    if (!(Test-Path -LiteralPath $Python -PathType Leaf)) { throw "Screenshot Python is missing: $Python" }
    if (!$SkipBuild) {
        Step 'source-build' 'dotnet' @('build','Tlachihuani.slnx','--configuration','Release','--no-restore')
        if (!$auditResults[$auditResults.Count - 1].Passed) { throw 'Source compilation failed.' }
    }
    $checkDir = Join-Path $root 'tests\Tlachihuani.HandGI.Checks\bin\Release\net10.0-windows10.0.19041.0'
    $handChecks = Join-Path $checkDir 'Tlachihuani.HandGI.Checks.exe'
    $checks = Join-Path $root 'tests\Tlachihuani.Checks\bin\Release\net10.0-windows\Tlachihuani.Checks.exe'
    $handgi = Join-Path $root 'src\Tlachihuani.HandGI\bin\Release\net10.0-windows10.0.19041.0\Tlachihuani.HandGI.exe'
    if ($BaselineCore) {
        # Independent original-binary comparison; current build output is never overwritten.
        $before = Join-Path $Output ('baseline-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $before | Out-Null
        Get-ChildItem -LiteralPath $checkDir -Force | Copy-Item -Destination $before -Recurse
        Copy-Item -LiteralPath $BaselineCore -Destination (Join-Path $before 'Tlachihuani.HandGI.Core.dll') -Force
        Step 'original-binary-regressions' (Join-Path $before 'Tlachihuani.HandGI.Checks.exe') @('--decision-regressions', (Join-Path $Output 'original-data')) 1
    }
    Step 'decision-regressions' $handChecks @('--decision-regressions',(Join-Path $Output 'decision-data'))
    Step 'engine-regressions' $handChecks @('--engine-regressions')
    Step 'host-regressions' $handChecks @('--host-regressions')
    Step 'ui-regressions' $handChecks @('--ui-regressions')
    Step 'control-pipe' $handChecks @('--control-pipe')
    Step 'components' $checks @()
    Step 'camera-off-lifecycle' $checks @('--handgi-lifecycle',$handgi)
    Step 'models' $handgi @('inspect')
    Step 'cpu-inference-training' $handgi @('selftest','--cpu')
    Step 'gpu-inference-training' $handgi @('selftest')
    foreach ($mode in @('desktop','96dpi')) {
        Step ('handgi-layout-' + $mode) $handChecks @('--layout',$mode)
        Step ('tray-exit-' + $mode) $checks @('--tray-exit-checks',(Join-Path $Output ('tray-' + $mode)),$mode)
    }
    $auditResults | Format-Table -AutoSize
    if (@($auditResults | Where-Object { !$_.Passed }).Count) { throw "A verification step failed; read $Output\results.json and its step log." }
    Write-Host "PASS: all gesture audit steps. Evidence: $Output" -ForegroundColor Green
} finally {
    Pop-Location
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name,$previous[$name]) }
}
