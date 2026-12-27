#ifndef AppVersion
  #define AppVersion "0.2.0"
#endif

[Setup]
AppId={{8F5E3A2D-6B4C-4E19-9D7A-1C2B3A4D5E6F}
AppName=OpenBattery
AppVersion={#AppVersion}
AppPublisher=Northvej
AppPublisherURL=https://github.com/Northvej/OpenBattery
AppSupportURL=https://github.com/Northvej/OpenBattery/issues
DefaultDirName={localappdata}\OpenBattery
DefaultGroupName=OpenBattery
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=OpenBattery-Setup
SetupIconFile=..\assets\icon.ico
UninstallDisplayIcon={app}\OpenBattery.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "Launch OpenBattery on Windows startup"; GroupDescription: "Startup:"

[Files]
Source: "..\OpenBattery.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\devices.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\OpenBattery"; Filename: "{app}\OpenBattery.exe"
Name: "{autodesktop}\OpenBattery"; Filename: "{app}\OpenBattery.exe"; Tasks: desktopicon

[Run]
Filename: "schtasks.exe"; Parameters: "/Create /F /SC ONLOGON /TN ""OpenBattery"" /TR ""\""{app}\OpenBattery.exe\"""""; Tasks: autostart; Flags: runhidden waituntilterminated
Filename: "{app}\OpenBattery.exe"; Description: "{cm:LaunchProgram,OpenBattery}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /F /TN ""OpenBattery"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveOpenBatteryTask"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssInstall then
  begin
    Exec('taskkill.exe', '/F /IM OpenBattery.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    Exec('taskkill.exe', '/F /IM OpenBattery.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;
