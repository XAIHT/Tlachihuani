# Real MSI checks against ONLY the separately identified inert QA package.
# Run in an elevated, verified visible console. Never starts the real HandGI camera.
# No UI Automation or mouse/keyboard input. Existing visible unattended wizard
# options, native process metadata and log receipts drive the checks. Interactive
# installed-copy acceptance is separate; setup units exercise private-copy cleanup.
# No process-name cleanup: every fixture process is retained by its owned handle.
param(
    [Parameter(Mandatory)][string]$Bundle,
    [string]$Work,
    [ValidateSet('all','overview','external','registered')][string]$Case='all',
    [switch]$ResumeInstalledQa,
    [string]$ExpectedProductCode=''
)
$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot)
. (Join-Path $root 'scripts\Assert-Visible.ps1')
Assert-VisibleDevelopmentConsole
if(!([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    throw 'Use an elevated, visible development console for the isolated QA package.'
}
$product='Tlachihuani.SetupAcceptance'
$program=[IO.Path]::GetFullPath((Join-Path $env:ProgramFiles "XAIHT\$product"))
$services=@($product,"$product.Jobs","$product.RemoteController")
$bundlePath=[IO.Path]::GetFullPath($Bundle)
if(!$Work){$Work=Join-Path $root ('artifacts\verification\setup-folder-release-'+[Guid]::NewGuid().ToString('N'))}
$workPath=[IO.Path]::GetFullPath($Work)
function Is-Within([string]$Path,[string]$Parent){
    return [IO.Path]::GetFullPath($Path).StartsWith([IO.Path]::GetFullPath($Parent).TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)
}
function Assert-OutsideProfiles([string]$Path){
    $profiles=@([Environment]::GetFolderPath('UserProfile'))
    $list='HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList'
    $profiles+= [Environment]::ExpandEnvironmentVariables((Get-ItemProperty $list).ProfilesDirectory)
    $profiles+=@(Get-ChildItem $list | ForEach-Object { (Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).ProfileImagePath } |
        Where-Object { $_ } | ForEach-Object { [Environment]::ExpandEnvironmentVariables($_) })
    foreach($profile in $profiles){if($profile -and ((Is-Within $Path $profile) -or $Path.Equals([IO.Path]::GetFullPath($profile),[StringComparison]::OrdinalIgnoreCase))){throw "Scratch cannot use a user profile: $Path"}}
}
Assert-OutsideProfiles $workPath
if(!(Is-Within $workPath $root)){throw 'Verification scratch must be inside this checkout.'}
[void][IO.Directory]::CreateDirectory($workPath)
$report=Join-Path $workPath 'folder-release.txt'
function Say([string]$Text){Write-Host $Text;[IO.File]::AppendAllText($report,$Text+[Environment]::NewLine)}
function Check([bool]$Pass,[string]$Text){if(!$Pass){throw $Text};Say "PASS $Text"}
function Wait-For([string]$Label,[scriptblock]$Predicate,[int]$Seconds=40){
    $until=[DateTime]::UtcNow.AddSeconds($Seconds)
    do{$value=& $Predicate;if($value){return $value};Start-Sleep -Milliseconds 150}while([DateTime]::UtcNow -lt $until)
    throw "Timed out: $Label"
}
foreach($name in 'Installer','Uninstaller'){
    $image=Join-Path $bundlePath "$name.exe"
    if([Diagnostics.FileVersionInfo]::GetVersionInfo($image).ProductName -ne $product){throw "Refusing a non-QA $name executable."}
}
function Registration {
    return @(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' |
        Where-Object { $_.DisplayName -eq $product })
}
$oldUser=$env:TLACHIHUANI_USER_DIR
$env:TLACHIHUANI_USER_DIR=Join-Path $workPath 'wizard-log'
$fixtures=[Collections.Generic.List[object]]::new()
function Own-Process($Process,[string]$Image,[switch]$Launched){
    $null=$Process.Handle
    if($Process.HasExited){
        if(!$Launched){throw 'A discovered process exited before its identity could be verified.'}
    }elseif(![String]::Equals($Process.MainModule.FileName,[IO.Path]::GetFullPath($Image),[StringComparison]::OrdinalIgnoreCase)){throw 'Started process image identity differs.'}
    return [pscustomobject]@{Process=$Process;Image=$Image;Started=$Process.StartTime.ToUniversalTime().Ticks}
}
function Start-Owned([string]$Image,[string]$Arguments='',[string]$Directory=$env:SystemRoot){
    $start=[Diagnostics.ProcessStartInfo]::new($Image,$Arguments)
    $start.UseShellExecute=$false;$start.WorkingDirectory=$Directory
    return Own-Process ([Diagnostics.Process]::Start($start)) $Image -Launched
}
function Window-Of($Owned){
    $p=$Owned.Process
    return Wait-For 'the owned setup/fixture window' {
        if($p.HasExited){throw 'The owned process exited before opening its window.'}
        $p.Refresh()
        if($p.MainWindowHandle -ne [IntPtr]::Zero){$p.MainWindowHandle}
    }
}
function Await-Outcome($Owned,[string]$Heading){
    $log=Join-Path $env:TLACHIHUANI_USER_DIR 'Tlachihuani.log'
    $tag='setup  ['+$Owned.Process.Id+':'
    [void](Wait-For $Heading {
        if(Test-Path -LiteralPath $log){
            $stream=[IO.File]::Open($log,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
            $reader=[IO.StreamReader]::new($stream)
            try{
                while($null -ne ($line=$reader.ReadLine())){
                    if($line.Contains($tag) -and $line.Contains('result: '+$Heading+' (exit code 0)')){return $true}
                }
            }finally{
                $reader.Dispose();$stream.Dispose()
            }
        }
        if($Owned.Process.HasExited){throw 'Setup exited without its expected successful result receipt.'}
    } 180)
    Check (!$Owned.Process.HasExited) 'the successful result is being held visibly for assertions'
}
function Get-Digest([string]$Path){
    $hash=[Security.Cryptography.SHA256]::Create()
    $stream=[IO.File]::Open($Path,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
    try{return [BitConverter]::ToString($hash.ComputeHash($stream))}finally{$stream.Dispose();$hash.Dispose()}
}
function Assert-QaRegistration($Entries){
    $items=@($Entries)
    $description=($items | ForEach-Object { "$($_.PSChildName) at $($_.InstallLocation)" }) -join '; '
    Check ($items.Count -eq 1) "exactly one isolated QA product is registered (found $($items.Count): $description)"
    $location=[IO.Path]::GetFullPath([string]$items[0].InstallLocation).TrimEnd('\')
    Check ($location.Equals($program,[StringComparison]::OrdinalIgnoreCase)) "isolated product registration points to the exact QA directory ($location)"
    if($ExpectedProductCode){
        $expected=([Guid]::Parse($ExpectedProductCode)).ToString('B')
        Check ($items[0].PSChildName -eq $expected) "QA registration matches the explicitly expected ProductCode $expected"
    }
}
function Wait-Exit($Owned,[int]$Seconds=40){
    [void](Wait-For 'the owned process to exit' {$Owned.Process.HasExited} $Seconds)
    return $Owned.Process.ExitCode
}
function Assert-EmptyFolderReleased([string]$Label){
    Check (!(Test-Path -LiteralPath $program)) "$Label left no install folder"
    [void][IO.Directory]::CreateDirectory($program)
    $renamed=$program+'.released-'+[Guid]::NewGuid().ToString('N')
    # Both final absolute paths are direct children of the same QA vendor folder.
    if([IO.Path]::GetDirectoryName($renamed) -ne [IO.Path]::GetDirectoryName($program)){throw 'Unexpected probe destination.'}
    [IO.Directory]::Move($program,$renamed)
    [IO.Directory]::Delete($renamed,$false)
    Say "PASS $Label permits empty-folder rename and nonrecursive deletion while the wizard is still open"
}
function Install-QA {
    if($script:resumePending){
        Assert-QaRegistration @(Registration)
        $script:resumePending=$false
        Say 'PASS continuing the explicitly verified QA installation from the interrupted harness'
        return
    }
    $owned=Start-Owned (Join-Path $bundlePath 'Installer.exe') '--unattended --no-tray-startup --hold 12'
    [void](Window-Of $owned)
    Await-Outcome $owned 'Installation complete'
    $reg=@(Registration)
    Assert-QaRegistration $reg
    Check ((Wait-Exit $owned) -eq 0) 'QA installation completed without restart'
}
function Start-Residents {
    $active=@()
    foreach($relative in 'Tray\Tlachihuani.Tray.exe','HandGI\Tlachihuani.HandGI.exe'){
        $fixtureArguments=if($relative.StartsWith('HandGI')){'--ignore-shutdown'}else{''}
        $owned=Start-Owned (Join-Path $program $relative) $fixtureArguments
        $fixtures.Add($owned);$active+=$owned
        [void](Window-Of $owned)
    }
    foreach($name in $services){
        Start-Service -Name $name
        [void](Wait-For "$name running" {(Get-Service -Name $name).Status -eq 'Running'})
    }
    return $active
}
function Identity-Hashes {
    $result=@{}
    foreach($name in $services){
        $folder=Join-Path (Join-Path $env:ProgramData 'XAIHT') $name
        foreach($file in @(Get-ChildItem -LiteralPath $folder -File -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -in 'installation.json','setup-owner.txt' })){
            $result[$file.FullName]=(Get-Digest $file.FullName)
        }
    }
    return $result
}
function Assert-Removed($Active,$Decoy,$Before,[string]$Label){
    foreach($owned in $Active){Check $owned.Process.HasExited "$Label stopped the exact resident $([IO.Path]::GetFileName($owned.Image))"}
    Check (!$Decoy.Process.HasExited) "$Label preserved an unrelated same-name process outside the install root"
    Check (@(Registration).Count -eq 0) "$Label removed only the QA product registration"
    foreach($name in $services){Check ($null -eq (Get-Service -Name $name -ErrorAction SilentlyContinue)) "$Label removed QA service $name"}
    foreach($path in $Before.Keys){Check ((Test-Path -LiteralPath $path) -and (Get-Digest $path) -eq $Before[$path]) "$Label retained identity $path"}
    Check (!(Test-Path -LiteralPath $program)) "$Label removed all installed files and directories without reboot"
}
try{
    $script:resumePending=$false
    $existing=@(Registration)
    if($ResumeInstalledQa){
        if($Case -eq 'overview' -or !$ExpectedProductCode){throw 'QA resume requires an explicit ExpectedProductCode and a removal case.'}
        Assert-QaRegistration $existing
        foreach($directory in @($program,(Join-Path $program 'Tray'),(Join-Path $program 'HandGI'))){
            for($parent=[IO.DirectoryInfo]::new($directory);$null -ne $parent;$parent=$parent.Parent){
                if($parent.Exists -and ($parent.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "QA resume refuses redirected path: $directory"}
            }
        }
        Check ((Get-Digest (Join-Path $program 'Uninstaller.exe')) -eq (Get-Digest (Join-Path $bundlePath 'Uninstaller.exe'))) 'the installed QA uninstaller is byte-identical to this supplied QA bundle'
        $images=@('Service\Tlachihuani.Service.exe','Jobs\Tlachihuani.Jobs.exe','RCServer\Tlachihuani.RC.Server.exe')
        for($i=0;$i -lt $services.Count;$i++){
            $service=Get-ItemProperty -LiteralPath ("HKLM:\SYSTEM\CurrentControlSet\Services\"+$services[$i])
            $expectedImage='"'+(Join-Path $program $images[$i])+'"'
            Check ($service.ImagePath -eq $expectedImage -and $service.ObjectName -eq ('NT SERVICE\'+$services[$i])) "resumed QA service has the exact installed image and virtual account: $($services[$i])"
        }
        $script:resumePending=$true
        Say 'Overview folder probe is skipped for this resumed installation; no empty-folder assumption is made.'
    }else{
        if($existing.Count -or (Test-Path -LiteralPath $program)){throw 'The QA product/folder already exists. Preserve and inspect it before this clean-install campaign.'}
        foreach($name in $services){if(Get-Service -Name $name -ErrorAction SilentlyContinue){throw "QA service already exists: $name"}}
    }
    if(!$ResumeInstalledQa -and $Case -in 'all','overview'){
        [void][IO.Directory]::CreateDirectory($program)
        $overview=Start-Owned (Join-Path $bundlePath 'Installer.exe') '' $program
        [void](Window-Of $overview)
        [IO.Directory]::Delete($program,$false)
        Assert-EmptyFolderReleased 'Installer Overview'
        # The owned overview has not started a transaction; end that exact handle.
        $overview.Process.Kill()
        [void](Wait-Exit $overview)
    }
    $decoy=$null
    foreach($mode in @('external','registered')){
        if($Case -ne 'all' -and $Case -ne $mode){continue}
        Install-QA
        if($null -eq $decoy){
            $decoyFolder=Join-Path $workPath 'unrelated-decoy'
            [void][IO.Directory]::CreateDirectory($decoyFolder)
            $decoyImage=Join-Path $decoyFolder 'Tlachihuani.Tray.exe'
            Copy-Item -LiteralPath (Join-Path $program 'Tray\Tlachihuani.Tray.exe') -Destination $decoyImage
            $decoy=Start-Owned $decoyImage
            $fixtures.Add($decoy);[void](Window-Of $decoy)
        }
        $active=@(Start-Residents)
        $identities=Identity-Hashes
        if($mode -eq 'external'){
            $external=Start-Owned (Join-Path $bundlePath 'Uninstaller.exe') '--unattended --hold 12'
            [void](Window-Of $external)
            Await-Outcome $external 'Removal complete'
            Assert-Removed $active $decoy $identities 'External unattended uninstaller'
            Assert-EmptyFolderReleased 'Removal complete'
            Check ((Wait-Exit $external 180) -eq 0) 'external unattended uninstaller returns the final success code without restart'
        }else{
            $registered=@(Registration)[0]
            if($registered.UninstallString -notmatch '(?i)^MsiExec\.exe\s+/X(?<code>\{[0-9A-F-]{36}\})$'){throw 'Unexpected QA uninstall registration.'}
            $code=$Matches['code']
            $log=Join-Path $workPath 'registered-remove.log'
            $msi=Start-Owned (Join-Path $env:SystemRoot 'System32\msiexec.exe') "/x $code /passive /norestart /L*v ""$log"""
            Check ((Wait-Exit $msi 180) -eq 0) 'registered MSI removal completed without restart'
            Assert-Removed $active $decoy $identities 'Registered MSI removal'
        }
    }
    Say 'PASS all requested folder-release checks completed; camera never started'
}catch{
    Say "FAIL $($_.Exception.Message)"
    Say 'QA state and any setup window are retained for inspection; production was not changed.'
    throw
}finally{
    foreach($owned in $fixtures){
        try{
            if(!$owned.Process.HasExited -and $owned.Process.StartTime.ToUniversalTime().Ticks -eq $owned.Started -and
                [String]::Equals($owned.Process.MainModule.FileName,$owned.Image,[StringComparison]::OrdinalIgnoreCase)){
                # This is the retained handle of a fixture we started, never a name/PID lookup.
                $owned.Process.Kill();[void]$owned.Process.WaitForExit(5000)
            }
            $owned.Process.Dispose()
        }catch{Say "Fixture cleanup retained a process for inspection: $($_.Exception.Message)"}
    }
    $env:TLACHIHUANI_USER_DIR=$oldUser
}
