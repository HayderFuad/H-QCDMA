; H-QCDMA v1.0.0 — Clean, Independent Inno Setup Installer Script
; Developer: Hayder Fuad
; Security Policy: Least privilege (asInvoker), zero Defender exclusions, clean uninstall.

#define MyAppName "H-QCDMA"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Hayder Fuad"
#define MyAppExeName "H-QCDMA.exe"

[Setup]
AppId={{8F4C2A19-3D7B-4E91-9A25-5B6C1D0E7F42}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppCopyright=Copyright © 2026 Hayder Fuad
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=.
OutputBaseFilename=H-QCDMA-Setup
SetupIconFile=..\Source\UI\Assets\hqcdma.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppName}
VersionInfoCopyright=Copyright © 2026 Hayder Fuad
VersionInfoDescription=H-QCDMA Windows x64 Setup
VersionInfoOriginalFileName=H-QCDMA-Setup.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\Build\Release\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
