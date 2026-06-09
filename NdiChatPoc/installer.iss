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
UninstallDisplayIcon={app}\NdiChatPoc.exe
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
Source: "Licenses\*"; DestDir: "{app}\Licenses"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\NDI Chat"; Filename: "{app}\NdiChatPoc.exe"; IconFilename: "{app}\ndi-chat.ico"
Name: "{commondesktop}\NDI Chat"; Filename: "{app}\NdiChatPoc.exe"; IconFilename: "{app}\ndi-chat.ico"

[Run]
Filename: "{app}\NdiChatPoc.exe"; Description: "Run NDI Chat"; Flags: nowait postinstall skipifsilent
