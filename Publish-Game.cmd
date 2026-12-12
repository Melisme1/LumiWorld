@echo off
setlocal
pushd "%~dp0Tools\LumiLauncher" || exit /b 1
dotnet run --project Release -c Release --no-launch-profile -p:NuGetAudit=false -- game %*
set "code=%errorlevel%"
popd
if "%~1"=="" pause
exit /b %code%
