; AudioLanes installer (Inno Setup 6). Built by CI: ISCC /DAppVersion=x.y.z /DSourceDir=<publish dir> installer\AudioLanes.iss
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish\win-x64"
#endif

[Setup]
AppId={{6E0B9B4A-3C2D-4F7E-9A51-8D2C6B1F4A7E}
AppName=AudioLanes
AppVersion={#AppVersion}
AppVerName=AudioLanes {#AppVersion}
AppPublisher=Alberto
AppPublisherURL=https://github.com/z115666/AudioLanes-releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\AudioLanes
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\artifacts
OutputBaseFilename=AudioLanes-Setup-v{#AppVersion}
SetupIconFile=..\src\AudioLanes.App\Assets\AudioLanes.ico
UninstallDisplayIcon={app}\AudioLanes.exe
UninstallDisplayName=AudioLanes
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=force
RestartApplications=no

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\AudioLanes"; Filename: "{app}\AudioLanes.exe"
Name: "{autodesktop}\AudioLanes"; Filename: "{app}\AudioLanes.exe"; Tasks: desktopicon

[Run]
; Launch with the user's normal (non-elevated) rights.
Filename: "{app}\AudioLanes.exe"; Description: "{cm:LaunchProgram,AudioLanes}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallDelete]
Type: filesandordirs; Name: "{app}.previous"
Type: filesandordirs; Name: "{app}.failed"
