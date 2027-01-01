[Setup]
AppId={{BFB3E04F-831D-4288-90B4-7D590CC9C9BE}
AppName=SDVGlauncher Preview
AppVersion=0.1.3
AppPublisher=SDVG
AppPublisherURL=https://github.com/sdfxcv751/SDVGlauncher-Preview
DefaultDirName={localappdata}\Programs\SDVGlauncher Preview
DefaultGroupName=SDVGlauncher Preview
UninstallDisplayIcon={app}\SDVG.exe
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
DisableProgramGroupPage=yes
OutputBaseFilename=SDVGlauncher-Setup-x64
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\SDVGLauncher\Assets\icon.ico

[Files]
Source: "{#SourceRoot}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\SDVGlauncher Preview"; Filename: "{app}\SDVG.exe"; WorkingDir: "{app}"; IconFilename: "{app}\SDVGlauncher.ico"
