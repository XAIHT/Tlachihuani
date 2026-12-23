# Camera-off checks for the configurable two-hand HandGI prerelease.
[CmdletBinding()]
param([string]$Output, [string]$Fixtures, [switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (!$Output) { $Output = Join-Path $repo ('artifacts\verification\gesture-sequences-' + [DateTime]::Now.ToString('yyyyMMdd-HHmmss')) }
$Output = [IO.Path]::GetFullPath($Output)
$userProfile = [IO.Path]::GetFullPath($env:USERPROFILE).TrimEnd('\')
if ($Output.StartsWith($userProfile + '\', [StringComparison]::OrdinalIgnoreCase) -or $Output -eq $userProfile) { throw 'Verification storage must stay outside Windows user profiles.' }
[void][IO.Directory]::CreateDirectory($Output)
$env:TEMP = $env:TMP = Join-Path $Output 'scratch'
$env:TLACHIHUANI_USER_DIR = Join-Path $Output 'user-data'
$env:DOTNET_CLI_HOME = Join-Path $repo 'artifacts\release-cache\dotnet'
$env:NUGET_PACKAGES = Join-Path $repo 'artifacts\release-cache\packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
foreach ($path in @($env:TEMP, $env:TLACHIHUANI_USER_DIR)) { [void][IO.Directory]::CreateDirectory($path) }
. (Join-Path $repo 'scripts\Assert-Visible.ps1')
Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class GestureSuiteWindow { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window); }'
Assert-VisibleDevelopmentConsole
$consoleWindow = [GestureSuiteWindow]::GetForegroundWindow()
$build = Join-Path $Output 'bin'
Start-Transcript -LiteralPath (Join-Path $Output 'suite.log') | Out-Null
Push-Location -LiteralPath $repo
try {
    if (!$SkipBuild) {
        & dotnet restore tests/Tlachihuani.HandGI.Checks/Tlachihuani.HandGI.Checks.csproj --locked-mode
        if ($LASTEXITCODE) { throw 'Locked restore failed.' }
        & dotnet build tests/Tlachihuani.HandGI.Checks/Tlachihuani.HandGI.Checks.csproj -c Release --no-restore -o $build -p:UseSharedCompilation=false -nodeReuse:false
        if ($LASTEXITCODE) { throw 'Build failed.' }
    }
    $exe = Join-Path $build 'Tlachihuani.HandGI.Checks.exe'
    & $exe --gesture-optional-hands (Join-Path $Output 'optional-hands')
    if ($LASTEXITCODE) { throw 'Optional-hand condition checks failed.' }
    foreach ($name in @('gesture-library','gesture-graph','decision')) {
        & $exe ('--' + $name + '-regressions') (Join-Path $Output $name)
        if ($LASTEXITCODE) { throw ($name + ' checks failed.') }
    }
    foreach ($name in @('gesture-runtime','gesture-coordinator','engine','host','ui')) {
        & $exe ('--' + $name + '-regressions')
        if ($LASTEXITCODE) { throw ($name + ' checks failed.') }
    }
    & $exe --sign-tuning-checks
    if ($LASTEXITCODE) { throw 'Per-sign recognition, noise and tracking settings failed.' }
    & $exe --tilt-checks
    if ($LASTEXITCODE) { throw 'Upright and tilted signs or simulated Tab input failed.' }
    & $exe --tab-sessions (Join-Path $Output 'tab-sessions')
    if ($LASTEXITCODE) { throw 'Modifier hold, repeat or release failed.' }
    & $exe --static-settings-ui (Join-Path $Output 'static-settings')
    if ($LASTEXITCODE) { throw 'Static and taught sign controls failed.' }
    & $exe --control-pipe
    if ($LASTEXITCODE) { throw 'Camera-off host/pipe checks failed.' }
    foreach ($arguments in @(@('selftest','--cpu','--no-training'),@('selftest','--no-training'))) {
        [void][GestureSuiteWindow]::SetForegroundWindow($consoleWindow)
        Assert-VisibleDevelopmentConsole
        $modelCheck = Start-Process -FilePath (Join-Path $build 'Tlachihuani.HandGI.exe') -ArgumentList $arguments -NoNewWindow -PassThru
        [void]$modelCheck.Handle
        $modelDeadline = [DateTime]::UtcNow.AddMinutes(3)
        while (!$modelCheck.HasExited -and [DateTime]::UtcNow -lt $modelDeadline) { Start-Sleep -Milliseconds 500 }
        if (!$modelCheck.HasExited) { throw 'Owned model self-test has not finished; inspect its console/log.' }
        $modelCheck.WaitForExit()
        if ($modelCheck.ExitCode -ne 0) { throw ('Model self-test failed: ' + $modelCheck.ExitCode) }
        Write-Host ('PASS model self-test: ' + ($arguments -join ' '))
    }
    if ($Fixtures) {
        & $exe --real-hand-replay (Join-Path $Output 'real-hand-replay') $Fixtures
        if ($LASTEXITCODE) { throw 'Real-hand photograph replay failed.' }
    }
    & $exe --gesture-window-regressions
    if ($LASTEXITCODE) { throw 'Owned-window native action checks failed.' }
    # Locked placement uses the check's own windows and synthetic camera frames.
    [void][GestureSuiteWindow]::SetForegroundWindow($consoleWindow)
    Assert-VisibleDevelopmentConsole
    & $exe --hand-frame-regressions (Join-Path $Output 'hand-frames')
    if ($LASTEXITCODE) { throw ('Hand frames and the two-hand hold failed (exit ' + $LASTEXITCODE + ').') }
    & $exe --hand-frame-windows (Join-Path $Output 'hand-frame-windows')
    if ($LASTEXITCODE) { throw ('The two-hand hold at each screen''s scale failed (exit ' + $LASTEXITCODE + ').') }
    & $exe --grip-point-regressions
    if ($LASTEXITCODE) { throw 'Grip point checks failed.' }
    & $exe --claw-grab-regressions (Join-Path $Output 'claw-grab')
    if ($LASTEXITCODE) { throw 'Claw grab checks failed.' }
    & $exe --absolute-window-lock (Join-Path $Output 'absolute-window-lock')
    if ($LASTEXITCODE) { throw ('Absolute lock across window threads failed (exit ' + $LASTEXITCODE + ').') }
    foreach ($mode in @('96dpi','desktop')) {
        [void][GestureSuiteWindow]::SetForegroundWindow($consoleWindow)
        Assert-VisibleDevelopmentConsole
        & $exe --tilt-ui (Join-Path $Output ('tilt-' + $mode)) $mode
        if ($LASTEXITCODE) { throw ($mode + ' tilted sign and modifier editor failed.') }
        [void][GestureSuiteWindow]::SetForegroundWindow($consoleWindow)
        Assert-VisibleDevelopmentConsole
        & $exe --motion-settings-ui (Join-Path $Output ('motion-' + $mode)) $mode
        if ($LASTEXITCODE) { throw ($mode + ' per-sign motion controls failed.') }
        [void][GestureSuiteWindow]::SetForegroundWindow($consoleWindow)
        Assert-VisibleDevelopmentConsole
        & $exe --gesture-practice-layout $mode (Join-Path $Output ('practice-' + $mode))
        if ($LASTEXITCODE) { throw ($mode + ' library/practice layout failed.') }
        [void][GestureSuiteWindow]::SetForegroundWindow($consoleWindow)
        Assert-VisibleDevelopmentConsole
        $destination = Join-Path $Output ('editor-' + $mode)
        [void][IO.Directory]::CreateDirectory($destination)
        $owned = Start-Process -FilePath $exe -ArgumentList '--gesture-graph-layout',$mode,$destination -WindowStyle Normal -PassThru
        $deadline = [DateTime]::UtcNow.AddSeconds(120)
        while (!(Test-Path -LiteralPath (Join-Path $destination 'render-result.txt')) -and [DateTime]::UtcNow -lt $deadline) {
            if ($owned.HasExited) { throw 'Editor check exited before writing results.' }
            Start-Sleep -Milliseconds 500
        }
        $result = Get-Content -LiteralPath (Join-Path $destination 'render-result.txt') -Raw
        Write-Host $result
        'close' | Set-Content -LiteralPath (Join-Path $destination 'close-preview')
        if (!$owned.WaitForExit(10000)) { throw 'Owned editor preview did not close.' }
        if (!$result.StartsWith('PASS:') -or $owned.ExitCode -ne 0) { throw 'Editor layout failed.' }
    }
    [void][GestureSuiteWindow]::SetForegroundWindow($consoleWindow)
    Assert-VisibleDevelopmentConsole
    & $exe --preview-lifecycle (Join-Path $Output 'preview-lifecycle')
    if ($LASTEXITCODE) { throw 'Isolated preview lifecycle failed.' }
    & git diff --check
    if ($LASTEXITCODE) { throw 'Diff whitespace check failed.' }
    'PASS: camera-off sequence suite. See logs for scope; no live-camera acceptance implied.' | Set-Content -LiteralPath (Join-Path $Output 'result.txt')
} catch {
    ('FAIL: ' + $_.Exception.Message) | Set-Content -LiteralPath (Join-Path $Output 'result.txt')
    throw
} finally { Pop-Location; Stop-Transcript | Out-Null }
