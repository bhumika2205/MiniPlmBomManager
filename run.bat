@echo off
title Mini-PLM ^& BOM Manager
echo ====================================================
echo   Starting Mini-PLM ^& BOM Manager (.NET 8 Web API)
echo ====================================================
echo.
set "DOTNET_CMD=dotnet"
where dotnet >nul 2>nul
if errorlevel 1 (
    if exist "C:\Program Files\dotnet\dotnet.exe" (
        set "DOTNET_CMD=C:\Program Files\dotnet\dotnet.exe"
    ) else (
        echo ERROR: .NET 8 SDK not found. Please install .NET 8 SDK.
        pause
        exit /b 1
    )
)
echo   Dashboard: http://localhost:5180
echo   Swagger:   http://localhost:5180/swagger
echo.
echo Press Ctrl+C to stop the server.
echo.
cd /d "%~dp0src\MiniPlm.Api"
start "" "http://localhost:5180"
"%DOTNET_CMD%" run --urls "http://localhost:5180"
pause
