; Derleme: ISCC /DAppVersion=0.2.1 installer\FactoryMonitor.iss  (önce publish\App ve publish\Service hazır olmalı)
#ifndef AppVersion
  #define AppVersion "0.2.0"
#endif
#define ServiceName "MygFactoryMonitor"

[Setup]
AppId={{7B0E5E0C-4E0B-4D57-9C0E-3C1B6E2F9A41}
AppName=MYG Factory Monitor
AppVersion={#AppVersion}
AppPublisher=MYG TECH
DefaultDirName={autopf}\MYG\FactoryMonitor
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\artifacts
OutputBaseFilename=FactoryMonitor-Setup-{#AppVersion}
SetupIconFile=..\src\FactoryMonitor.App\Assets\factory-monitor.ico
UninstallDisplayIcon={app}\App\MYG.FactoryMonitor.exe
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Dirs]
; Arayüz (kullanıcı) ve servis (LocalSystem) aynı ayar klasörünü kullanır.
Name: "{commonappdata}\MYG\FactoryMonitor"; Permissions: users-modify; Flags: uninsneveruninstall

[InstallDelete]
; Eski sürümden kalan dosyalar yeni sürümle karışmasın.
Type: filesandordirs; Name: "{app}\App"
Type: filesandordirs; Name: "{app}\Service"

[Files]
Source: "..\publish\App\*"; DestDir: "{app}\App"; Flags: recursesubdirs ignoreversion
Source: "..\publish\Service\*"; DestDir: "{app}\Service"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\MYG Factory Monitor"; Filename: "{app}\App\MYG.FactoryMonitor.exe"
Name: "{autodesktop}\MYG Factory Monitor"; Filename: "{app}\App\MYG.FactoryMonitor.exe"; Tasks: desktopicon

[UninstallDelete]
Type: filesandordirs; Name: "{app}\Updates"

[Run]
Filename: "{app}\App\MYG.FactoryMonitor.exe"; Description: "{cm:LaunchProgram,MYG Factory Monitor}"; Flags: nowait postinstall skipifsilent

[Code]
function Sc(const Params: String): Integer;
begin
  if not Exec(ExpandConstant('{sys}\sc.exe'), Params, '', SW_HIDE, ewWaitUntilTerminated, Result) then
    Result := -1;
end;

var
  Stopped, Finished: Boolean;

procedure StopService;
var
  Code: Integer;
begin
  { Stop-Service, sc stop'tan farklı olarak servisin gerçekten kapanmasını bekler. }
  Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -Command "Stop-Service -Name {#ServiceName} -Force -ErrorAction SilentlyContinue"',
    '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopService;
  Stopped := True;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Bin: String;
begin
  if CurStep <> ssPostInstall then Exit;
  Finished := True;
  Bin := 'binPath= "\"' + ExpandConstant('{app}\Service\MYG.FactoryMonitor.Service.exe') + '\"" start= auto';
  if Sc('query {#ServiceName}') = 0 then
    Sc('config {#ServiceName} ' + Bin)
  else
    Sc('create {#ServiceName} ' + Bin + ' DisplayName= "MYG Factory Monitor Veri Toplama"');
  Sc('description {#ServiceName} "PLC verilerini okuyup veritabanina yazar."');
  { Servis çökerse Windows yeniden başlatır. }
  Sc('failure {#ServiceName} reset= 86400 actions= restart/5000/restart/30000/restart/60000');
  if Sc('start {#ServiceName}') <> 0 then
    SuppressibleMsgBox('Veri toplama servisi başlatılamadı. Windows Hizmetler ekranından "MYG Factory Monitor Veri Toplama" hizmetini kontrol edin.',
      mbError, MB_OK, IDOK);
end;

procedure DeinitializeSetup;
begin
  { Kurulum yarıda kalırsa eski servis kapalı kalmasın. }
  if Stopped and not Finished then Sc('start {#ServiceName}');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    StopService;
    Sc('delete {#ServiceName}');
  end;
end;
