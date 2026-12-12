@echo off
cd /d "%~dp0"
echo Stopping website API and player API. Static pages stay online.
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "D:\LumiDB\scripts\share-vercel.ps1" -Stop
if errorlevel 1 (
  echo Review server-status.log. Stop could not be verified.
  pause
  exit /b 1
)
echo Stopped.
