[Setup]
AppId=CheapMic.997BA145-5C04-4FF0-8FC4-5260C451FFD6
AppName=Cheap Mic
AppVersion=2.2.0
AppVerName=Cheap Mic 2.2.0
VersionInfoVersion=2.2.0.0
VersionInfoProductName=Cheap Mic
VersionInfoDescription=Cheap Mic setup
DefaultDirName={localappdata}\Programs\CheapMic
DefaultGroupName=Cheap Mic
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=auto
PrivilegesRequired=lowest
MinVersion=10.0
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
UninstallDisplayIcon={app}\CheapMic.exe
UninstallDisplayName=Cheap Mic
OutputDir=dist
OutputBaseFilename=Cheap-Mic-Setup-EN
WizardStyle=modern
SetupIconFile=App.ico
Compression=lzma2
SolidCompression=yes
AppMutex=Local\PeregruzMic_48_10
CloseApplications=no
RestartApplications=no
ChangesAssociations=no
SetupLogging=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Cheap Mic 2.2
WelcomeLabel2=Cheap microphone effects for Discord and calls.%n%nCheap Mic will be installed for the current user. Your microphone stays off until you start it. If needed, click Install virtual microphone inside the app. Only VAC Lite driver setup needs administrator approval.%n%nVAC Lite is only for private home use without income generation. Existing VB-CABLE users do not need another driver.
FinishedLabel=Choose your microphone in Cheap Mic and click Start microphone. In your calling app, select the input shown in Cheap Mic and keep your headphones as the output.

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts"

[Files]
Source: "dist\CheapMic-EN.exe"; DestName: "CheapMic.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: ".cache\vac471lite.zip"; DestDir: "{app}"; Flags: ignoreversion
Source: "NAudio-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Cheap Mic"; Filename: "{app}\CheapMic.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Cheap Mic"; Filename: "{app}\CheapMic.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\CheapMic.exe"; Description: "Launch Cheap Mic"; Flags: postinstall nowait skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
  if not Result then MsgBox('Install .NET Framework 4.8 using Windows Update.', mbError, MB_OK);
end;
