# Unit checks for the setup wizards: the words for every result and how they read
# Windows Installer's messages. Compiles the real setup sources together with
# SetupTests.cs, once as the Installer and once as the Uninstaller, and runs them.
# Run from a verified visible foreground PowerShell console. Changes no installed
# product or services; relocation checks create and remove private fixture scratch.
param([string]$Work)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\..\scripts\Assert-Visible.ps1"
Assert-VisibleDevelopmentConsole
$root=Split-Path (Split-Path $PSScriptRoot)
$src=Join-Path $root 'packaging\setup'
if(!$Work){$Work=Join-Path $root ('artifacts\verification\setup-unit-'+[Guid]::NewGuid().ToString('N'))}
[void][IO.Directory]::CreateDirectory($Work)
$csc=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$product=Join-Path $Work 'Product.cs'
$payload=Join-Path $Work 'Payload.cs'
'internal static class Product { public const string Code="{00000000-0000-4000-8000-000000000001}", Name="Tlachihuani.UnitChecks", Family="00000000-0000-4000-8000-000000000002"; }' | Set-Content -LiteralPath $product -Encoding ASCII
'internal static class Payload { public const long InstalledBytes=104857600L, PackageBytes=52428800L; }' | Set-Content -LiteralPath $payload -Encoding ASCII
$sources=@($product,(Join-Path $src 'Ownership.cs'),(Join-Path $src 'ServiceIdentity.cs'),(Join-Path $src 'InstalledResidents.cs'),(Join-Path $src 'SetupRelocation.cs'),(Join-Path $src 'Explain.cs'),(Join-Path $src 'Transaction.cs'),(Join-Path $src 'Wizard.cs'),(Join-Path $PSScriptRoot 'SetupTests.cs'))
$refs='/reference:System.ServiceProcess.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll'
$failed=$false
foreach($flavour in @(@{Name='Installer';Define=@();Extra=@($payload)},@{Name='Uninstaller';Define=@('/define:REMOVE');Extra=@()})){
  $exe=Join-Path $Work ('SetupChecks-'+$flavour.Name+'.exe')
  Write-Host "Compiling the $($flavour.Name) sources with the checks..."
  # Write-Host keeps native output in a transcript too (Windows PowerShell drops it otherwise).
  & $csc /nologo /platform:x64 /target:exe /main:SetupTests ('/out:'+$exe) $refs @($flavour.Define) @($flavour.Extra) @sources | ForEach-Object { Write-Host $_ }
  if($LASTEXITCODE){throw "The $($flavour.Name) sources did not compile."}
  Write-Host "Running the $($flavour.Name) checks..."
  & $exe | ForEach-Object { Write-Host $_ }
  if($LASTEXITCODE){$failed=$true;Write-Host "$($flavour.Name) checks FAILED" -ForegroundColor Red}
  else{Write-Host "$($flavour.Name) checks passed" -ForegroundColor Green}
}
if($failed){throw 'Setup unit checks failed.'}
Write-Host 'All setup unit checks passed.' -ForegroundColor Green
