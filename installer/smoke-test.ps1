# CI: eski sürümü kurar, programı açar, yeni sürüme kendi kendini güncelletir, sonra temiz kaldırıldığını doğrular.
param([Parameter(Mandatory)][string]$Old, [Parameter(Mandatory)][string]$Setup, [Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$out = New-Item -ItemType Directory -Force artifacts/smoke
$dir = "$env:ProgramFiles\MYG\FactoryMonitor"

function Install($File) {
    $p = Start-Process (Resolve-Path $File) -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$out\setup.log" -Wait -PassThru
    if ($p.ExitCode) { throw "Kurulum hata kodu: $($p.ExitCode)" }
    Start-Sleep 5
    if ((Get-Service MygFactoryMonitor).Status -ne 'Running') { throw 'Servis çalışmıyor' }
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds, [string]$Message) {
    for ($i = 0; $i -lt $Seconds; $i++) { if (& $Condition) { return }; Start-Sleep 1 }
    Get-Content "$data\update\state.json", "$data\logs\*.log" -ErrorAction SilentlyContinue
    throw $Message
}

$data = "$env:ProgramData\MYG\FactoryMonitor"
$state = { Get-Content "$data\update\state.json" -Raw -ErrorAction SilentlyContinue | ConvertFrom-Json }

# Yerel güncelleme sunucusu, GitHub'ın yanıt biçimiyle
$web = New-Item -ItemType Directory -Force artifacts/web
$name = Split-Path $Setup -Leaf
Copy-Item $Setup $web
@{ tag_name = "v$Version"; assets = @(@{ name = $name; size = (Get-Item $Setup).Length
    digest = 'sha256:' + (Get-FileHash $Setup).Hash.ToLower(); browser_download_url = "http://127.0.0.1:8099/$name" }) } |
    ConvertTo-Json -Depth 5 | Set-Content "$web\latest"
$server = Start-Process python -ArgumentList '-m', 'http.server', '8099', '--bind', '127.0.0.1', '-d', $web -PassThru -WindowStyle Hidden
[Environment]::SetEnvironmentVariable('FACTORYMONITOR_UPDATE_URL', 'http://127.0.0.1:8099/latest', 'Machine')

Install $Old
Install $Old # üzerine kurulum: çalışan servisi durdurup güncelleyebilmeli

$app = Start-Process "$dir\App\MYG.FactoryMonitor.exe" -PassThru
Start-Sleep 15
$app.Refresh()
if ($app.HasExited) { throw "Program açılışta kapandı: $($app.ExitCode)" }
if (-not $app.MainWindowHandle) { throw 'Program penceresi açılmadı' }

Wait-Until { (& $state).Status -eq 'Available' } 60 'Yeni sürüm bulunamadı'
'"Install"' | Set-Content "$data\update\request.json"
Wait-Until { $s = & $state; $s.Status -eq 'UpToDate' -and $s.CurrentVersion -eq $Version } 180 'Güncelleme tamamlanmadı'
Wait-Until { (Get-Service MygFactoryMonitor).Status -eq 'Running' } 30 'Güncelleme sonrası servis çalışmıyor'
Wait-Until { (Get-Process MYG.FactoryMonitor -ErrorAction SilentlyContinue).MainWindowHandle } 60 'Güncelleme sonrası program yeniden açılmadı'
$app = Get-Process MYG.FactoryMonitor
$found = (Get-Item "$dir\App\MYG.FactoryMonitor.exe").VersionInfo.FileVersion
if (-not $found.StartsWith($Version)) { throw "Program sürümü $found, beklenen $Version" }
"Güncelleme başarılı: $found"
Start-Sleep 8

try {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = [System.Drawing.Bitmap]::new($b.Width, $b.Height)
    [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save("$out\ekran.png")
} catch { Write-Warning "Ekran görüntüsü alınamadı: $_" }

Stop-Process $app
Copy-Item "$env:ProgramData\MYG\FactoryMonitor\logs\*" $out -ErrorAction SilentlyContinue
Get-ChildItem $out -Filter *.log | Where-Object Name -ne 'setup.log' | ForEach-Object { "== $($_.Name)"; Get-Content $_ }

Start-Process "$dir\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait
Start-Sleep 5
if (Get-Service MygFactoryMonitor -ErrorAction SilentlyContinue) { throw 'Kaldırma sonrası servis kaldı' }
Stop-Process $server
'Deneme kurulumu başarılı'
