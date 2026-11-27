@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Tools\Start-LocalPlaytest.ps1" -JoinRoom %*
if not errorlevel 1 exit /b 0
pause
exit /b 1
