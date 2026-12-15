---
model: haiku
max_turns: 15
---
# Event history page

## Files
- src/FactoryMonitor.App/ViewModels/MainViewModel.cs (replace `Planned("Olay Geçmişi"...)`), Views/MainWindow.xaml (DataTemplate), App.xaml.cs
- src/FactoryMonitor.App/Views/TagSettingsView.xaml (DataGrid pattern)
- HistoryStore (machine events), CommunicationEvent entity

## Do
1. HistoryStore.GetTimelineAsync(from, to, machineId?) returns records (TimeUtc, Machine, Kind, Text) merging MachineEvents and CommunicationEvents, newest first, max 1000.
2. EventHistoryViewModel : PageViewModel and EventHistoryView: ComboBox period (Bugün, Dün, Son 7 gün, Son 30 gün), ComboBox machine (Tümü + machines), "Yenile" button, DataGrid (Zaman, Makine, Tür, Açıklama). Empty state text: "Bu aralıkta olay yok."
3. Add "Olay Geçmişi" click to installer/smoke-test.ps1 next to the Feldspat page click.

## Accept
- Page opens without database rows.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`
