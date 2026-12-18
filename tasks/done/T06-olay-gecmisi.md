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


## BLOCKED (2026-12-15 17:10)
Files changed:
- `src/FactoryMonitor.Core/Models/TimelineEntry.cs` (new, kept from the previous attempt)
- `src/FactoryMonitor.Core/Interfaces/IHistoryStore.cs` (`GetTimelineAsync`, kept from the previous attempt)
- `src/FactoryMonitor.Infrastructure/Repositories/HistoryStore.cs` (`GetTimelineAsync` merges MachineEvents and CommunicationEvents, newest first, max 1000; kept from the previous attempt)
- `src/FactoryMonitor.App/ViewModels/EventHistoryViewModel.cs` (new)
- `src/FactoryMonitor.App/Views/EventHistoryView.xaml` and `EventHistoryView.xaml.cs` (new)
- `src/FactoryMonitor.App/ViewModels/MainViewModel.cs` (the "Olay Geçmişi" nav item now opens the real page instead of `Planned(...)`)
- `src/FactoryMonitor.App/Views/MainWindow.xaml` (DataTemplate added)
- `src/FactoryMonitor.App/App.xaml.cs` (singleton registered)
- `installer/smoke-test.ps1` ("Olay Geçmişi" click added after the Feldspat click)
Build/Test: I could not run `build.ps1`. Every attempt to start it, through PowerShell and through Bash, was refused with "requires approval", and this session is non-interactive. Nothing has been compiled or run, so the code is unverified. That includes any other `IHistoryStore` implementations, such as test fakes, which would need the new `GetTimelineAsync` method.
Remaining:
- Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` and fix any compile errors it reports.
- The page should open with no database rows. On an empty result it shows "Bu aralıkta olay yok.", and a database read error shows "Olay geçmişi okunamadı." instead. This has not been run.
- The .csproj files use the SDK style, so no `<Compile Include>` entries were needed.
