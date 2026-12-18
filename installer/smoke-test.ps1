# CI: programı seçilen biçimde kurar, açar, kendi kendini güncelletir ve temiz kaldırıldığını doğrular.
param([Parameter(Mandatory)][ValidateSet('service', 'user', 'portable')][string]$Mode, [Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$out = New-Item -ItemType Directory -Force "artifacts/smoke/$Mode"
$setup = "artifacts/FactoryMonitor-Setup-$Version.exe"
switch ($Mode) {
    service { $dir = "$env:ProgramFiles\MYG\FactoryMonitor"; $data = "$env:ProgramData\MYG\FactoryMonitor"; $scope = '/ALLUSERS' }
    user { $dir = "$env:LOCALAPPDATA\Programs\MYG\FactoryMonitor"; $data = "$env:LOCALAPPDATA\MYG\FactoryMonitor"; $scope = '/CURRENTUSER' }
    portable { $dir = "$env:RUNNER_TEMP\tasinabilir deneme"; $data = "$dir\Data" }
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds, [string]$Message) {
    for ($i = 0; $i -lt $Seconds; $i++) { if (& $Condition) { return }; Start-Sleep 1 }
    Get-ChildItem "$data\logs\*.log", "$data\update\state.json" -ErrorAction SilentlyContinue | ForEach-Object { "== $_"; Get-Content $_ -Tail 60 }
    throw $Message
}
function Get-Collector { Get-Process MYG.FactoryMonitor.Service -ErrorAction SilentlyContinue | Where-Object Path -eq "$dir\Service\MYG.FactoryMonitor.Service.exe" }
function Get-App { Get-Process MYG.FactoryMonitor -ErrorAction SilentlyContinue | Where-Object MainWindowHandle }
function Install([string]$File) {
    $p = Start-Process (Resolve-Path $File) -ArgumentList $scope, '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$out\setup.log" -PassThru
    # Start-Process -Wait kullanılmaz: kurulumun başlattığı toplayıcının da kapanmasını bekler.
    $null = $p.Handle
    if (-not $p.WaitForExit(120000)) { throw 'Kurulum 2 dakikada bitmedi' }
    if ($p.ExitCode) { throw "Kurulum hata kodu: $($p.ExitCode)" }
    Wait-Until { Get-Collector } 20 'Toplayıcı çalışmıyor'
    if ((Get-Content "$dir\mode.txt") -ne $Mode) { throw 'Kurulum biçimi yanlış' }
}
$state = { Get-Content "$data\update\state.json" -Raw -ErrorAction SilentlyContinue | ConvertFrom-Json }

if ($Mode -ne 'portable') {
    # Yerel güncelleme sunucusu, GitHub'ın yanıt biçimiyle
    $web = New-Item -ItemType Directory -Force artifacts/web
    $name = Split-Path $setup -Leaf
    Copy-Item $setup $web
    @{ tag_name = "v$Version"; assets = @(@{ name = $name; size = (Get-Item $setup).Length
        digest = 'sha256:' + (Get-FileHash $setup).Hash.ToLower(); browser_download_url = "http://127.0.0.1:8099/$name" }) } |
        ConvertTo-Json -Depth 5 | Set-Content "$web\latest"
    $server = Start-Process python -ArgumentList '-m', 'http.server', '8099', '--bind', '127.0.0.1', '-d', $web -PassThru -WindowStyle Hidden
    [Environment]::SetEnvironmentVariable('FACTORYMONITOR_UPDATE_URL', 'http://127.0.0.1:8099/latest', 'Machine')

    Install artifacts/FactoryMonitor-Setup-0.1.0.exe
    Install artifacts/FactoryMonitor-Setup-0.1.0.exe # üzerine kurulum: çalışan toplayıcıyı durdurup değiştirebilmeli
} else {
    Expand-Archive "artifacts/FactoryMonitor-Tasinabilir-$Version.zip" $dir
}

Start-Process "$dir\App\MYG.FactoryMonitor.exe"
Wait-Until { Get-App } 40 'Program penceresi açılmadı'
Wait-Until { Get-Collector } 40 'Toplayıcı çalışmıyor'

if ($Mode -ne 'portable') {
    Wait-Until { (& $state).Status -eq 'Available' } 60 'Yeni sürüm bulunamadı'
    '"Install"' | Set-Content "$data\update\request.json"
    Wait-Until { $s = & $state; $s.Status -eq 'UpToDate' -and $s.CurrentVersion -eq $Version } 180 'Güncelleme tamamlanmadı'
    Wait-Until { Get-App } 60 'Güncelleme sonrası program yeniden açılmadı'
    if ($Mode -eq 'service' -and (Get-Service MygFactoryMonitor).Status -ne 'Running') { throw 'Servis çalışmıyor' }
    "Güncelleme başarılı: $((& $state).CurrentVersion)"
}
$found = (Get-Item "$dir\App\MYG.FactoryMonitor.exe").VersionInfo.FileVersion
if (-not $found.StartsWith($Version)) { throw "Program sürümü $found, beklenen $Version" }
if (@(Get-Collector).Count -ne 1) { throw 'Birden fazla toplayıcı çalışıyor' }

# Toplayıcı veritabanına gerçekten yazıyor mu?
@'
import sqlite3, sys, time
db = sqlite3.connect(sys.argv[1], timeout=10)
tags = db.execute("select count(*) from plc_tags").fetchone()[0]
age = time.time() - db.execute("select heartbeat_at_utc from collector_status").fetchone()[0] / 1000
print(f"tag: {tags}, yasam sinyali {age:.0f} sn once")
sys.exit(0 if tags == 181 and age < 25 else 1)
'@ | Set-Content check.py
Start-Sleep 12
python check.py "$data\factory-monitor.db"
if ($LASTEXITCODE) { throw 'Veritabanı denetimi başarısız' }

# Ayarlar gerçekten şifre istiyor mu? Ekranı kullanıcı gibi kullanır.
if ($Mode -eq 'portable') {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $ae = [System.Windows.Automation.AutomationElement]
    $window = $ae::FromHandle((Get-App).MainWindowHandle)
    function Find($Property, $Value) {
        $window.FindFirst('Descendants', [System.Windows.Automation.PropertyCondition]::new($Property, $Value))
    }
    function Click($Element) { $Element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 2 }
    function Enter($Password) {
        (Find $ae::AutomationIdProperty 'SettingsPassword').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Password)
        Click (Find $ae::AutomationIdProperty 'SettingsUnlock')
    }
    Click (Find $ae::NameProperty 'Ayarlar')
    if (Find $ae::NameProperty 'PLC bağlantıları') { throw 'Ayarlar şifresiz açıldı' }
    Enter '0000'
    if (Find $ae::NameProperty 'PLC bağlantıları') { throw 'Yanlış şifre kabul edildi' }
    Enter '1234'
    if (-not (Find $ae::NameProperty 'PLC bağlantıları')) { throw 'İlk şifre kabul edilmedi' }
    Click (Find $ae::NameProperty 'Ana Sayfa')
    Click (Find $ae::NameProperty 'Ayarlar')
    if (Find $ae::NameProperty 'PLC bağlantıları') { throw 'Ayarlardan çıkınca yeniden kilitlenmedi' }
    Enter '1234'
    foreach ($page in 'Makine yönetimi', 'PLC bağlantıları', 'Tag yönetimi', 'Enerji kaynakları', 'Gaz sayaçları', 'Veri saklama', 'Ayar şifresi', 'Enerji kaynakları', 'Genel ayarlar', 'Loglar') {
        Click (Find $ae::NameProperty $page)
    }
    Click (Find $ae::NameProperty 'Alarm tanımları')
    if (-not (Find $ae::AutomationIdProperty 'AlarmDefinitionList')) { throw 'Alarm tanımları sayfası açılmadı' }
    # Ekran tasarımcısı: hazır ekran oluştur, yayınla, makine sayfasında gör
    Click (Find $ae::NameProperty 'Ekran tasarımcısı')
    Click (Find $ae::NameProperty 'Tasarla Feldspat')
    $main = $window
    $title = [System.Windows.Automation.PropertyCondition]::new($ae::NameProperty, 'Ekran tasarımcısı: Feldspat')
    Wait-Until { $script:designer = $main.FindFirst('Descendants', $title); if (-not $script:designer) { $script:designer = $ae::RootElement.FindFirst('Children', $title) }; $script:designer } 20 'Tasarımcı penceresi açılmadı'
    $window = $script:designer
    Click (Find $ae::NameProperty 'Hazır ekran oluştur')
    Click (Find $ae::NameProperty 'Yayınla')
    $window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Start-Sleep 2
    $window = $main
    if (-not (Find $ae::NameProperty 'Standart ekrana dön')) { throw 'Tasarlanan ekran yayınlanmadı' }
    Click (Find $ae::NameProperty 'Feldspat')
    Click (Find $ae::NameProperty 'Enerji Analizi')
    if (-not (Find $ae::AutomationIdProperty 'EnergyRangeText')) { throw 'Enerji Analizi sayfası açılmadı' }
    Click (Find $ae::NameProperty 'Raporlar')
    if (-not (Find $ae::AutomationIdProperty 'ReportList')) { throw 'Raporlar sayfası açılmadı' }
    Click (Find $ae::NameProperty 'Alarmlar')
    if (-not (Find $ae::AutomationIdProperty 'AlarmHistoryList')) { throw 'Alarmlar sayfası açılmadı' }
    Click (Find $ae::NameProperty 'Olay Geçmişi')
    Start-Sleep 3
    if (Select-String -Path "$data\logs\app-*.log" -Pattern '\[ERR\]' -Quiet) {
        Get-Content "$data\logs\app-*.log"
        throw 'Ayar sayfaları açılırken hata oluştu'
    }
    'Ayar şifresi denemesi başarılı'
}

try {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = [System.Drawing.Bitmap]::new($b.Width, $b.Height)
    [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save("$out\ekran.png")
} catch { Write-Warning "Ekran görüntüsü alınamadı: $_" }

Get-App | Stop-Process
if ($Mode -ne 'service') {
    Start-Sleep 3
    if (-not (Get-Collector)) { throw 'Program kapanınca toplayıcı da kapandı' }
}
Copy-Item "$data\logs\*" $out -ErrorAction SilentlyContinue
Get-ChildItem $out -Filter *.log | Where-Object Name -notlike 'setup*' | ForEach-Object { "== $($_.Name)"; Get-Content $_ }

if ($Mode -eq 'portable') {
    Get-Collector | Stop-Process -Force
} else {
    Start-Process "$dir\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait
    Wait-Until { -not (Test-Path "$dir\App") -and -not (Get-Collector) } 30 'Kaldırma tamamlanmadı'
    if (Get-Service MygFactoryMonitor -ErrorAction SilentlyContinue) { throw 'Kaldırma sonrası servis kaldı' }
    if (Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Run -Name MygFactoryMonitor -ErrorAction SilentlyContinue) { throw 'Otomatik başlatma kaydı kaldı' }
    if (-not (Test-Path "$data\factory-monitor.db")) { throw 'Kaldırma kullanıcı verisini sildi' }
    Stop-Process $server
}
"Deneme başarılı: $Mode"
