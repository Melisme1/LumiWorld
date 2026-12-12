@echo off
cd /d "%~dp0"
title LumiWorld - Vercel
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Watch-LumiWorld.ps1" -View Open
if errorlevel 1 echo Could not open log tabs. See server-status.log.
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Start-Player.ps1"
if errorlevel 1 pause
