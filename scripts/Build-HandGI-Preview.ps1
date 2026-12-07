# Tlachihuani - Angela Lopez Mendoza / XAIHT
# Packages the current HandGI checkout only. Does not stamp, install, launch a camera or publish.
[CmdletBinding()]
param([ValidatePattern('^\d+\.\d+\.\d+-preview\.\d+$')][string]$Version = '1.3.0-preview.1')

$ErrorActionPreference = 'Stop'
$previewRoot = Split-Path -Parent $PSScriptRoot
$previewCache = Join-Path $previewRoot 'artifacts\release-cache'
$previewSavedEnvironment = @{}
foreach ($name in 'TEMP','TMP','DOTNET_CLI_HOME','NUGET_PACKAGES','DOTNET_CLI_TELEMETRY_OPTOUT','DOTNET_GENERATE_ASPNET_CERTIFICATE','TLACHIHUANI_USER_DIR') {
    $previewSavedEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}
$previewLock = $null
$previewTranscript = $false

function Get-PreviewStreamHash([IO.Stream]$Stream) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($Stream)).Replace('-', '') }
    finally { $sha.Dispose() }
}
function Get-PreviewFileHash([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    try { return Get-PreviewStreamHash $stream }
    finally { $stream.Dispose() }
}
function Assert-PreviewChildPath([string]$Path, [string]$Parent) {
    $absolute = [IO.Path]::GetFullPath($Path)
    $prefix = [IO.Path]::GetFullPath($Parent).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (!$absolute.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw "Path escaped its package directory: $absolute" }
    return $absolute
}
function Write-PreviewText([string]$Path, [string]$Text) {
    [IO.File]::WriteAllText($Path, $Text, (New-Object Text.UTF8Encoding($false)))
}

Push-Location -LiteralPath $previewRoot
try {
    $profile = [IO.Path]::GetFullPath([Environment]::GetFolderPath('UserProfile')).TrimEnd('\', '/')
    if ([IO.Path]::GetFullPath($previewRoot).StartsWith($profile + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Build the preview from a checkout outside Windows user profiles.'
    }
    [void][IO.Directory]::CreateDirectory($previewCache)
    # Set scratch before Assert-Visible compiles its native declarations or starts script tracing.
    $env:TEMP = $env:TMP = $previewCache
    $env:DOTNET_CLI_HOME = Join-Path $previewCache 'dotnet'
    $env:NUGET_PACKAGES = Join-Path $previewCache 'packages'
    $env:TLACHIHUANI_USER_DIR = Join-Path $previewCache 'user-state'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    [Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
    $OutputEncoding = [Console]::OutputEncoding
    . "$PSScriptRoot\Assert-Visible.ps1"
    Assert-VisibleDevelopmentConsole

    if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'The pinned .NET SDK is required to build this preview.' }
    try { $previewLock = [IO.File]::Open((Join-Path $previewCache 'release.lock'), 'OpenOrCreate', 'ReadWrite', 'None') }
    catch { throw 'Another package build holds the release lock. Let it finish first.' }
    [xml]$props = Get-Content -LiteralPath (Join-Path $previewRoot 'Directory.Build.props') -Raw
    $sourceVersion = $props.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    if ($sourceVersion -cne $Version) { throw "Source version is $sourceVersion; requested preview is $Version. This builder never edits version files." }
    $numericVersion = ($Version -split '-', 2)[0] + '.0'

    $previewRun = Join-Path $previewRoot ('artifacts\handgi-preview-builds\' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
    [void][IO.Directory]::CreateDirectory($previewRun)
    $env:TEMP = $env:TMP = Join-Path $previewRun 'scratch'
    [void][IO.Directory]::CreateDirectory($env:TEMP)
    $env:TLACHIHUANI_USER_DIR = Join-Path $previewRun 'verification-data'
    Start-Transcript -LiteralPath (Join-Path $previewRun 'build.log') | Out-Null
    $previewTranscript = $true
    Write-Host "TLACHIHUANI $Version / ISOLATED HANDGI PREVIEW" -ForegroundColor Cyan
    Write-Host "Build evidence: $previewRun"

    $project = Join-Path $previewRoot 'src\Tlachihuani.HandGI\Tlachihuani.HandGI.csproj'
    Assert-VisibleDevelopmentConsole
    dotnet restore $project --runtime win-x64 --locked-mode --packages $env:NUGET_PACKAGES -p:SelfContained=true -p:Configuration=Release
    if ($LASTEXITCODE -ne 0) { throw "Locked preview restore failed: $LASTEXITCODE" }
    $publish = Join-Path $previewRun 'publish'
    Assert-VisibleDevelopmentConsole
    dotnet publish $project --configuration Release --runtime win-x64 --self-contained true --no-restore --output $publish -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugSymbols=false -p:DebugType=None
    if ($LASTEXITCODE -ne 0) { throw "HandGI preview publish failed: $LASTEXITCODE" }

    $package = Join-Path $previewRun 'package'
    $application = Join-Path $package 'HandGI'
    $licenses = Join-Path $package 'licenses'
    [void][IO.Directory]::CreateDirectory($application)
    [void][IO.Directory]::CreateDirectory($licenses)
    $publishPrefix = [IO.Path]::GetFullPath($publish).TrimEnd('\') + '\'
    foreach ($file in Get-ChildItem -LiteralPath $publish -Recurse -File -Force) {
        # Compiler tools and native debug symbols do not belong in an end-user preview.
        if ($file.Extension -ieq '.pdb' -or $file.Name -like 'Tlachihuani.TraceWeaver.*' -or
            $file.Name -like 'Microsoft.CodeAnalysis*' -or $file.Name -like 'DirectML.Debug.*') { continue }
        if ($file.Name -like '*Checks*' -or $file.Extension -in '.cs','.ps1','.py') { throw "Unexpected development file in publish output: $($file.FullName)" }
        $relative = $file.FullName.Substring($publishPrefix.Length)
        $destination = Assert-PreviewChildPath (Join-Path $application $relative) $application
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        Copy-Item -LiteralPath $file.FullName -Destination $destination
    }

    foreach ($name in 'Tlachihuani.HandGI.exe','Tlachihuani.HandGI.dll','Tlachihuani.HandGI.Core.dll','coreclr.dll','hostfxr.dll','hostpolicy.dll',
        'System.Private.CoreLib.dll','System.Windows.Forms.dll','onnxruntime.dll','DirectML.dll') {
        if (!(Test-Path -LiteralPath (Join-Path $application $name) -PathType Leaf)) { throw "Self-contained preview is missing $name" }
    }
    $productBinaries = @(Get-ChildItem -LiteralPath $application -File -Filter 'Tlachihuani.*' | Where-Object { $_.Extension -in '.dll','.exe' })
    foreach ($binary in $productBinaries) {
        $name = $binary.Name
        $fileVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($binary.FullName)
        if ($fileVersion.FileVersion -cne $numericVersion) { throw "$name has unexpected file version $($fileVersion.FileVersion)." }
        if ($fileVersion.ProductVersion -cne $Version -and !$fileVersion.ProductVersion.StartsWith($Version + '+', [StringComparison]::Ordinal)) {
            throw "$name has unexpected informational version $($fileVersion.ProductVersion)."
        }
    }
    $runtime = Get-Content -LiteralPath (Join-Path $application 'Tlachihuani.HandGI.runtimeconfig.json') -Raw | ConvertFrom-Json
    if ($runtime.runtimeOptions.framework -or $runtime.runtimeOptions.frameworks) { throw 'The preview still requires a separately installed .NET runtime.' }
    $frameworks = @($runtime.runtimeOptions.includedFrameworks)
    foreach ($name in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App') {
        if (!($frameworks | Where-Object { $_.name -ceq $name })) { throw "Private runtime metadata does not include $name." }
    }

    $models = @(
        @{File='palm_detection_mediapipe_2023feb.onnx'; Bytes=3905734; Sha256='78FF51C38496B7FC8B8EBDB6CC8C1ABB02FA6C38427C6848254CDABA57FCCE7C'},
        @{File='handpose_estimation_mediapipe_2023feb.onnx'; Bytes=4099621; Sha256='DB0898AE717B76B075D9BF563AF315B29562E11F8DF5027A1EF07B02BEF6D81C'},
        @{File='gesture_recognizer.task'; Bytes=8373440; Sha256='97952348CF6A6A4915C2EA1496B4B37EBABC50CBBF80571435643C455F2B0482'}
    )
    foreach ($model in $models) {
        $modelPath = Join-Path $application ('models\' + $model.File)
        if (!(Test-Path -LiteralPath $modelPath -PathType Leaf) -or (Get-Item -LiteralPath $modelPath).Length -ne $model.Bytes -or
            (Get-PreviewFileHash $modelPath) -cne $model.Sha256) { throw "Pinned model verification failed: $($model.File)" }
    }
    $templates = Join-Path $previewRoot 'packaging\handgi-preview'
    Copy-Item -LiteralPath (Join-Path $templates 'Start-HandGI-Preview.cmd') -Destination $package
    $launcher = Get-Content -LiteralPath (Join-Path $package 'Start-HandGI-Preview.cmd') -Raw
    if (!$launcher.Contains('set "TLACHIHUANI_USER_DIR=%~dp0data"') -or !$launcher.Contains('--preview --camera-off --show signs')) {
        throw 'The preview launcher lost its isolated-data or camera-off arguments.'
    }
    Write-PreviewText (Join-Path $package 'README.txt') ((Get-Content -LiteralPath (Join-Path $templates 'README.txt') -Raw).Replace('@VERSION@', $Version))
    Copy-Item -LiteralPath (Join-Path $previewRoot 'LICENSE') -Destination (Join-Path $licenses 'Tlachihuani-MIT.txt')
    foreach ($name in 'Apache-2.0.txt','MODELS-NOTICE.txt') { Copy-Item -LiteralPath (Join-Path $templates $name) -Destination $licenses }

    # Example exports are optional files to import deliberately, never live user configuration.
    $exampleCount = 0
    $exampleSource = Join-Path $templates 'examples'
    if (Test-Path -LiteralPath $exampleSource -PathType Container) {
        $examplePrefix = [IO.Path]::GetFullPath($exampleSource).TrimEnd('\') + '\'
        foreach ($file in Get-ChildItem -LiteralPath $exampleSource -Recurse -File -Filter '*.handgi.json') {
            [void](Assert-PreviewChildPath $file.FullName $exampleSource)
            if ($file.Length -le 0 -or $file.Length -gt 1048576) { throw "Example export has an invalid size: $($file.Name)" }
            $example = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
            $exampleId = [guid]::Empty
            $definition = $example.Gesture
            if ($example.FormatVersion -ne 1 -or !$definition -or
                ![guid]::TryParse([string]$definition.Id, [ref]$exampleId) -or $exampleId -eq [guid]::Empty -or
                !($definition.Enabled -is [bool]) -or $definition.Enabled -or
                [string]::IsNullOrWhiteSpace([string]$definition.Name) -or ([string]$definition.Name).Length -gt 80 -or
                !($definition.Action -is [ValueType]) -or $definition.Action -notin 0,1,2,3,4,5,6 -or
                $definition.Sequence.FormatVersion -ne 2 -or @($definition.Sequence.States).Count -lt 1 -or @($definition.Sequence.States).Count -gt 100) {
                throw "Example must be a named, disabled HandGI gesture export with a supported action and sequence: $($file.Name)"
            }
            if ($definition.PSObject.Properties['MinimumConfidence'] -and
                ([double]$definition.MinimumConfidence -lt 0.25 -or [double]$definition.MinimumConfidence -gt 0.99)) {
                throw "Example confidence is outside the supported range: $($file.Name)"
            }
            foreach ($stage in $definition.Sequence.States) {
                foreach ($holdName in @('LeftHoldMilliseconds', 'RightHoldMilliseconds')) {
                    if ($stage.PSObject.Properties[$holdName] -and
                        ([double]$stage.$holdName -lt 1 -or [double]$stage.$holdName -gt 10000 -or
                         [double]$stage.$holdName -ne [Math]::Truncate([double]$stage.$holdName))) {
                        throw "Example $holdName must be a whole number from 1 to 10000 milliseconds: $($file.Name)"
                    }
                }
            }
            $relative = $file.FullName.Substring($examplePrefix.Length)
            $destination = Assert-PreviewChildPath (Join-Path (Join-Path $package 'examples') $relative) $package
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
            Copy-Item -LiteralPath $file.FullName -Destination $destination
            $exampleCount++
        }
    }
    Write-Host "Included $exampleCount disabled example exports. Nothing was imported or enabled."

    # Keep original license and third-party notice files from the exact restored packages.
    $packageIds = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $deps = Get-Content -LiteralPath (Join-Path $application 'Tlachihuani.HandGI.deps.json') -Raw | ConvertFrom-Json
    foreach ($library in $deps.libraries.PSObject.Properties) {
        if ($library.Value.type -eq 'package') { [void]$packageIds.Add($library.Name.ToLowerInvariant()) }
    }
    foreach ($framework in $frameworks) { [void]$packageIds.Add(($framework.name + '.Runtime.win-x64/' + $framework.version).ToLowerInvariant()) }
    $noticeIndex = @()
    foreach ($id in $packageIds) {
        $source = Assert-PreviewChildPath (Join-Path $env:NUGET_PACKAGES $id.Replace('/', '\')) $env:NUGET_PACKAGES
        if (!(Test-Path -LiteralPath $source -PathType Container)) { throw "Pinned package notice source is missing: $id" }
        $folder = Assert-PreviewChildPath (Join-Path $licenses ('packages\' + $id.Replace('/', '\'))) $licenses
        [void][IO.Directory]::CreateDirectory($folder)
        $noticeFiles = @(Get-ChildItem -LiteralPath $source -File | Where-Object { $_.Name -match '(?i)^(license|licence|notice|third.?party|copying)' -or $_.Extension -ieq '.nuspec' })
        if ($noticeFiles.Count -eq 0) { throw "No license metadata was found for $id." }
        foreach ($file in $noticeFiles) { Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $folder $file.Name) }
        $noticeIndex += @{Package=$id; Files=@($noticeFiles.Name)}
    }
    Write-PreviewText (Join-Path $licenses 'package-notices.json') ($noticeIndex | ConvertTo-Json -Depth 8)

    Assert-VisibleDevelopmentConsole
    Write-Host 'Verifying the published app and pinned models (camera OFF).' -ForegroundColor Cyan
    # PowerShell does not reliably wait for a directly invoked WinExe. Retain this exact process
    # handle and wait explicitly; inspect attaches to this already visible console.
    $inspection = Start-Process -FilePath (Join-Path $application 'Tlachihuani.HandGI.exe') -ArgumentList 'inspect' -WorkingDirectory $application -NoNewWindow -PassThru
    try {
        [void]$inspection.Handle
        $inspectionTimer = [Diagnostics.Stopwatch]::StartNew()
        $nextInspectionProgress = 10
        while (!$inspection.HasExited) {
            if ($inspectionTimer.Elapsed.TotalSeconds -ge 120) {
                $inspection.Kill()
                if (!$inspection.WaitForExit(5000)) { throw 'Published HandGI inspection did not exit after its owned process was asked to stop.' }
                throw 'Published HandGI inspection exceeded 120 seconds; its owned process was stopped.'
            }
            if ($inspectionTimer.Elapsed.TotalSeconds -ge $nextInspectionProgress) {
                Write-Host "Published model inspection is running ($([int]$inspectionTimer.Elapsed.TotalSeconds) seconds)."
                $nextInspectionProgress += 10
            }
            Start-Sleep -Milliseconds 250
            $inspection.Refresh()
        }
        $inspection.WaitForExit()
        if ($inspection.ExitCode -ne 0) { throw "Published HandGI model inspection failed: $($inspection.ExitCode)" }
    } finally {
        try {
            if (!$inspection.HasExited) { $inspection.Kill(); [void]$inspection.WaitForExit(5000) }
        } finally { $inspection.Dispose() }
    }
    if (Test-Path -LiteralPath (Join-Path $package 'data')) { throw 'The distribution accidentally includes user data.' }

    $packagePrefix = [IO.Path]::GetFullPath($package).TrimEnd('\') + '\'
    $inventory = @(Get-ChildItem -LiteralPath $package -Recurse -File -Force | Sort-Object FullName | ForEach-Object {
        @{Path=$_.FullName.Substring($packagePrefix.Length).Replace('\','/'); Bytes=$_.Length; Sha256=(Get-PreviewFileHash $_.FullName)}
    })
    $manifest = [ordered]@{Product='Tlachihuani HandGI'; Version=$Version; Runtime='win-x64'; SelfContained=$true;
        CameraStartsOff=$true; PersistentData='data'; DisabledExampleCount=$exampleCount; BuiltUtc=[DateTime]::UtcNow.ToString('o'); Files=$inventory}
    Write-PreviewText (Join-Path $package 'package.manifest.json') ($manifest | ConvertTo-Json -Depth 8)

    Assert-VisibleDevelopmentConsole
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archiveName = "Tlachihuani-$Version-HandGI-windows-x64.zip"
    $archive = Join-Path $previewRun $archiveName
    [IO.Compression.ZipFile]::CreateFromDirectory($package, $archive, [IO.Compression.CompressionLevel]::Optimal, $false)
    $expected = New-Object 'Collections.Generic.Dictionary[string,object]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($file in Get-ChildItem -LiteralPath $package -Recurse -File -Force) {
        $relative = $file.FullName.Substring($packagePrefix.Length).Replace('\','/')
        $expected.Add($relative, @{Bytes=$file.Length; Sha256=(Get-PreviewFileHash $file.FullName)})
    }
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        $seen = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
        foreach ($entry in $zip.Entries) {
            if ($entry.FullName.EndsWith('/')) { continue }
            $key = $entry.FullName.Replace('\','/')
            if ($key.StartsWith('/') -or $key.Contains(':') -or $key.Split('/') -contains '..' -or !$seen.Add($key) -or !$expected.ContainsKey($key)) {
                throw "Unexpected or unsafe ZIP entry: $key"
            }
            $stream = $entry.Open()
            try { $hash = Get-PreviewStreamHash $stream }
            finally { $stream.Dispose() }
            if ($entry.Length -ne $expected[$key].Bytes -or $hash -cne $expected[$key].Sha256) { throw "ZIP byte verification failed: $key" }
        }
        if ($seen.Count -ne $expected.Count) { throw 'The ZIP is missing package files.' }
    } finally { $zip.Dispose() }
    $archiveHash = Get-PreviewFileHash $archive
    Write-PreviewText ($archive + '.sha256') ($archiveHash + '  ' + $archiveName + "`r`n")
    Write-PreviewText (Join-Path $previewRun 'verification.json') ([ordered]@{Version=$Version; Files=$expected.Count;
        ZipBytes=(Get-Item -LiteralPath $archive).Length; ZipSha256=$archiveHash; CameraOpened=$false;
        FileVersionsVerified=$true; ProductBinaryCount=$productBinaries.Count; PrivateRuntimeVerified=$true; PinnedModelsVerified=$true; ZipContentsVerified=$true} | ConvertTo-Json)

    # Promote only verified bytes. A failed copy leaves the previous preview untouched.
    $dist = Join-Path $previewRoot 'dist'
    [void][IO.Directory]::CreateDirectory($dist)
    $copies = @()
    foreach ($source in $archive, ($archive + '.sha256')) {
        $target = Assert-PreviewChildPath (Join-Path $dist ([IO.Path]::GetFileName($source))) $dist
        $staged = $target + '.new'
        Copy-Item -LiteralPath $source -Destination $staged -Force
        if ((Get-PreviewFileHash $source) -cne (Get-PreviewFileHash $staged)) { throw 'Distribution copy hash mismatch.' }
        $copies += @{Target=$target; Stage=$staged; Backup=$target+'.previous'; Existed=(Test-Path -LiteralPath $target); Done=$false}
    }
    try {
        foreach ($copy in $copies) {
            if ($copy.Existed) { [IO.File]::Replace($copy.Stage, $copy.Target, $copy.Backup) }
            else { [IO.File]::Move($copy.Stage, $copy.Target) }
            $copy.Done = $true
        }
    } catch {
        foreach ($copy in $copies) {
            if (!$copy.Done) { continue }
            if ($copy.Existed) { [IO.File]::Replace($copy.Backup, $copy.Target, $null) }
            else { [IO.File]::Delete($copy.Target) }
        }
        throw
    }
    foreach ($copy in $copies) { if (Test-Path -LiteralPath $copy.Backup) { Remove-Item -LiteralPath $copy.Backup -Force } }
    Write-Host "READY: $(Join-Path $dist $archiveName)" -ForegroundColor Green
    Write-Host "SHA-256: $archiveHash"
    Write-Host "Verified $($expected.Count) ZIP files. Camera stayed off. Evidence: $previewRun"
    Write-Host 'No installation, service registration, Git tag, commit or upload was performed.'
} finally {
    if ($previewTranscript) { Stop-Transcript | Out-Null }
    if ($previewLock) { $previewLock.Dispose() }
    foreach ($name in $previewSavedEnvironment.Keys) { [Environment]::SetEnvironmentVariable($name, $previewSavedEnvironment[$name], 'Process') }
    Pop-Location
}
