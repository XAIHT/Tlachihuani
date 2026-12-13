# The standard release uses the saved master. The installed-HandGI build explicitly requests capture.
[CmdletBinding()]
param(
    [switch]$VerifyOnly,
    [string]$InstallDirectory = (Join-Path $env:ProgramFiles 'XAIHT\Tlachihuani\HandGI'),
    [string]$HandGIUserDirectory,
    [string]$CompareDirectory,
    [string]$OutputPath,
    [switch]$RequireSaved
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (!$HandGIUserDirectory) {
    $userRoot = if ($env:TLACHIHUANI_USER_DIR) { $env:TLACHIHUANI_USER_DIR } else { Join-Path $env:LOCALAPPDATA 'XAIHT\Tlachihuani' }
    $HandGIUserDirectory = Join-Path $userRoot 'HandGI'
}
if (!$OutputPath) { $OutputPath = Join-Path $repo 'config\HandGI.ReleaseSettings.json' }
$workRoot = Join-Path $repo 'artifacts\handgi-settings-capture'
[void][IO.Directory]::CreateDirectory($workRoot)
$previous = @{}
foreach ($name in 'TEMP','TMP','DOTNET_CLI_HOME','NUGET_PACKAGES','DOTNET_NOLOGO','DOTNET_GENERATE_ASPNET_CERTIFICATE','TLACHIHUANI_USER_DIR') {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name)
}
try {
    $env:TEMP = Join-Path $workRoot 'tmp'
    $env:TMP = $env:TEMP
    [void][IO.Directory]::CreateDirectory($env:TEMP)
    $env:DOTNET_CLI_HOME = Join-Path $workRoot 'cli'
    $env:NUGET_PACKAGES = Join-Path $repo 'artifacts\release-cache\packages'
    $env:DOTNET_NOLOGO = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:TLACHIHUANI_USER_DIR = Join-Path $workRoot 'logs'
    . "$PSScriptRoot\Assert-Visible.ps1"
    Assert-VisibleDevelopmentConsole
    $project = Join-Path $repo 'tools\ReleaseSettingsReader\ReleaseSettingsReader.csproj'
    & dotnet build $project -c Release -p:RestoreLockedMode=true --nologo --verbosity quiet
    if ($LASTEXITCODE) { throw "Could not build the installed HandGI settings reader ($LASTEXITCODE)." }
    $reader = Join-Path $repo 'tools\ReleaseSettingsReader\bin\Release\net10.0-windows\ReleaseSettingsReader.dll'
    $params = @('-B', (Join-Path $PSScriptRoot 'capture_handgi_settings.py'), '--installed', $InstallDirectory,
        '--user', $HandGIUserDirectory, '--reader', $reader, '--scratch', $workRoot, '--output', $OutputPath)
    if ($VerifyOnly) { $params += '--verify-only' }
    if ($RequireSaved) { $params += '--require-saved' }
    if ($CompareDirectory) { $params += @('--compare', $CompareDirectory) }
    & python @params
    if ($LASTEXITCODE) { throw "HandGI could not capture or verify the saved configuration ($LASTEXITCODE)." }
} finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
}
