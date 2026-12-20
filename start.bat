@echo off
setlocal EnableExtensions
title IranDesk Launcher
cd /d "%~dp0"

echo ====================================================
echo   IranDesk - Soroush Plus Client  (v0.3.0)
echo   Launcher / Build helper - Windows 10 and 11
echo ====================================================
echo.

rem ---------------------------------------------------
rem  1) Check that the .NET SDK is installed
rem ---------------------------------------------------
where dotnet >nul 2>nul
if errorlevel 1 goto NoDotNet

for /f "usebackq delims=" %%i in (`dotnet --version`) do set "DOTNET_VERSION=%%i"
echo [OK] .NET SDK found: %DOTNET_VERSION%
echo.

rem ---------------------------------------------------
rem  2) Build the solution (Release)
rem ---------------------------------------------------
echo Building IranDesk... (the first build may take a few minutes)
dotnet build "IranDesk.sln" -c Release --nologo -v minimal
if errorlevel 1 goto BuildFailed
echo.
echo [OK] Build finished successfully.
echo.

rem ---------------------------------------------------
rem  3) Ask what the user wants to do
rem ---------------------------------------------------
echo ====================================================
echo   What do you want to do?
echo.
echo   [1] Run IranDesk now
echo   [2] Build a standalone EXE  (self-contained single file)
echo   [3] Open the project in VS Code
echo   [4] Exit
echo ====================================================
choice /c 1234 /n /m "Type a number and press Enter: "

if errorlevel 4 goto End
if errorlevel 3 goto OpenVsCode
if errorlevel 2 goto PublishExe

rem --------- [1] Run the app ---------
echo.
echo Starting IranDesk...
start "" "src\IranDesk.UI\bin\Release\net10.0-windows\IranDesk.exe"
echo [DONE] IranDesk is starting. You can close this window.
echo        Logs:  %LOCALAPPDATA%\IranDesk\logs
timeout /t 3 /nobreak >nul
goto End

:PublishExe
echo.
echo Publishing a self-contained single-file EXE (win-x64)...
echo This can take several minutes. Please wait.
echo.
dotnet publish "src\IranDesk.UI\IranDesk.UI.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o "dist\IranDesk-EXE"
if errorlevel 1 goto PublishFailed
echo.
echo [DONE] Standalone EXE created at:  dist\IranDesk-EXE\IranDesk.exe
echo        It runs on any Windows 10/11 PC without installing .NET.
start "" explorer "%~dp0dist\IranDesk-EXE"
echo.
pause
goto End

:OpenVsCode
echo.
where code >nul 2>nul
if errorlevel 1 goto NoVsCode
start "" code "%~dp0"
echo [DONE] VS Code is opening this project.
timeout /t 2 /nobreak >nul
goto End

:NoVsCode
echo [!] VS Code was not found.
echo     Install it with:  winget install Microsoft.VisualStudioCode
echo.
pause
goto End

:NoDotNet
echo [ERROR] The .NET SDK was not found on this computer.
echo.
echo IranDesk needs the .NET 10 SDK to build and run.
echo Install it with one of these options:
echo.
echo   Option A)  winget install Microsoft.DotNet.SDK.10
echo   Option B)  Download from:  https://dotnet.microsoft.com/download/dotnet/10.0
echo.
echo After installing the SDK, close this window and run start.bat again.
echo.
pause
exit /b 1

:BuildFailed
echo.
echo [ERROR] The build failed. Read the messages above.
echo.
echo - If NuGet restore failed, connect to the internet and run start.bat again.
echo - Make sure the .NET 10 SDK is installed (not only the .NET runtime).
echo - Detailed logs:  %LOCALAPPDATA%\IranDesk\logs
echo.
pause
exit /b 1

:PublishFailed
echo.
echo [ERROR] Publishing failed. Read the messages above.
echo.
pause
exit /b 1

:End
endlocal
exit /b 0
