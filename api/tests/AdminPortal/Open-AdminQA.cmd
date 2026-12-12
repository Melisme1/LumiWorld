@echo off
cd /d "%~dp0"
title LumiWorld - Admin QA
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Preview.ps1"
if errorlevel 1 pause

