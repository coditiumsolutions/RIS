@echo off
setlocal
cd /d "%~dp0"
echo Publishing and deploying RIS to the live server...
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0publish-deploy-ris.ps1"
set EXITCODE=%ERRORLEVEL%
if %EXITCODE% neq 0 (
  echo.
  echo Deploy failed with exit code %EXITCODE%.
  pause
  exit /b %EXITCODE%
)
echo.
echo Deploy completed successfully.
pause
exit /b 0
