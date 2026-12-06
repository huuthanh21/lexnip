[Setup]
AppId=huuthanh21.Lexnip
AppName=Lexnip
AppVersion={#Version}
AppPublisher=Lexnip
AppPublisherURL=https://github.com/huuthanh21/lexnip
AppUpdatesURL=https://github.com/huuthanh21/lexnip/releases
VersionInfoVersion={#Version}
DefaultDirName={localappdata}\Programs\Lexnip
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19041
AppMutex=Local\Lexnip.OverlayPrototype
CloseApplications=no
SetupIconFile=..\src\Lexnip.App\Assets\Lexnip.ico
LicenseFile={#Payload}\ThirdPartyNotices\Setup-terms.txt
UninstallDisplayIcon={app}\app\Lexnip.exe
OutputDir={#Output}
OutputBaseFilename=Lexnip-{#Version}-win-x64-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "{#Payload}\*"; DestDir: "{app}\app"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Lexnip"; Filename: "{app}\app\Lexnip.exe"; WorkingDir: "{app}\app"

[Run]
Filename: "{app}\app\Lexnip.exe"; Description: "Open Lexnip"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
begin
  Result := not RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\Lexnip')
    and not FileExists(ExpandConstant('{localappdata}\Programs\Lexnip\build-info.json'));
  if not Result then
    SuppressibleMsgBox('Uninstall your local Lexnip build from Windows Settings before running this installer. Your settings and sign-ins will be kept.', mbError, MB_OK, IDOK)
  else if WizardSilent and (ExpandConstant('{param:ACCEPTTERMS|0}') <> '1') then
  begin
    SuppressibleMsgBox('Silent installation requires /ACCEPTTERMS=1 to accept the setup terms.', mbError, MB_OK, IDOK);
    Result := False;
  end;
end;
