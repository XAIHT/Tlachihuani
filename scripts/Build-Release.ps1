# One visible, fail-closed path from the latest local release tag to dist.
[CmdletBinding()]
param([switch]$CaptureInstalledHandGI)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$savedEnvironment=@{}
foreach($name in 'TEMP','TMP','DOTNET_CLI_HOME','NUGET_PACKAGES','DOTNET_CLI_TELEMETRY_OPTOUT','DOTNET_GENERATE_ASPNET_CERTIFICATE','PYTHONDONTWRITEBYTECODE','TLACHIHUANI_USER_DIR','TL_PUBLISH_DIR','TL_SETUP_WORK','TL_SETUP_OUTPUT'){
    $savedEnvironment[$name]=[Environment]::GetEnvironmentVariable($name,'Process')
}
$lock=$null
$transcribing=$false
$currentStage=$null
$totalTime=[Diagnostics.Stopwatch]::StartNew()
# Windows PowerShell can inherit a module path from another host that prevents
# Get-FileHash autoloading. Hash the actual streams without relying on that host.
function Get-ReleaseFileHash([string]$Path) {
    $stream=[IO.File]::OpenRead($Path)
    $sha=[Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $sha.Dispose(); $stream.Dispose() }
}
Push-Location -LiteralPath $root
try {
    $cache=Join-Path $root 'artifacts\release-cache'
    [void][IO.Directory]::CreateDirectory($cache)
    # Set scratch BEFORE the visibility probe compiles its native declarations.
    $env:TEMP=$env:TMP=$cache
    # Developer build traces and test state belong to the checkout, not AppData.
    $env:TLACHIHUANI_USER_DIR=Join-Path $cache 'user-state'
    $env:DOTNET_CLI_HOME=Join-Path $cache 'dotnet'
    $env:NUGET_PACKAGES=Join-Path $cache 'packages'
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
    $env:PYTHONDONTWRITEBYTECODE='1'
    . "$PSScriptRoot\Assert-Visible.ps1"
    Assert-VisibleDevelopmentConsole
    try{$lock=[IO.File]::Open((Join-Path $cache 'release.lock'),'OpenOrCreate','ReadWrite','None')}
    catch{throw 'Another release build holds the release lock. Let it finish first.'}
    $run=Join-Path $root ('artifacts\release-builds\'+[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8))
    [void][IO.Directory]::CreateDirectory($run)
    Start-Transcript -LiteralPath (Join-Path $run 'build.log') | Out-Null
    $transcribing=$true
    Write-Host "Directorio fuente: $root"
    Write-Host "Registro de esta compilacion: $run\build.log"
    $publish=Join-Path $run 'publish'
    $setupWork=Join-Path $run 'setup-work'
    $setupOutput=Join-Path $run 'setup'
    $payloadCheck=Join-Path $run 'payload-check'
    $msi=Join-Path $setupWork 'Tlachihuani.msi'
    $steps=[ordered]@{}
    $steps['Leer la etiqueta local y preparar las fuentes'] = {
        foreach($tool in 'git','python','dotnet'){
            if(!(Get-Command $tool -ErrorAction SilentlyContinue)){throw "Falta la herramienta $tool."}
        }
        python -B -m unittest discover -s tests/integration -p test_release_version.py -v
        if($LASTEXITCODE){throw 'Fallo la prueba de seleccion de version.'}
        $record=python -B scripts/release_version.py --stamp
        if($LASTEXITCODE){throw 'No se pudo seleccionar la etiqueta local y aplicar su version.'}
        $release=$record | ConvertFrom-Json
        $version=$release.version
        Write-Host "Etiqueta local: $($release.tag) | Version: $version | HEAD: $($release.commit)"
        if($release.working_tree_modified){Write-Host 'Se incluyen los cambios locales guardados en el directorio de desarrollo.'}
        $record | Set-Content -LiteralPath (Join-Path $run 'source.json') -Encoding UTF8
    }
    if($CaptureInstalledHandGI){
        # Pin the reader for both passes. After uninstall, the fresh publication
        # supplies the assemblies and model catalog, never the operator's data.
        $app=Join-Path $env:ProgramFiles 'XAIHT\Tlachihuani\HandGI'
        $hasApp=Test-Path -LiteralPath (Join-Path $app 'Tlachihuani.HandGI.dll') -PathType Leaf
        $hasCore=Test-Path -LiteralPath (Join-Path $app 'Tlachihuani.HandGI.Core.dll') -PathType Leaf
        if(($hasApp -ne $hasCore) -or (!$hasApp -and (Test-Path -LiteralPath (Join-Path $app 'Tlachihuani.HandGI.exe')))){
            throw "Instalacion incompleta de HandGI en $app. Revisa los archivos antes de capturar."
        }
        $captureParams=@{
            HandGIUserDirectory=Join-Path $env:LOCALAPPDATA 'XAIHT\Tlachihuani\HandGI'
            InstallDirectory=$app
        }
        if(!$hasApp){
            $captureParams.InstallDirectory=Join-Path $publish 'HandGI'
            $captureParams.RequireSaved=$true
            Write-Host 'HandGI desinstalado. Se leera tu configuracion con el HandGI generado en esta compilacion.'
        }
        $captureStep = {
            $master=Join-Path $root 'config\HandGI.ReleaseSettings.json'
            $snapshot=Join-Path $run 'HandGI.ReleaseSettings.json'
            Write-Host "Datos de HandGI: $($captureParams.HandGIUserDirectory)"
            Write-Host "Lector de HandGI: $($captureParams.InstallDirectory)"
            & "$PSScriptRoot\Capture-HandGIReleaseSettings.ps1" @captureParams -OutputPath $snapshot
            $captureHash=Get-ReleaseFileHash $snapshot
            # Publish the exact bytes captured for this run, even if another editor
            # changes the repository master. The MSI must later match this snapshot.
            $pendingMaster=$master+'.'+[IO.Path]::GetFileName($run)+'.new'
            try {
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($master))
                [IO.File]::Copy($snapshot,$pendingMaster)
                if([IO.File]::Exists($master)){[IO.File]::Replace($pendingMaster,$master,[NullString]::Value)}
                else{[IO.File]::Move($pendingMaster,$master)}
            } finally {
                if([IO.File]::Exists($pendingMaster)){[IO.File]::Delete($pendingMaster)}
            }
            Write-Host "SHA-256 de la configuracion capturada: $captureHash"
        }
        if($hasApp){$steps['Capturar la configuracion de HandGI instalado']=$captureStep}
    }
    $steps['Compilar el codigo local y ejecutar las pruebas'] = {
        & "$PSScriptRoot\Build.ps1" -Mode Check -Rebuild:$CaptureInstalledHandGI
    }
    $steps['Generar los seis componentes para Windows x64'] = {
        & "$PSScriptRoot\Build.ps1" -Mode Publish -PublishDirectory $publish
    }
    if($CaptureInstalledHandGI -and !$hasApp){
        $steps['Capturar la configuracion guardada de HandGI']=$captureStep
    }
    $steps['Crear el MSI, Installer.exe y el ZIP'] = {
        & "$PSScriptRoot\Build-Setup.ps1" -PublishDirectory $publish -WorkDirectory $setupWork -OutputDirectory $setupOutput
        $archive=Join-Path $setupOutput "$version\Tlachihuani_Release_v${version}_Win11x64.zip"
    }
    $steps['Verificar los archivos del MSI y el primer inicio de HandGI'] = {
        $handGiChecks=Join-Path $root 'tests\Tlachihuani.HandGI.Checks\bin\Release\net10.0-windows10.0.19041.0\Tlachihuani.HandGI.Checks.dll'
        python -B tests/integration/check_setup_payload.py $msi $payloadCheck $publish $handGiChecks
        if($LASTEXITCODE){throw 'Fallo la verificacion del contenido del MSI.'}
    }
    $steps['Validar el ZIP y el MSI incrustado en Installer.exe'] = {
        python -B tests/integration/check_setup_zip.py $archive (Join-Path $run 'zip-check') $msi
        if($LASTEXITCODE){throw 'Fallo la verificacion del ZIP.'}
    }
    if($CaptureInstalledHandGI){
        $steps['Comparar tu configuracion guardada con el HandGI extraido del MSI'] = {
            $layout=Join-Path $payloadCheck 'installed-layout'
            $embedded=Join-Path $layout 'Setup\HandGI.ReleaseSettings.json'
            if((Get-ReleaseFileHash $embedded) -ne $captureHash){throw 'La configuracion del MSI difiere de la captura inicial.'}
            & "$PSScriptRoot\Capture-HandGIReleaseSettings.ps1" @captureParams -VerifyOnly -OutputPath $embedded -CompareDirectory (Join-Path $layout 'HandGI')
            Write-Host "Paridad verificada con los datos guardados. SHA-256 de HandGI: $captureHash"
        }
    }
    $steps['Entregar el ZIP y su SHA-256 en dist'] = {
        $dist=Join-Path $root 'dist'
        [void][IO.Directory]::CreateDirectory($dist)
        $copies=@()
        foreach($source in $archive,($archive+'.sha256')){
            $target=Join-Path $dist ([IO.Path]::GetFileName($source))
            $stage=$target+'.new'
            Copy-Item -LiteralPath $source -Destination $stage -Force
            if((Get-ReleaseFileHash $source) -ne (Get-ReleaseFileHash $stage)){throw 'Distribution copy hash mismatch.'}
            $copies+=@{Target=$target; Stage=$stage; Backup=$target+'.previous'; Existed=(Test-Path -LiteralPath $target); Done=$false}
        }
        try{
            foreach($copy in $copies){
                if($copy.Existed){[IO.File]::Replace($copy.Stage,$copy.Target,$copy.Backup)}else{[IO.File]::Move($copy.Stage,$copy.Target)}
                $copy.Done=$true
            }
        }catch{
            foreach($copy in $copies){
                if($copy.Done){
                    if($copy.Existed){[IO.File]::Replace($copy.Backup,$copy.Target,$null)}else{[IO.File]::Delete($copy.Target)}
                }
            }
            throw
        }
        foreach($copy in $copies){if(Test-Path -LiteralPath $copy.Backup){Remove-Item -LiteralPath $copy.Backup -Force}}
    }

    $number=0
    foreach($name in $steps.Keys){
        Write-Host ("[PENDIENTE] {0}/{1} {2}" -f (++$number),$steps.Count,$name)
    }
    $number=0
    foreach($name in $steps.Keys){
        $number++
        $currentStage="$number/$($steps.Count) $name"
        $elapsed=[Diagnostics.Stopwatch]::StartNew()
        Write-Host ("[{0:HH:mm:ss}] [EN CURSO] {1}" -f (Get-Date),$currentStage) -ForegroundColor Cyan
        # The workload stays in this foreground console. A separate timer only prints
        # elapsed time when a compiler or compression tool is quiet for a long time.
        $stop=[Threading.ManualResetEvent]::new($false)
        $ticker=[PowerShell]::Create()
        try {
            [void]$ticker.AddScript({
                param($signal,$stage,$clock)
                while(!$signal.WaitOne(20000)){
                    [Console]::WriteLine(('[{0:HH:mm:ss}] [EN CURSO] {1} ({2:n0} s)' -f [DateTime]::Now,$stage,$clock.Elapsed.TotalSeconds))
                }
            }).AddArgument($stop).AddArgument($currentStage).AddArgument($elapsed)
            $tick=$ticker.BeginInvoke()
            . ($steps[$name])
        } finally {
            [void]$stop.Set()
            try { if($tick){[void]$ticker.EndInvoke($tick)} }
            finally { $tick=$null; $ticker.Dispose(); $stop.Dispose() }
        }
        Write-Host ("[{0:HH:mm:ss}] [TERMINADA] {1} ({2:n1} s)" -f (Get-Date),$currentStage,$elapsed.Elapsed.TotalSeconds) -ForegroundColor Green
        $currentStage=$null
    }
    Write-Host ("COMPILACION COMPLETA | Tlachihuani {0} | {1:n1} min" -f $version,$totalTime.Elapsed.TotalMinutes) -ForegroundColor Green
    Write-Host "READY: $(Join-Path $dist ([IO.Path]::GetFileName($archive)))" -ForegroundColor Green
    Write-Host "SHA-256: $dist\$([IO.Path]::GetFileName($archive)).sha256"
    Write-Host "Registro: $run\build.log"
} catch {
    if($currentStage){Write-Host ("[{0:HH:mm:ss}] [FALLIDA] {1} ({2:n1} s)" -f (Get-Date),$currentStage,$elapsed.Elapsed.TotalSeconds) -ForegroundColor Red}
    if($run){Write-Host "Registro: $run\build.log"}
    Write-Error $_ -ErrorAction Continue
    exit 1
} finally {
    if($transcribing){Stop-Transcript | Out-Null}
    if($lock){$lock.Dispose()}
    foreach($name in $savedEnvironment.Keys){[Environment]::SetEnvironmentVariable($name,$savedEnvironment[$name],'Process')}
    Pop-Location
}
