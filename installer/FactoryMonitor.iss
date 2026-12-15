; Derleme: ISCC /DAppVersion=0.2.1 installer\FactoryMonitor.iss  (önce publish\App ve publish\Service hazır olmalı)
#ifndef AppVersion
  #define AppVersion "0.2.0"
#endif
#define ServiceName "MygFactoryMonitor"
#define ServiceExe "MYG.FactoryMonitor.Service.exe"

[Setup]
AppId={{7B0E5E0C-4E0B-4D57-9C0E-3C1B6E2F9A41}
AppName=MYG Factory Monitor
AppVersion={#AppVersion}
AppPublisher=MYG TECH
DefaultDirName={autopf}\MYG\FactoryMonitor
DisableProgramGroupPage=yes
; Yetkisiz kurulum varsayılandır. Yönetici "tüm kullanıcılar"ı seçerse toplayıcı Windows servisi olur.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline dialog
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
; Arayüz (kullanıcı) ve servis (LocalSystem) aynı veri klasörünü kullanır.
Name: "{commonappdata}\MYG\FactoryMonitor"; Permissions: users-modify; Flags: uninsneveruninstall; Check: IsAdminInstallMode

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

[Registry]
; Servis kurulamayan bilgisayarda toplayıcı oturum açılınca başlar.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "MygFactoryMonitor"; \
  ValueData: """{app}\Service\MYG.FactoryMonitor.Service.exe"""; Flags: uninsdeletevalue; Check: not IsAdminInstallMode

[UninstallDelete]
Type: files; Name: "{app}\mode.txt"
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

procedure StopCollector;
var
  Code: Integer;
begin
  if IsAdminInstallMode then
    { Stop-Service, sc stop'tan farklı olarak servisin gerçekten kapanmasını bekler. }
    Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      '-NoProfile -Command "Stop-Service -Name {#ServiceName} -Force -ErrorAction SilentlyContinue"',
      '', SW_HIDE, ewWaitUntilTerminated, Code)
  else
  begin
    { Veritabanı ani kapanmaya dayanıklıdır; yarım kalan kayıt geri alınır. }
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#ServiceExe}', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(1000);
  end;
end;

procedure StartCollector;
var
  Code: Integer;
begin
  if not IsAdminInstallMode then
    Exec(ExpandConstant('{app}\Service\{#ServiceExe}'), '', ExpandConstant('{app}\Service'), SW_HIDE, ewNoWait, Code)
  else if Sc('start {#ServiceName}') <> 0 then
    SuppressibleMsgBox('Veri toplama servisi başlatılamadı. Windows Hizmetler ekranından "MYG Factory Monitor Veri Toplama" hizmetini kontrol edin.',
      mbError, MB_OK, IDOK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopCollector;
  Stopped := True;
  Result := '';
end;

procedure RegisterService;
var
  Bin: String;
begin
  Bin := 'binPath= "\"' + ExpandConstant('{app}\Service\{#ServiceExe}') + '\"" start= auto';
  if Sc('query {#ServiceName}') = 0 then
    Sc('config {#ServiceName} ' + Bin)
  else
    Sc('create {#ServiceName} ' + Bin + ' DisplayName= "MYG Factory Monitor Veri Toplama"');
  Sc('description {#ServiceName} "PLC verilerini okuyup veritabanina yazar."');
  { Servis çökerse Windows yeniden başlatır. }
  Sc('failure {#ServiceName} reset= 86400 actions= restart/5000/restart/30000/restart/60000');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Mode: AnsiString;
begin
  if CurStep <> ssPostInstall then Exit;
  Finished := True;
  if IsAdminInstallMode then Mode := 'service' else Mode := 'user';
  SaveStringToFile(ExpandConstant('{app}\mode.txt'), Mode, False);
  if IsAdminInstallMode then RegisterService;
  StartCollector;
end;

procedure DeinitializeSetup;
begin
  { Kurulum yarıda kalırsa eski toplayıcı kapalı kalmasın. }
  if Stopped and not Finished and FileExists(ExpandConstant('{app}\Service\{#ServiceExe}')) then StartCollector;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep <> usUninstall then Exit;
  StopCollector;
  if IsAdminInstallMode then Sc('delete {#ServiceName}');
end;
