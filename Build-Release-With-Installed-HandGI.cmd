@echo off
setlocal EnableExtensions DisableDelayedExpansion
call "%~dp0Build-Release.cmd" -CaptureInstalledHandGI %*
set "buildResult=%ERRORLEVEL%"

rem Keep the result visible when Explorer opened a temporary cmd /c window.
rem A caller using PowerShell, an existing prompt, or CI receives the result immediately.
if defined CI goto finish
powershell.exe -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference = 'Stop'; try {" ^
  "  if ([Console]::IsInputRedirected) { exit 1 };" ^
  "  $self = Get-CimInstance Win32_Process -Filter ('ProcessId=' + $PID);" ^
  "  $shell = Get-CimInstance Win32_Process -Filter ('ProcessId=' + $self.ParentProcessId);" ^
  "  if ($shell.Name -ine 'cmd.exe' -or $shell.CommandLine -notmatch '\s/c(?:\s|\x22|$)') { exit 1 };" ^
  "  $parent = Get-CimInstance Win32_Process -Filter ('ProcessId=' + $shell.ParentProcessId);" ^
  "  if ($parent.Name -ieq 'explorer.exe') { exit 0 };" ^
  "} catch { exit 1 }; exit 1"
if not errorlevel 1 pause

:finish
exit /b %buildResult%
