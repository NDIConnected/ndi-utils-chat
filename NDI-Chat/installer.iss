#define MyAppVersion "1.2.0"

[Setup]
AppId={{8F3C2A1B-9D4E-4F6A-B2C1-NDICHAT120}
AppName=NDI Chat
AppVersion={#MyAppVersion}
AppVerName=NDI Chat {#MyAppVersion}
AppPublisher=MediaNews
DefaultDirName={pf}\NDI\NDI CHAT
DefaultGroupName=NDI Chat
DisableDirPage=no
DisableProgramGroupPage=no
OutputDir=.
OutputBaseFilename=NDI-CHAT-Setup-1.2
SetupIconFile=Resources\ndi-chat.ico
UninstallDisplayIcon={app}\NDI-Chat.exe
LicenseFile=..\LICENSE
InfoBeforeFile=..\INSTALLER-NOTICE.txt
Compression=lzma
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
; Application publish output (run scripts\publish.ps1 or build-installer.ps1 first)
Source: "publish_win_x64\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
; NDI SDK runtime (required; copied into publish_win_x64 by scripts\publish.ps1)
Source: "publish_win_x64\Processing.NDI.Lib.x64.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "Resources\ndi-chat.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\INSTALLER-NOTICE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-LICENSES.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Processing.NDI.Lib.Licenses.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}\Licenses"; DestName: "LICENSE"; Flags: ignoreversion
Source: "..\INSTALLER-NOTICE.txt"; DestDir: "{app}\Licenses"; DestName: "INSTALLER-NOTICE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-LICENSES.txt"; DestDir: "{app}\Licenses"; DestName: "THIRD-PARTY-LICENSES.txt"; Flags: ignoreversion
Source: "..\Processing.NDI.Lib.Licenses.txt"; DestDir: "{app}\Licenses"; DestName: "Processing.NDI.Lib.Licenses.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\NDI Chat"; Filename: "{app}\NDI-Chat.exe"; IconFilename: "{app}\ndi-chat.ico"
Name: "{commondesktop}\NDI Chat"; Filename: "{app}\NDI-Chat.exe"; IconFilename: "{app}\ndi-chat.ico"

[Run]
Filename: "{app}\NDI-Chat.exe"; Description: "Run NDI Chat"; Flags: nowait postinstall skipifsilent
