# Camera-off test. Supply a recording of four close-and-spread cycles in one two-hand lock.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Video, [switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$source = Get-Item -LiteralPath $Video
if ($source.PSIsContainer -or $source.Extension -ne '.mp4') { throw 'Choose a local MP4 file.' }
$work = Join-Path $repo ('artifacts\verification\resize-video-' + [Guid]::NewGuid().ToString('N'))
if ($work.StartsWith($env:USERPROFILE.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -or
    $work.StartsWith((Join-Path $env:SystemDrive 'Users\'), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use a checkout outside Windows user profiles.'
}
$previous = @{}
foreach ($name in 'TEMP','TMP','TMPDIR','TLACHIHUANI_USER_DIR','DOTNET_CLI_HOME','NUGET_PACKAGES','DOTNET_CLI_TELEMETRY_OPTOUT') {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}
Push-Location -LiteralPath $repo
try {
    [void][IO.Directory]::CreateDirectory($work)
    $env:TEMP = $env:TMP = $env:TMPDIR = $work
    $env:TLACHIHUANI_USER_DIR = Join-Path $work 'user-data'
    $env:DOTNET_CLI_HOME = Join-Path $repo 'artifacts\release-cache\dotnet'
    $env:NUGET_PACKAGES = Join-Path $repo 'artifacts\release-cache\packages'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    . (Join-Path $repo 'scripts\Assert-Visible.ps1')
    Assert-VisibleDevelopmentConsole
    $checks = 'tests\Tlachihuani.HandGI.Checks\bin\Release\net10.0-windows10.0.19041.0\Tlachihuani.HandGI.Checks.dll'
    if (!$SkipBuild) {
        & dotnet build 'tests\Tlachihuani.HandGI.Checks\Tlachihuani.HandGI.Checks.csproj' -c Release --no-restore --nologo
        if ($LASTEXITCODE) { throw 'Build the checks after restoring their locked packages.' }
    }
    if (!(Test-Path -LiteralPath $checks)) { throw 'Build the HandGI checks first.' }
    Write-Host "Camera OFF. Decoding the recorded frames. Test output $work"
    $raw = Join-Path $work 'clip.bgra'
    try {
        @'
import json, shutil, sys
from pathlib import Path
try:
    import av
    import numpy
except ImportError:
    sys.exit("This optional recording check uses PyAV and NumPy. Select a Python environment that already contains both.")
folder = Path(sys.argv[2])
with av.open(sys.argv[1]) as source, (folder / 'clip.bgra').open('xb') as store, (folder / 'clip.pts').open('x') as times:
    start = None
    for index, frame in enumerate(source.decode(video=0)):
        if frame.time is None:
            sys.exit("Each decoded frame needs a presentation timestamp.")
        if index == 0:
            start = frame.time
            size = frame.width, frame.height
            (folder / 'summary.json').write_text(json.dumps(dict(Width=size[0], Height=size[1])))
        if size != (frame.width, frame.height):
            sys.exit("This check needs a video with constant resolution.")
        if index % 60 == 0 and shutil.disk_usage(folder).free < 60 * size[0] * size[1] * 4 + 512 * 1024**2:
            sys.exit("Insufficient disk space for the temporary decoded recording.")
        times.write(f"{frame.time - start:.7f}\n")
        store.write(frame.to_ndarray(format='bgra').tobytes())
        if index % 300 == 0:
            print(f"Frame {index}, {frame.time - start:.2f} s", flush=True)
    if start is None:
        sys.exit("No video frames found.")
'@ | & python -B -u - $source.FullName $work
        if ($LASTEXITCODE) { throw 'The video could not be decoded.' }
        Assert-VisibleDevelopmentConsole
        & dotnet $checks --resize-video-live $raw (Join-Path $work 'clip.pts') 'config\HandGI.ReleaseSettings.json' $work |
            Tee-Object -FilePath (Join-Path $work 'replay.log')
        if ($LASTEXITCODE) { throw "The visible replay did not pass. Results in $work" }
        Write-Host "Measured frames saved to $work\resize-window.csv"
    } finally {
        if (Test-Path -LiteralPath $raw -PathType Leaf) { Remove-Item -LiteralPath $raw -Force }
    }
} finally {
    Pop-Location
    foreach ($entry in $previous.GetEnumerator()) {
        [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value, 'Process')
    }
}
