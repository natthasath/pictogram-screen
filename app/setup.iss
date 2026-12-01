; Inno Setup script for dist\PictogramScreen-Setup.exe. build.ps1 compiles it and passes AppVersion.
; Installs per user (no admin prompt) into %LOCALAPPDATA%\Programs\Pictogram Screen.
; Silent install: PictogramScreen-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART

#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif

[Setup]
AppId={{2FF97E10-9A24-4DB7-A316-D11F2CC7C1BE}
AppName=Pictogram Screen
AppVersion={#AppVersion}
AppVerName=Pictogram Screen {#AppVersion}
AppPublisher=Natthasath Saksupanara
AppPublisherURL=https://github.com/natthasath/pictogram-screen
AppSupportURL=https://github.com/natthasath/pictogram-screen/issues
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Pictogram Screen
DefaultGroupName=Pictogram Screen
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
SetupIconFile=..\build\obj\app.ico
UninstallDisplayIcon={app}\PictogramScreen.exe
UninstallDisplayName=Pictogram Screen
OutputDir=..\dist
OutputBaseFilename=PictogramScreen-Setup
Compression=lzma2
SolidCompression=yes
; The app runs in the tray, so close it before replacing the exe.
CloseApplications=force
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "th"; MessagesFile: "compiler:Languages\Thai.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\PictogramScreen.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Pictogram Screen"; Filename: "{app}\PictogramScreen.exe"
Name: "{autodesktop}\Pictogram Screen"; Filename: "{app}\PictogramScreen.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\PictogramScreen.exe"; Description: "{cm:LaunchProgram,Pictogram Screen}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im PictogramScreen.exe"; Flags: runhidden; RunOnceId: "StopApp"

[Registry]
; Written by the app's "Start with Windows" setting; removed on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "PictogramScreen"; Flags: uninsdeletevalue

[UninstallDelete]
; Unpacked runtime files and the WebView2 profile. Settings in %APPDATA% are kept.
Type: filesandordirs; Name: "{localappdata}\PictogramScreen"
