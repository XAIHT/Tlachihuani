@echo off
setlocal
rem Persistent preview settings are isolated from the installed Tlachihuani.
set "TLACHIHUANI_USER_DIR=%~dp0data"
if not exist "%~dp0HandGI\Tlachihuani.HandGI.exe" (
  echo Extract the entire ZIP before opening this launcher.
  pause
  exit /b 1
)
start "" /d "%~dp0HandGI" "%~dp0HandGI\Tlachihuani.HandGI.exe" --preview --camera-off --show signs
exit /b 0
