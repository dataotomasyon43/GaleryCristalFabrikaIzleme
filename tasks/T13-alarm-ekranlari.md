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
