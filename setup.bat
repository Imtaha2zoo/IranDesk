@echo off
setlocal EnableExtensions
title IranDesk Setup
cd /d "%~dp0"

echo ====================================================
echo   IranDesk Setup  (v0.3.0)
echo   Installs IranDesk like a normal Windows program:
echo   build EXE -^> install folder -^> Start Menu and Desktop shortcuts
echo ====================================================
echo.

rem ---------------------------------------------------
rem  1) Check .NET SDK
rem ---------------------------------------------------
where dotnet >nul 2>nul
if errorlevel 1 goto NoDotNet
for /f "usebackq delims=" %%i in (`dotnet --version`) do set "DOTNET_VERSION=%%i"
echo [OK] .NET SDK found: %DOTNET_VERSION%
echo.

rem ---------------------------------------------------
rem  2) Ask for the install folder
rem ---------------------------------------------------
set "DEFAULT_INSTALL=%LOCALAPPDATA%\Programs\IranDesk"
echo Where do you want to install IranDesk?
echo Press Enter to accept the default folder:
echo   %DEFAULT_INSTALL%
echo.
set "INSTALLDIR="
set /p "INSTALLDIR=Install folder: "
if "%INSTALLDIR%"=="" set "INSTALLDIR=%DEFAULT_INSTALL%"
echo.
echo Install folder: %INSTALLDIR%
echo.

rem ---------------------------------------------------
rem  3) Publish a self-contained single-file EXE
rem ---------------------------------------------------
echo [1/4] Building the EXE (self-contained, single file)...
echo       This can take several minutes. Please wait.
echo.
dotnet publish "src\IranDesk.UI\IranDesk.UI.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o "%TEMP%\IranDeskPublish"
if errorlevel 1 goto PublishFailed

rem ---------------------------------------------------
rem  4) Copy files to the install folder
rem ---------------------------------------------------
echo.
echo [2/4] Copying files to:  %INSTALLDIR%
if not exist "%INSTALLDIR%" mkdir "%INSTALLDIR%"
xcopy "%TEMP%\IranDeskPublish\*" "%INSTALLDIR%\" /e /y /i >nul
if errorlevel 4 goto CopyFailed
echo [OK] Files copied.

rem ---------------------------------------------------
rem  5) Create shortcuts (Start Menu + Desktop)
rem ---------------------------------------------------
echo.
echo [3/4] Creating shortcuts...
powershell -NoProfile -Command "$w = New-Object -ComObject WScript.Shell; $sm = [Environment]::GetFolderPath('Programs'); $s1 = $w.CreateShortcut((Join-Path $sm 'IranDesk.lnk')); $s1.TargetPath = (Join-Path '%INSTALLDIR%' 'IranDesk.exe'); $s1.WorkingDirectory = '%INSTALLDIR%'; $s1.Description = 'IranDesk - Soroush Plus Client'; $s1.Save(); $dk = [Environment]::GetFolderPath('Desktop'); $s2 = $w.CreateShortcut((Join-Path $dk 'IranDesk.lnk')); $s2.TargetPath = (Join-Path '%INSTALLDIR%' 'IranDesk.exe'); $s2.WorkingDirectory = '%INSTALLDIR%'; $s2.Description = 'IranDesk - Soroush Plus Client'; $s2.Save()"
if errorlevel 1 goto ShortcutFailed
echo [OK] Start Menu and Desktop shortcuts created.

rem ---------------------------------------------------
rem  6) Create the uninstaller in the Start Menu
rem ---------------------------------------------------
set "UNINSTALLER=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Uninstall IranDesk.bat"
> "%UNINSTALLER%" echo @echo off
>> "%UNINSTALLER%" echo title IranDesk Uninstaller
>> "%UNINSTALLER%" echo echo This will remove IranDesk, its files and its shortcuts.
>> "%UNINSTALLER%" echo pause
>> "%UNINSTALLER%" echo powershell -NoProfile -Command "$w = New-Object -ComObject WScript.Shell; $sm = [Environment]::GetFolderPath('Programs'); $f1 = Join-Path $sm 'IranDesk.lnk'; if (Test-Path -LiteralPath $f1) { Remove-Item -LiteralPath $f1 -Force }; $dk = [Environment]::GetFolderPath('Desktop'); $f2 = Join-Path $dk 'IranDesk.lnk'; if (Test-Path -LiteralPath $f2) { Remove-Item -LiteralPath $f2 -Force }; Start-Sleep -Milliseconds 400; Remove-Item -LiteralPath '%INSTALLDIR%' -Recurse -Force -ErrorAction SilentlyContinue; $me = $MyInvocation.MyCommand.Path; if (Test-Path -LiteralPath $me) { Remove-Item -LiteralPath $me -Force }; if (Test-Path -LiteralPath '%INSTALLDIR%') { Write-Host 'Some files could not be removed. Close IranDesk and run again.' } else { Write-Host 'IranDesk was removed successfully.' }"
echo [OK] Uninstaller created in the Start Menu.

rem ---------------------------------------------------
rem  7) Optional: run now
rem ---------------------------------------------------
echo.
echo [4/4] Done.
echo.
choice /c yn /n /m "Run IranDesk now? [Y/N]: "
if errorlevel 2 goto SkipRun
start "" "%INSTALLDIR%\IranDesk.exe"

:SkipRun
echo.
echo ====================================================
echo   Installation finished.
echo.
echo   Program folder :  %INSTALLDIR%
echo   Start Menu     :  IranDesk
echo   Desktop        :  IranDesk
echo   Uninstaller    :  Start Menu -^> "Uninstall IranDesk"
echo.
echo   Note: your login session is encrypted with Windows DPAPI

cho   and stored per-user in  %LOCALAPPDATA%\IranDesk
echo ====================================================
echo.
pause
endlocal
exit /b 0

:NoDotNet
echo [ERROR] The .NET SDK was not found on this computer.
echo.
echo IranDesk needs the .NET 10 SDK to build the installer output.
echo   Option A)  winget install Microsoft.DotNet.SDK.10

cho   Option B)  Download from:  https://dotnet.microsoft.com/download/dotnet/10.0
echo.
pause
exit /b 1

:PublishFailed
echo.
echo [ERROR] Building the EXE failed. Read the messages above.
echo - Connect to the internet for the first NuGet restore and try again.
echo.
pause
exit /b 1

:CopyFailed
echo.
echo [ERROR] Copying files failed.
echo - Choose a folder where you have write permission (like the default), or

cho - Right-click setup.bat and choose "Run as administrator".
echo.
pause
exit /b 1

:ShortcutFailed
echo.
echo [ERROR] Creating shortcuts failed. The app itself is installed at:
echo   %INSTALLDIR%\IranDesk.exe
echo.
pause
exit /b 1
