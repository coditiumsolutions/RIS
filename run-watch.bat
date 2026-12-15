@echo off
cd /d "%~dp0"
echo Starting Resident Portal with auto-reload (dotnet watch)...
echo Edit code/views/css — the app rebuilds itself. Press Ctrl+C to stop.
dotnet watch run --launch-profile https
