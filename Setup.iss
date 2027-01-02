[Setup]
AppId=EntrainMonitorOpen
AppName=Entrain Monitor
AppVersion=2.0.1
AppPublisher=john25speed
AppPublisherURL=https://github.com/john25speed/Entrain
DefaultDirName={localappdata}\Programs\EntrainMonitor
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
OutputDir=build
OutputBaseFilename=Entrain-Setup-2.0.1
SetupIconFile=pad1.ico
UninstallDisplayIcon={app}\Entrain.exe
Compression=lzma2
WizardStyle=modern
MinVersion=10.0
ArchitecturesAllowed=x64compatible
DisableDirPage=yes
DisableReadyPage=yes
CloseApplications=yes
RestartApplications=no
VersionInfoVersion=2.0.1.0
LanguageDetectionMethod=uilanguage
ShowLanguageDialog=yes
UsePreviousLanguage=no
[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
[CustomMessages]
en.StartTray=Start Entrain Monitor in the system tray at sign-in
ru.StartTray=Запускать в трее при входе в Windows
en.OpenMonitor=Open Entrain Monitor
ru.OpenMonitor=Открыть Entrain Monitor
[Tasks]
Name: "startup"; Description: "{cm:StartTray}"; GroupDescription: "Entrain Monitor"
[Files]
Source: "guide-en.png"; DestDir: "{app}"
Source: "xbox-en.png"; DestDir: "{app}"
Source: "Entrain-Guide-EN.txt"; DestDir: "{app}"
Source: "build\Entrain.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "guide.png"; DestDir: "{app}"
Source: "xbox.png"; DestDir: "{app}"
Source: "Entrain-Guide.txt"; DestDir: "{app}"
Source: "LICENSE"; DestDir: "{app}"
[Icons]
Name: "{autoprograms}\Entrain — English guide"; Filename: "{app}\Entrain-Guide-EN.txt"
Name: "{autoprograms}\Entrain Monitor"; Filename: "{app}\Entrain.exe"
Name: "{autoprograms}\Entrain — инструкция"; Filename: "{app}\Entrain-Guide.txt"
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "EntrainMonitor"; ValueData: """{app}\Entrain.exe"" --tray"; Tasks: startup; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\EntrainMonitor"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "EntrainMonitor"; Tasks: not startup; Flags: deletevalue
[Run]
Filename: "{app}\Entrain.exe"; Description: "{cm:OpenMonitor}"; Flags: nowait postinstall skipifsilent
