#ifndef PayloadDir
  #error Run Build-Installer.ps1 to prepare the application files.
#endif
#define AppVersion GetVersionNumbersString(PayloadDir + "\Ruznegar.exe")
#define DisplayVersion RemoveFileExt(AppVersion)
#ifdef CloudEdition
  #define ProductTitle "Ruznegar Cloud"
  #define ProductKey "RuznegarCloud"
  #define InstallerName "Ruznegar-Google"
#else
  #define ProductTitle "Ruznegar"
  #define ProductKey "Ruznegar"
  #define InstallerName "Ruznegar"
#endif

[Setup]
#ifdef CloudEdition
AppId={{D61A797C-ECDC-4513-921F-4F325534B733}
#else
AppId={{02A846B7-0A69-41C8-A86C-8E1C0F97185B}
#endif
AppName={#ProductTitle}
AppVersion={#DisplayVersion}
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#ProductTitle} Calendar Setup
VersionInfoProductName={#ProductTitle}
AppPublisher=Ruznegar
MinVersion=10.0.19041
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#ProductKey}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\Ruznegar.exe
Uninstallable=RegisterInstall
WizardStyle=modern dynamic
SetupIconFile={#PayloadDir}\Assets\Ruznegar.ico
OutputDir=..\Installer
OutputBaseFilename={#InstallerName}-Setup-{#DisplayVersion}-x64
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "startup"; Description: "Start {#ProductTitle} in the system tray when I sign in"; GroupDescription: "Startup:"; Check: RegisterInstall

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#ProductKey}"; ValueData: """{app}\Ruznegar.exe"" --background"; Tasks: startup; Check: ConfigureStartup

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\{#ProductTitle}"; Filename: "{app}\Ruznegar.exe"; WorkingDir: "{app}"; Check: RegisterInstall
Name: "{userdesktop}\{#ProductTitle}"; Filename: "{app}\Ruznegar.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: RegisterInstall

[Run]
Filename: "{app}\Ruznegar.exe"; Description: "{cm:LaunchProgram,{#ProductTitle}}"; Flags: nowait postinstall skipifsilent; Check: RegisterInstall
Filename: "{app}\Ruznegar.exe"; Flags: nowait runasoriginaluser; Check: RestartAfterUpdate

[Code]
// Extract to a staging directory without registering an installation or shortcuts.
function RegisterInstall: Boolean;
begin
  Result := ExpandConstant('{param:EXTRACTONLY|0}') <> '1';
end;

function RestartAfterUpdate: Boolean;
begin
  Result := RegisterInstall and WizardSilent and (ExpandConstant('{param:UPDATE|0}') = '1');
end;

function ConfigureStartup: Boolean;
begin
  Result := RegisterInstall and (not RestartAfterUpdate);
end;

procedure RemoveOwnStartup;
var
  Command: String;
  Key: String;
begin
  Key := 'Software\Microsoft\Windows\CurrentVersion\Run';
  if RegQueryStringValue(HKCU, Key, '{#ProductKey}', Command) then
    if CompareText(Command, ExpandConstant('"{app}\Ruznegar.exe" --background')) = 0 then
      RegDeleteValue(HKCU, Key, '{#ProductKey}');
end;

procedure CurStepChanged(Step: TSetupStep);
begin
  if (Step = ssPostInstall) and ConfigureStartup and (not WizardIsTaskSelected('startup')) then
    RemoveOwnStartup;
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then RemoveOwnStartup;
end;
