---
model: haiku
max_turns: 15
---
# Alarm pages

## Files
- IAlarmStore (T12)
- MachineSettingsViewModel.cs/MachineSettingsView.xaml (pattern), SettingsViewModels.cs (replace `Planned("Alarm tanımları"...)`), MainViewModel.cs (replace `Planned("Alarmlar"...)`), MainWindow.xaml, SettingsView.xaml, App.xaml.cs

## Do
1. Settings page "Alarm tanımları": list + form (Ad, Tag, Alt sınır, Üst sınır, Gecikme sn, Önem, Açık).
2. Page "Alarmlar": active alarms with "Onayla" button on top, filterable history below.
3. Header of MainWindow: red StatusIndicator-like text "N alarm" only when active alarms exist, click opens the page.
4. Add both pages to installer/smoke-test.ps1.

## Accept
- Pages open with an empty database.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-18 13:32)
Build komutu bu oturumda çalıştırılamıyor (izin reddedildi), bu yüzden derleme/testi doğrulayamadım.
Önceki denemenin kodu zaten commit `389c182` içinde. Çalışma ağacı temiz ve dosyalara tek tek baktım:
- **Alarm tanımları:** `AlarmSettingsViewModel` ve `AlarmSettingsView.xaml` var. `SettingsViewModels.cs` içindeki `Planned` yerine `new("Alarm tanımları", "BellRing", alarms)` konmuş. `SettingsView.xaml` içinde DataTemplate kayıtlı.
- **Alarmlar sayfası:** `AlarmsViewModel` ve `AlarmsView.xaml` var. Aktif alarm listesi `DataGrid`. Altta filtreli geçmiş var. `MainViewModel` içindeki `Planned` yerine `new("Alarmlar", "BellRing", () => Alarms)` konmuş. `MainWindow.xaml` içinde DataTemplate kayıtlı.
- **Başlık göstergesi:** `MainWindow.xaml` içinde kırmızı "N alarm" butonu var. Yalnızca `Alarms.HasActive` iken görünür ve tıklanınca `OpenAlarmsCommand` ile sayfayı açar. `MainViewModel` her turda `RefreshActiveAsync` çağırıyor.
- **DI:** `App.xaml.cs` içinde iki ViewModel de kayıtlı.
- **Smoke-test:** `installer/smoke-test.ps1` iki sayfayı da açıp kontrol ediyor.
- **csproj:** App projesi SDK-style (`Sdk="Microsoft.NET.Sdk"`), ayrıca `<Compile Include>` gerekmiyor.
Yazılmış kodun doğru derlenip derlenmediğini bilmiyorum. "Boş veritabanıyla sayfalar açılır" kriteri de doğrulanmadı. Bunun için `build.ps1` ile smoke-test çalıştırılmalı.
STATUS: BLOCKED
Files changed: none in this run (all work already in commit 389c182: AlarmSettingsViewModel.cs, AlarmsViewModel.cs, AlarmSettingsView.xaml(.cs), AlarmsView.xaml(.cs), MainViewModel.cs, SettingsViewModels.cs, MainWindow.xaml, SettingsView.xaml, App.xaml.cs, installer/smoke-test.ps1)
Build/Test: `build.ps1` was not run, because the sandbox denied powershell/bash invocation of it. Result unverified.
Remaining: Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` and fix any compile or test errors. Smoke-test not run: donanimda dogrulanmadi.
