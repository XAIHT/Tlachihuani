# Visible end-to-end checks of the transactional setup wizards (Abort with full undo,
# live progress, results checked on the PC, the uninstaller's temporary copy, a killed
# administrator helper, another installation running, refusals, repeated cycles).
#
# Runs ONLY on the isolated QA package (Tlachihuani.SetupAcceptance: inert services and
# its own product, paths, services and identities). The production installation, its
# identities and downloads are never touched. Run from an ELEVATED, verified foreground
# PowerShell console (then the wizards need no further UAC prompts). Shoter photographs
# the whole desktop at every checkpoint.
#
#   .\tests\desktop\SetupTransactions.ps1 -Bundle <QA package folder> [-Cases ...]
param(
 [Parameter(Mandatory)][string]$Bundle,
 [string]$Work,
 [string[]]$Cases=@('install','remove','abort-install','abort-remove','window-closed','crash','busy','refused','relocated','cycles'),
 [string]$BaselineIdentities='',   # QA identity folders that existed before the campaign (default: those present at the start)
 [string]$InstallPause='',   # empty: the first step after CreateIdentity, read from the install case's log
 [string]$RemovePause='',    # empty: the first step after RemoveFiles, read from the remove case's log
 [switch]$Unelevated   # install/remove only: the real path, one Windows permission prompt per wizard
)
$ErrorActionPreference='Stop'
# Accept "-Cases a,b" from powershell.exe -File too (it arrives as one string there).
$Cases=@($Cases | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$root=Split-Path (Split-Path $PSScriptRoot)
. (Join-Path $root 'scripts\Assert-Visible.ps1')
Assert-VisibleDevelopmentConsole
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
if(!('TlachihuaniSetupTransactionInput' -as [type])){Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;using System.Text;using System.Threading;
public static class TlachihuaniSetupTransactionInput {
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern void keybd_event(byte k,byte s,uint f,UIntPtr e);
 [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
 [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
 [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public MOUSEINPUT mi; }
 [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
 [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
 [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,INPUT[] inputs,int size);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int length);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int length);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint process);
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

 // The top-level window a window belongs to.
 public static IntPtr Root(IntPtr h){ return h==IntPtr.Zero?IntPtr.Zero:GetAncestor(h,2); }
 // A window described for a person: its title, kind and process.
 public static string Describe(IntPtr h){
  IntPtr root=Root(h);
  if(root==IntPtr.Zero)return "no window";
  var title=new StringBuilder(256); GetWindowText(root,title,title.Capacity);
  var kind=new StringBuilder(256); GetClassName(root,kind,kind.Capacity);
  uint process; GetWindowThreadProcessId(root,out process);
  return "the window '"+title+"' ("+kind+", process "+process+")";
 }
 static INPUT Mouse(uint flags,int dx,int dy){ var input=new INPUT(); input.mi.dwFlags=flags; input.mi.dx=dx; input.mi.dy=dy; return input; }
 static bool PointerAt(int x,int y){
  for(int i=0;i<20;i++){ POINT p; if(GetCursorPos(out p) && Math.Abs(p.X-x)<=2 && Math.Abs(p.Y-y)<=2)return true; Thread.Sleep(10); }
  return false;
 }
 // Clicks the middle of a button, but only while that spot really shows the button (for a
 // button without its own window handle: the setup window). The pointer move, the press and
 // the release reach Windows as ONE batch of input, so nothing a person does with the mouse
 // or the keyboard can land in between. Returns "" once the click was sent, otherwise why not.
 public static string ClickAt(IntPtr window,IntPtr button,int x,int y){
  IntPtr previous=IntPtr.Zero; bool restore=false;
  try{
   if(button!=IntPtr.Zero){
    // Real screen pixels for every call below, whatever the display scaling is.
    try{ previous=SetThreadDpiAwarenessContext(new IntPtr(-4)); restore=previous!=IntPtr.Zero; }catch(EntryPointNotFoundException){}
    RECT r;
    if(!GetWindowRect(button,out r))return "the button is gone";
    x=(r.Left+r.Right)/2; y=(r.Top+r.Bottom)/2;
   }
   POINT at; at.X=x; at.Y=y;
   IntPtr under=WindowFromPoint(at);
   if(button!=IntPtr.Zero){ if(under!=button && !IsChild(button,under))return "the button is covered by "+Describe(under); }
   else if(Root(under)!=Root(window))return "the setup window is covered by "+Describe(under);
   int left=GetSystemMetrics(76),top=GetSystemMetrics(77),width=GetSystemMetrics(78),height=GetSystemMetrics(79);
   if(width<2 || height<2)return "Windows did not report the size of the screen";
   int dx=(int)Math.Round((x-left)*65535.0/(width-1)),dy=(int)Math.Round((y-top)*65535.0/(height-1));
   const uint MOVE=0x0001,DOWN=0x0002,UP=0x0004,VIRTUALDESK=0x4000,ABSOLUTE=0x8000;
   int size=Marshal.SizeOf(typeof(INPUT));
   // The pointer alone first: it must be on the button before anything is pressed.
   if(SendInput(1,new INPUT[]{Mouse(MOVE|ABSOLUTE|VIRTUALDESK,dx,dy)},size)!=1)return "Windows refused to move the pointer (error "+Marshal.GetLastWin32Error()+")";
   if(!PointerAt(x,y))return "the pointer did not stay on the button (someone may be moving the mouse)";
   uint sent=SendInput(3,new INPUT[]{Mouse(MOVE|ABSOLUTE|VIRTUALDESK,dx,dy),Mouse(DOWN,0,0),Mouse(UP,0,0)},size);
   if(sent!=3)return "Windows took only "+sent+" of the 3 pointer events (error "+Marshal.GetLastWin32Error()+")";
   return "";
  }finally{ if(restore)SetThreadDpiAwarenessContext(previous); }
 }
}
'@}

$product='Tlachihuani.SetupAcceptance'
if(!$Work){$Work=Join-Path $root ('artifacts\verification\setup-transactions-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))}
$photos=Join-Path $Work 'photos'
[void][IO.Directory]::CreateDirectory($photos)
$Report=Join-Path $Work 'report.txt'
$env:TLACHIHUANI_USER_DIR=Join-Path $Work 'wizard-log'     # the wizards' own log for this run only
$program=Join-Path $env:ProgramFiles "XAIHT\$product"
$vendor=Join-Path $env:ProgramFiles 'XAIHT'
$common=Join-Path $env:ProgramData 'XAIHT'
$services=@($product,"$product.Jobs","$product.RemoteController")
$script:failures=0; $script:shot=0; $script:win=$null; $script:hwnd=[IntPtr]::Zero

function Say($s){ Write-Host $s; [IO.File]::AppendAllText($Report,$s+[Environment]::NewLine) }
function Pass($s){ Say "PASS  $s" }
function Fail($s){ $script:failures++; Say "FAIL  $s" }
function Check($ok,$s){ if($ok){Pass $s}else{Fail $s} }
function Photo($label){
  # Whole desktop, every screen, by Tlamatini's Shoter agent (tests\integration\rc_shoter_photo.py).
  $ErrorActionPreference='Continue'
  $script:shot++
  $name=('{0:D2}-{1}.png' -f $script:shot,($label -replace '[^A-Za-z0-9]+','-'))
  $out=(& python -B (Join-Path $root 'tests\integration\rc_shoter_photo.py') $photos $name 2>$null | Out-String).Trim()
  if($out -match '"ok": true'){ Say "photo $name" }else{ Fail "Shoter photo $name ($out)" }
}
function Wait-For($description,[scriptblock]$predicate,[int]$seconds=35){
  $end=(Get-Date).AddSeconds($seconds)
  do{ $value=& $predicate; if($value){return $value}; Start-Sleep -Milliseconds 150 }while((Get-Date) -lt $end)
  throw "Timed out after $seconds seconds waiting for $description"
}

# --- the PC's state -----------------------------------------------------------------
function Registered(){ return [bool](@(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -eq $product }).Count) }
function Identities(){ return (@(Get-ChildItem -LiteralPath $common -Directory -ErrorAction SilentlyContinue | Where-Object { $services -contains $_.Name } | ForEach-Object { $_.Name } | Sort-Object) -join ',') }
function ServiceCount(){ return @($services | Where-Object { Test-Path "HKLM:\SYSTEM\CurrentControlSet\Services\$_" }).Count }
function Journals(){ return @(Get-ChildItem -LiteralPath $common -Filter ".setup-$product-*.journal" -Force -ErrorAction SilentlyContinue).Count }
function Expect-Installed($label){
  Check (Registered) "${label}: Windows lists $product as installed"
  Check (Test-Path -LiteralPath (Join-Path $program 'Service\Tlachihuani.Service.exe')) "${label}: program files present"
  Check ((ServiceCount) -eq 3) "${label}: three services registered"
  Check (Test-Path "HKLM:\SOFTWARE\XAIHT\$product") "${label}: discovery values present"
  Check ((Journals) -eq 0) "${label}: no identity journal left open"
}
function Expect-Clean($label,$identities){
  Check (!(Registered)) "${label}: Windows does not list $product"
  Check (!(Test-Path -LiteralPath $program)) "${label}: no program folder"
  Check ((ServiceCount) -eq 0) "${label}: no services registered"
  Check (!(Test-Path "HKLM:\SOFTWARE\XAIHT\$product")) "${label}: no discovery values"
  Check ((Journals) -eq 0) "${label}: no identity journal left open"
  if($null -ne $identities){ Check ((Identities) -eq $identities) "${label}: identity folders exactly as before ($identities)" }
}

# --- the window -------------------------------------------------------------------------
function Attach($p){
  $hw=Wait-For 'setup window' { $p.Refresh(); if($p.MainWindowHandle -ne [IntPtr]::Zero){ $p.MainWindowHandle } } 30
  $script:hwnd=$hw
  $script:win=[Windows.Automation.AutomationElement]::FromHandle($hw)
}
function Start-Wizard($name,[string[]]$arguments){
  $image=Join-Path $Bundle "$name.exe"
  if($arguments){ $p=Start-Process -FilePath $image -ArgumentList $arguments -PassThru }else{ $p=Start-Process -FilePath $image -PassThru }
  $null=$p.Handle
  Attach $p
  return $p
}
function Texts(){
  # WinForms labels and buttons reach UI Automation as panes: read every element's name.
  if(!$script:win){ return @() }
  try{
    return @($script:win.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ })
  }catch{ return @() }
}
function Has-Text($pattern){ foreach($t in (Texts)){ if($t -like $pattern){ return $true } }; return $false }
if(!('TlachihuaniSetupProgressReader' -as [type])){Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;using System.Text;
public static class TlachihuaniSetupProgressReader {
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,EnumProc proc,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 // The percentage a window's progress bar shows, read from the progress bar control, or -1.
 public static int Percent(IntPtr top){
  int result=-1;
  EnumChildWindows(top,delegate(IntPtr h,IntPtr l){
   var name=new StringBuilder(256);
   GetClassName(h,name,name.Capacity);
   if(name.ToString().IndexOf("msctls_progress32",StringComparison.OrdinalIgnoreCase)<0)return true;
   int pos=(int)SendMessage(h,0x0408,IntPtr.Zero,IntPtr.Zero);       // PBM_GETPOS
   int high=(int)SendMessage(h,0x0407,IntPtr.Zero,IntPtr.Zero);      // PBM_GETRANGE, high limit
   int low=(int)SendMessage(h,0x0407,new IntPtr(1),IntPtr.Zero);     // PBM_GETRANGE, low limit
   result=high>low?(int)Math.Round(100.0*(pos-low)/(high-low)):-1;
   return false;
  },IntPtr.Zero);
  return result;
 }
}
'@}
function Bar-Percent(){
  # What the window's progress bar shows. UI Automation does not give this bar's value,
  # so it is read from the Windows progress bar control itself; -1 when there is none.
  if($script:hwnd -eq [IntPtr]::Zero){ return -1 }
  try{ return [TlachihuaniSetupProgressReader]::Percent($script:hwnd) }catch{ return -1 }
}
function Find-In($element,$name){
  $c=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name)
  return $element.FindFirst([Windows.Automation.TreeScope]::Descendants,$c)
}
function Find-Window($title){
  $c=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$title)
  return [Windows.Automation.AutomationElement]::RootElement.FindFirst([Windows.Automation.TreeScope]::Children,$c)
}
function Reacted($b,$top,$name){
  # The window took the click when the button no longer offers the same thing: the window
  # closed or went disabled (a question opened over it), or the button changed its text or state.
  try{
    if(![TlachihuaniSetupTransactionInput]::IsWindow($top) -or ![TlachihuaniSetupTransactionInput]::IsWindowVisible($top) -or ![TlachihuaniSetupTransactionInput]::IsWindowEnabled($top)){ return $true }
    $c=$b.Current
    return ($c.Name -ne $name -or !$c.IsEnabled -or $c.IsOffscreen)
  }catch{ return $true }
}
function Press($element,$hw,$name,[int]$seconds=60){
  $b=Wait-For "the $name button" { $e=Find-In $element $name; if($e -and $e.Current.IsEnabled -and !$e.Current.IsOffscreen){ $e } } $seconds
  $button=[IntPtr]$b.Current.NativeWindowHandle
  $top=if($button -ne [IntPtr]::Zero){ [TlachihuaniSetupTransactionInput]::Root($button) }else{ $hw }
  # One click at most. It is retried only while it cannot be sent (another window in front of
  # the button, the pointer moving); clicking again after the window reacted could press what
  # that button became (Review turns into Install, Install into Abort).
  $end=(Get-Date).AddSeconds(30); $why=''
  do{
    [TlachihuaniSetupTransactionInput]::keybd_event(18,0,0,[UIntPtr]::Zero); [TlachihuaniSetupTransactionInput]::keybd_event(18,0,2,[UIntPtr]::Zero)
    [void][TlachihuaniSetupTransactionInput]::SetForegroundWindow($top)
    Start-Sleep -Milliseconds 200
    $x=0; $y=0
    if($button -eq [IntPtr]::Zero){ $r=$b.Current.BoundingRectangle; $x=[int]($r.Left+$r.Width/2); $y=[int]($r.Top+$r.Height/2) }
    $why=[TlachihuaniSetupTransactionInput]::ClickAt($top,$button,$x,$y)
    if(!$why){
      [void](Wait-For "the setup window to react to the $name button" { Reacted $b $top $name } 15)
      Start-Sleep -Milliseconds 300
      return
    }
    Start-Sleep -Milliseconds 500
  }while((Get-Date) -lt $end)
  throw "Could not click the $name button within 30 seconds, because $why"
}
function Click($name,[int]$seconds=60){ Press $script:win $script:hwnd $name $seconds }
function Find-Dialog($title){
  # UI Automation lists a window's message box as that window's child.
  $c=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$title)
  $found=$null
  if($script:win){ try{ $found=$script:win.FindFirst([Windows.Automation.TreeScope]::Children,$c) }catch{ $found=$null } }
  if(!$found){ $found=Find-Window $title }
  return $found
}
function Confirm-Abort(){
  $box=Wait-For 'Abort confirmation' { Find-Dialog "Abort $product setup" } 15
  Photo 'abort confirmation'
  Press $box ([IntPtr]$box.Current.NativeWindowHandle) 'Yes' 10
}
function Finish-Unattended($p,$label,[int]$seconds){
  [void](Wait-For "$label result" { Find-In $script:win 'Finish' } $seconds)
  Start-Sleep -Milliseconds 600
  $script:lastTexts=Texts
  Photo "$label result"
  if(!$p.WaitForExit(60000)){ throw "$label did not close after showing its result" }
  Say ("$label exited with "+$p.ExitCode+": "+(($script:lastTexts | Where-Object { $_.Length -lt 90 }) -join ' | '))
  if($script:lastTexts -contains 'Administrator permission was not given'){
    throw 'Nobody answered Yes to the Windows permission prompt, so this case could not run (the wizard reported it correctly; nothing was changed).'
  }
  return $p.ExitCode
}
function Run-Unattended($name,[string[]]$more,[int]$seconds=300){
  $p=Start-Wizard $name (@('--unattended','--hold','8')+$more)
  return Finish-Unattended $p "$name unattended" $seconds
}
function Shown($text){ return ($script:lastTexts -contains $text) }
function Ensure-Removed(){
  if(Registered){
    Say "$product is installed (an earlier run): removing it first"
    $c=Run-Unattended 'Uninstaller' @()
    if($c -ne 0 -and $c -ne 3010){ throw "Could not remove the earlier QA installation (exit $c)" }
  }
  if(Test-Path -LiteralPath $program){ throw "The QA program folder exists without a registered product ($program). Inspect it before testing." }
}
function Ensure-Installed(){
  if(!(Registered)){
    $c=Run-Unattended 'Installer' @()
    if($c -ne 0){ throw "Could not install the QA package for this case (exit $c)" }
  }
}
function Helper(){ return @(Get-CimInstance Win32_Process -Filter "Name='Installer.exe' OR Name='Uninstaller.exe'" | Where-Object { $_.CommandLine -like '*--apply*' }) }

# The Windows Installer steps the last installation or removal really applied, in order,
# from the setup log (the helper writes "Windows Installer applies: <step>").
function Applied-Steps($marker){
  foreach($log in @((Join-Path $env:TLACHIHUANI_USER_DIR 'Tlachihuani.log'),(Join-Path $env:LOCALAPPDATA 'XAIHT\Tlachihuani\Tlachihuani.log'))){
    if(!(Test-Path -LiteralPath $log)){ continue }
    $lines=@(Get-Content -LiteralPath $log)
    $start=-1
    for($i=$lines.Count-1;$i -ge 0;$i--){ if($lines[$i] -like "*Windows Installer: $marker *"){ $start=$i; break } }
    if($start -lt 0){ continue }
    $steps=@()
    for($i=$start;$i -lt $lines.Count;$i++){
      if($lines[$i] -match 'Windows Installer applies: (\w+)' -and $steps -notcontains $Matches[1]){ $steps+=$Matches[1] }
      if($lines[$i] -like '*Windows Installer finished with*'){ break }
    }
    return $steps
  }
  return @()
}
function After-Step($steps,$anchor,$fallback){
  $i=[Array]::IndexOf([string[]]$steps,$anchor)
  if($i -ge 0){ foreach($s in $steps[($i+1)..($steps.Count-1)]){ if($s -and $s -ne 'ForgetIdentity' -and $s -ne 'UndoIdentity' -and $s -ne $anchor){ return $s } } }
  return $fallback
}
function Close-Leftover-Windows(){
  # The window first: its administrator helper then undoes everything and ends by itself.
  foreach($w in @(Get-CimInstance Win32_Process -Filter "Name='Installer.exe' OR Name='Uninstaller.exe'")){
    if($w.CommandLine -notlike '*--apply*' -and ($w.ExecutablePath -like "$Bundle*" -or $w.ExecutablePath -like "$env:TEMP*")){
      Say "closing a leftover setup window (PID $($w.ProcessId))"
      Stop-Process -Id $w.ProcessId -Force -ErrorAction SilentlyContinue
    }
  }
  $deadline=(Get-Date).AddMinutes(4)
  while(@(Helper).Count -and (Get-Date) -lt $deadline){ Start-Sleep -Seconds 1 }
  foreach($h in @(Helper)){ Say "ending a leftover administrator helper (PID $($h.ProcessId))"; Stop-Process -Id $h.ProcessId -Force -ErrorAction SilentlyContinue }
}
# QA identity folders that this test campaign created (installations keep them by design,
# also after a removal) are removed again, so a case starts from the state found at the start.
function Reset-NewIdentities(){
  $start=@($script:baseline -split ',' | Where-Object { $_ })
  foreach($name in $services){
    $path=Join-Path $common $name
    if(($start -notcontains $name) -and (Test-Path -LiteralPath $path)){
      if(Registered){ throw "Cannot reset the QA identity $name while $product is installed" }
      Remove-Item -LiteralPath $path -Recurse -Force
      Say "removed the QA identity folder created by this test campaign: $path"
    }
  }
}

# --- the cases ----------------------------------------------------------------------------
function Case-Install(){
  Ensure-Removed
  $c=Run-Unattended 'Installer' @()
  Check ($c -eq 0) "install: exit code 0 (got $c)"
  Check (Shown 'Installation complete') 'install: the result says Installation complete'
  Expect-Installed 'install'
}
function Case-Remove(){
  Ensure-Installed
  $c=Run-Unattended 'Uninstaller' @()
  Check ($c -eq 0) "remove: exit code 0 (got $c)"
  Check (Shown 'Removal complete') 'remove: the result says Removal complete'
  Expect-Clean 'remove' $null
}
function Install-Pause(){
  if($InstallPause){ return $InstallPause }
  $steps=Applied-Steps 'installing'
  $pick=After-Step $steps 'CreateIdentity' 'PublishProduct'
  Say ("installation steps seen: "+($steps -join ', ')+" -> pausing at $pick")
  return $pick
}
function Remove-Pause(){
  if($RemovePause){ return $RemovePause }
  $steps=Applied-Steps 'removing'
  $pick=After-Step $steps 'RemoveFiles' 'RemoveFiles'
  Say ("removal steps seen: "+($steps -join ', ')+" -> pausing at $pick")
  return $pick
}
function Case-AbortInstall(){
  Ensure-Removed
  Reset-NewIdentities
  $before=Identities
  $pause=Install-Pause
  $p=Start-Wizard 'Installer' @('--pause-at',$pause)
  Click 'Review'; Click 'Install'
  [void](Wait-For "the pause at $pause" { Has-Text '*paused here for a test*' } 180)
  Photo 'installation paused in the middle'
  # Paused after the files, services and identities: the bar must show it, not restart at the beginning.
  $bar=Bar-Percent
  Check ($bar -ge 80) "mid-installation: the progress bar shows how far Windows Installer really is ($bar%)"
  Check (Test-Path -LiteralPath (Join-Path $program 'Service\Tlachihuani.Service.exe')) 'mid-installation: program files were really copied'
  Check ((ServiceCount) -eq 3) 'mid-installation: the services were really registered'
  Say ('mid-installation identity folders: '+(Identities)+' (before: '+$before+')')
  Click 'Abort'
  Confirm-Abort
  [void](Wait-For 'the undone result' { Has-Text 'Setup was stopped, and everything was undone' } 300)
  $script:lastTexts=Texts
  Photo 'installation aborted and undone'
  Click 'Finish'
  Check ($p.WaitForExit(20000) -and $p.ExitCode -eq 3) "abort-install: exit code 3 (got $($p.ExitCode))"
  Expect-Clean 'abort-install' $before
}
function Case-AbortRemove(){
  Ensure-Installed
  $before=Identities
  $pause=Remove-Pause
  $p=Start-Wizard 'Uninstaller' @('--pause-at',$pause)
  Click 'Review'; Click 'Uninstall'
  [void](Wait-For "the pause at $pause" { Has-Text '*paused here for a test*' } 180)
  Photo 'removal paused in the middle'
  $bar=Bar-Percent
  Check ($bar -ge 80) "mid-removal: the progress bar shows how far Windows Installer really is ($bar%)"
  Say ('mid-removal: services registered '+(ServiceCount)+', service program present '+(Test-Path -LiteralPath (Join-Path $program 'Service\Tlachihuani.Service.exe')))
  Click 'Abort'
  Confirm-Abort
  [void](Wait-For 'the put-back result' { Has-Text 'Removal was stopped, and everything was put back' } 300)
  Photo 'removal aborted and put back'
  Click 'Finish'
  Check ($p.WaitForExit(20000) -and $p.ExitCode -eq 3) "abort-remove: exit code 3 (got $($p.ExitCode))"
  Expect-Installed 'abort-remove'
  Check ((Identities) -eq $before) "abort-remove: identity folders unchanged ($before)"
}
function Case-Crash(){
  Ensure-Removed
  Reset-NewIdentities
  $before=Identities
  $pause=Install-Pause
  $p=Start-Wizard 'Installer' @('--unattended','--hold','8','--pause-at',$pause)
  [void](Wait-For "the pause at $pause" { Has-Text '*paused here for a test*' } 180)
  Photo 'paused before the helper is ended'
  $helper=@(Helper)
  Check ($helper.Count -eq 1) "crash: exactly one administrator helper is running (found $($helper.Count))"
  # End that one process, never its tree: the test console must survive.
  Stop-Process -Id $helper[0].ProcessId -Force
  Say "ended the administrator helper (PID $($helper[0].ProcessId)) in the middle of the transaction"
  $c=Finish-Unattended $p 'after the helper was ended' 900
  if(Registered){
    Check ($c -eq 0 -and (Shown 'Setup stopped unexpectedly, but the installation was completed')) "crash: Windows had finished; reported as completed (exit $c)"
    Expect-Installed 'crash'
  }else{
    Check ($c -eq 2 -and (Shown 'Setup stopped unexpectedly, and nothing was left half-done')) "crash: Windows undid it; reported as undone (exit $c)"
    Expect-Clean 'crash' $before
  }
}
function Case-Busy(){
  Ensure-Removed
  Reset-NewIdentities
  $before=Identities
  # A real installation holds Windows Installer: the first wizard waits at its first step
  # inside the transaction, before any program file exists. A second wizard then starts.
  $first=Start-Wizard 'Installer' @('--pause-at','InspectInstall')
  $firstWin=$script:win; $firstHwnd=$script:hwnd
  Click 'Review'; Click 'Install'
  [void](Wait-For 'the first installation to pause inside its transaction' { Has-Text '*paused here for a test*' } 180)
  Photo 'first installation holding Windows Installer'
  $second=Start-Wizard 'Installer' @('--unattended','--hold','8')
  $c=Finish-Unattended $second 'second installation' 240
  Check ($c -eq 1 -and (Shown 'Windows is busy with another installation')) "busy: the second installation says Windows is busy, nothing changed (exit $c)"
  $script:win=$firstWin; $script:hwnd=$firstHwnd
  Click 'Abort'
  Confirm-Abort
  [void](Wait-For 'the first installation undone' { Has-Text 'Setup was stopped, and everything was undone' } 300)
  Photo 'first installation aborted and undone'
  Click 'Finish'
  Check ($first.WaitForExit(20000) -and $first.ExitCode -eq 3) "busy: the first installation was aborted (exit $($first.ExitCode))"
  Expect-Clean 'busy' $before
}
function Case-WindowClosed(){
  Ensure-Removed
  Reset-NewIdentities
  $before=Identities
  $pause=Install-Pause
  $p=Start-Wizard 'Installer' @('--pause-at',$pause)
  Click 'Review'; Click 'Install'
  [void](Wait-For "the pause at $pause" { Has-Text '*paused here for a test*' } 180)
  Photo 'installation paused before its window is closed'
  Say ('mid-installation identity folders: '+(Identities)+' (before: '+$before+')')
  $helper=@(Helper)
  Check ($helper.Count -eq 1) "window-closed: one administrator helper is running (found $($helper.Count))"
  # The window only, as if it crashed: its helper must notice and undo everything.
  Stop-Process -Id $p.Id -Force
  Say "ended the setup window (PID $($p.Id)) in the middle of the transaction"
  if($helper.Count){
    $h=Get-Process -Id $helper[0].ProcessId -ErrorAction SilentlyContinue
    Check (($null -eq $h) -or $h.WaitForExit(240000)) 'window-closed: the administrator helper undid the transaction and ended by itself'
  }
  Photo 'after the window was closed'
  Expect-Clean 'window-closed' $before
}
function Case-Refused(){
  Ensure-Removed
  $before=Identities
  $hadVendor=Test-Path -LiteralPath $vendor
  [void][IO.Directory]::CreateDirectory($program)
  Say "created an unmanaged program folder: $program"
  try{
    $c=Run-Unattended 'Installer' @() 120
    Check ($c -eq 1) "refused: exit code 1 (got $c)"
    Check (Shown 'Setup cannot continue yet') 'refused: the result says Setup cannot continue yet'
  }finally{
    Remove-Item -LiteralPath $program -Force
    if(!$hadVendor -and (Test-Path -LiteralPath $vendor) -and !(Get-ChildItem -LiteralPath $vendor -Force)){ Remove-Item -LiteralPath $vendor -Force }
  }
  Expect-Clean 'refused' $before
}
function Case-Relocated(){
  Ensure-Installed
  $installed=Join-Path $program 'Uninstaller.exe'
  $first=Start-Process -FilePath $installed -PassThru; $null=$first.Handle
  Check ($first.WaitForExit(30000) -and $first.ExitCode -eq 0) 'relocated: the installed uninstaller handed over to a temporary copy'
  $copy=Wait-For 'the temporary uninstaller copy' { @(Get-CimInstance Win32_Process -Filter "Name='Uninstaller.exe'" | Where-Object { $_.CommandLine -like '*--relocated*' })[0] } 30
  $tempDir=Split-Path $copy.ExecutablePath
  Say "temporary copy: $($copy.ExecutablePath)"
  Check ($tempDir -notlike "$program*") 'relocated: the copy runs outside the installed folder'
  $p=Get-Process -Id $copy.ProcessId; $null=$p.Handle
  Attach $p
  Photo 'temporary uninstaller copy'
  Click 'Review'; Click 'Uninstall'
  [void](Wait-For 'Removal complete' { Has-Text 'Removal complete' } 300)
  $script:lastTexts=Texts
  Photo 'removed without a restart'
  Check (!(Has-Text '*Restart Windows*')) 'relocated: no restart needed'
  Click 'Finish'
  Check ($p.WaitForExit(20000) -and $p.ExitCode -eq 0) "relocated: exit code 0 (got $($p.ExitCode))"
  [void](Wait-For 'the temporary copy to remove itself' { !(Test-Path -LiteralPath $tempDir) } 90)
  Pass 'relocated: the temporary copy removed itself'
  Expect-Clean 'relocated' $null
}
function Case-Cycles(){
  Ensure-Removed
  for($i=1;$i -le 2;$i++){
    $c=Run-Unattended 'Installer' @(); Check ($c -eq 0) "cycle ${i}: installed (exit $c)"; Expect-Installed "cycle $i"
    $c=Run-Unattended 'Uninstaller' @(); Check ($c -eq 0) "cycle ${i}: removed (exit $c)"; Expect-Clean "cycle $i" $null
  }
}

$caseTable=[ordered]@{ 'install'={Case-Install}; 'remove'={Case-Remove}; 'abort-install'={Case-AbortInstall}; 'abort-remove'={Case-AbortRemove};
  'window-closed'={Case-WindowClosed}; 'crash'={Case-Crash}; 'busy'={Case-Busy}; 'refused'={Case-Refused}; 'relocated'={Case-Relocated}; 'cycles'={Case-Cycles} }
try{
  $elevated=([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
  $plainOnly=@($Cases | Where-Object { $_ -ne 'install' -and $_ -ne 'remove' }).Count -eq 0
  if(!$elevated -and !($Unelevated -and $plainOnly)){
    throw 'Run this from an elevated, visible PowerShell console (or -Unelevated with only the install and remove cases, approving each Windows permission prompt).'
  }
  if(!$elevated){ Say 'Not elevated: every wizard asks Windows for administrator permission, exactly as for a person.' }
  foreach($n in 'Installer','Uninstaller'){
    if([Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $Bundle "$n.exe")).ProductName -ne $product){ throw "Refusing: $n.exe is not the isolated QA package." }
  }
  Say "Setup transaction checks: $Bundle"
  Say "Results: $Work   Wizard log: $env:TLACHIHUANI_USER_DIR\Tlachihuani.log   Windows Installer logs: $env:SystemRoot\Logs\$product-*.log"
  Say ('identity folders at the start: '+(Identities))
  $script:baseline=if($BaselineIdentities){ $BaselineIdentities }else{ Identities }
  Say ('identity folders that existed before this test campaign: '+$script:baseline)
  foreach($case in $Cases){
    if(!$caseTable.Contains($case)){ Fail "unknown case $case"; continue }
    Say ''; Say "=== $case ==="
    try{ & $caseTable[$case] }
    catch{
      Fail "$case stopped: $($_.Exception.Message)"
      Photo "$case stopped"
      Close-Leftover-Windows
    }
  }
}catch{
  $script:failures++
  Say "STOPPED before the checks could finish: $($_.Exception.Message)"
}finally{
  Say ''
  try{ if($script:baseline -ne $null -and !(Registered)){ Reset-NewIdentities } }catch{ Say "could not restore the identity folders: $($_.Exception.Message)" }
  Say ("identity folders at the end: "+(Identities))
  if($script:failures){ Say "RESULT: $($script:failures) check(s) FAILED" }else{ Say 'RESULT: every check passed' }
}
if($script:failures){ exit 1 }
