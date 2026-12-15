# CI: paketi sessiz kurar, servisin ve programın gerçekten çalıştığını, sonra temiz kaldırıldığını doğrular.
param([Parameter(Mandatory)][string]$Setup)
$ErrorActionPreference = 'Stop'
$out = New-Item -ItemType Directory -Force artifacts/smoke
$dir = "$env:ProgramFiles\MYG\FactoryMonitor"

function Install {
    $p = Start-Process (Resolve-Path $Setup) -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$out\setup.log" -Wait -PassThru
    if ($p.ExitCode) { throw "Kurulum hata kodu: $($p.ExitCode)" }
    Start-Sleep 5
    if ((Get-Service MygFactoryMonitor).Status -ne 'Running') { throw 'Servis çalışmıyor' }
}

Install
Install # üzerine kurulum: çalışan servisi durdurup güncelleyebilmeli

$app = Start-Process "$dir\App\MYG.FactoryMonitor.exe" -PassThru
Start-Sleep 20
$app.Refresh()
if ($app.HasExited) { throw "Program açılışta kapandı: $($app.ExitCode)" }
if (-not $app.MainWindowHandle) { throw 'Program penceresi açılmadı' }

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
'Deneme kurulumu başarılı'
