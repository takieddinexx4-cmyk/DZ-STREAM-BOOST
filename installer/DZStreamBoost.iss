; DZ STREAM BOOST installer (Inno Setup 6)
; Per-user or all-users (admin) install choice, Start menu shortcut, uninstaller.
; Build: ISCC.exe /DSourceDir=<publish-dir> installer\DZStreamBoost.iss
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif
#define AppName "DZ STREAM BOOST"
#define AppVersion "1.0.0-beta.1"
#define AppPublisher "DZ STREAM BOOST contributors"
#define AppExe "DZStreamBoost.exe"

[Setup]
AppId={{7B3E9A41-2C6D-4F58-9E1A-0D25EA11B001}}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\DZ STREAM BOOST
DefaultGroupName=DZ STREAM BOOST
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=DZStreamBoost-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
LicenseFile=..\LICENSE
UninstallDisplayName={#AppName} {#AppVersion}
MinVersion=10.0.17763

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "{#AppExe}"

[Icons]
Name: "{group}\DZ STREAM BOOST"; Filename: "{app}\{#AppExe}"
Name: "{group}\Uninstall DZ STREAM BOOST"; Filename: "{uninstallexe}"
Name: "{autodesktop}\DZ STREAM BOOST"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,DZ STREAM BOOST}"; Flags: nowait postinstall skipifsilent
