---
model: sonnet
max_turns: 50
---
# Faz 9: Production analysis page (tonnage, kWh/ton)

The PLC address of the production counter is NOT known. Nothing is hard-coded: the user picks the tag per machine in Settings.

## Files
- Core/Enums/MeasurementEnums.cs (MachineTagRole), machine settings (MachineSettingsViewModel + view), HistoryStore/CounterMath (hourly/daily aggregates), AggregateMetric enum
- MainViewModel.cs: replace Planned("Üretim Analizi", ...) with a real page; EnergyAnalysisViewModel/View as the pattern

## Do
1. Add MachineTagRole.ProductionCounter (cumulative counter in tons). Machine settings: let the user choose this tag like the existing Running tag.
2. Add AggregateMetric.ProductionTon; HistoryWorker/RebuildHour/RebuildDay compute it with CounterMath from the mapped tag's samples (same rules as kWh: reset handling, coverage, simulated excluded).
3. "Üretim Analizi" page: machine + period selection like Energy Analysis; columns: tonnage, run time, stop time, kWh, kWh/ton (only when tonnage > 0). If no ProductionCounter tag is mapped for the machine show: "Bu makine için üretim sayacı tanımlı değil. Ayarlar > Makineler'den tag seçin." Run/stop times come from the existing RunSeconds aggregates.
4. Tests: kWh/ton calculation, aggregate rebuild with a production counter (integration test pattern from HistoryStoreTests).

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.


## Result (2026-12-18 14:40, opus)
Local build: build.ps1 ok

Build hatası, artık hiçbir yerde kullanılmayan `Planned(...)` yerel fonksiyonundan kaynaklanıyordu. Yerel fonksiyonu `MainViewModel` constructor'ından sildim. "Üretim Analizi" menü öğesi zaten gerçek sayfayı (`_production`) açıyor. `PlannedPageViewModel` sınıfına dokunmadım. Build'i ve testleri kendim çalıştırmadım; görev kuralı gereği bunları runner çalıştıracak.
STATUS: SUCCESS
Files changed: src/FactoryMonitor.App/ViewModels/MainViewModel.cs
Build/Test: çalıştırılmadı (sandbox kuralı); runner build ve testleri çalıştıracak
Remaining: none
