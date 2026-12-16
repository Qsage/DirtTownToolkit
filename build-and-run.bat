@echo off
setlocal
cd /d "%~dp0"
dotnet restore DirtTownToolkit.slnx || exit /b 1
dotnet build DirtTownToolkit.slnx -c Release --no-incremental || exit /b 1
dotnet run --project src/DirtTown.Toolkit.App -c Release --no-build
