; Installer for HolonTerm. packaging/release.sh runs it in a folder that holds app\, LICENSE and holonterm.ico
#define AppName "HolonTerm"
#ifndef AppVersion
  #error Pass the version with /DAppVersion=x.y.z
#endif

[Setup]
; Identifies the app across versions. Never change it
AppId={{BB1C37E2-C942-4DE0-9D16-8E1BF97D9CE1}
AppName={#AppName}
AppVersion={#AppVersion}
; Without this, Windows lists the app as name and version
UninstallDisplayName={#AppName}
AppPublisher=Kenji Nakagaki
AppPublisherURL=https://github.com/nakaken0629/HolonTerm
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
; Installs for the current user, without asking for administrator rights
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Windows 10 1809, the first with the pseudo console
MinVersion=10.0.17763
LicenseFile=LICENSE
SetupIconFile=holonterm.ico
UninstallDisplayIcon={app}\HolonTerm.exe
OutputDir=out
OutputBaseFilename=HolonTerm-{#AppVersion}-windows-x64-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "LICENSE"; DestDir: "{app}"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\HolonTerm.exe"

[Run]
Filename: "{app}\HolonTerm.exe"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
