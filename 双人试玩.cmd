@echo off
pwsh -NoProfile -File "%~dp0Tools\Start-LocalPlaytest.ps1" -JoinRoom
if errorlevel 1 pause
