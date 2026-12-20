; ============================================================
;  IranDesk - Inno Setup script (optional: build a real setup.exe)
;
;  How to use:
;    1) Run start.bat and choose option [2] to build the EXE
;       (this creates the folder  dist\IranDesk-EXE )
;    2) Install Inno Setup 6 from:  https://jrsoftware.org/isinfo.php
;    3) Open this file in Inno Setup and press "Compile"
;    4) Result:  installers\Output\IranDesk-Setup.exe
;
;  The produced setup.exe installs IranDesk like a normal program:
;  install folder, Start Menu + Desktop shortcuts, uninstaller.
; ============================================================

#define MyAppName "IranDesk"
#define MyAppVersion "0.3.0"
#define MyAppPublisher "IranDesk Project"
#define MyAppExeName "IranDesk.exe"

[Setup]
AppId={{B7D3C9E2-1F4A-4B8D-9C6E-2A5F8D0B3C7A}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\IranDesk
DefaultGroupName=IranDesk
PrivilegesRequired=lowest
OutputBaseFilename=IranDesk-Setup
OutputDir=Output
Compression=lzma2
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardStyle=modern

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional icons:"

[Files]
Source: "..\dist\IranDesk-EXE\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch IranDesk"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
