---
model: sonnet
max_turns: 25
---
# Reusable chart control

## Files
- src/FactoryMonitor.Designer/WidgetPainter.cs (method Trend, text drawing pattern), Palette.cs
- src/FactoryMonitor.App/Themes/Charts.xaml (ChartElectricityBrush, ChartGasBrush, ChartGridBrush)

## Do
1. App/Controls/ChartView.cs : FrameworkElement drawing in OnRender. DPs: Series (IReadOnlyList<ChartSeries(Name, BrushKey, IReadOnlyList<double?> Values)>), Labels (IReadOnlyList<string>), Kind (Column, Line, Area), Unit, EmptyText.
2. Grouped columns for several series, axis with round steps (1/2/5 x 10^n; put the step logic in Application/History/AxisScale.cs with unit tests), thin grid lines, every n-th label so labels never overlap, legend only for 2+ series, null = gap.
3. Mouse hover shows a tooltip with label, series names and values (N1 + unit).
4. No new package.

## Accept
- AxisScale unit tests.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 17:11)
STATUS: BLOCKED
Files changed: src/FactoryMonitor.Application/History/AxisScale.cs, src/FactoryMonitor.App/Controls/ChartView.cs, tests/FactoryMonitor.UnitTests/AxisScaleTests.cs
Build/Test: `build.ps1` çalıştırılamadı, çünkü izin onayı gerekti ve bu oturum etkileşimsiz. `dotnet test` de çalışmadı: `global.json` SDK 10.0.100 istiyor, makinede yalnızca 11.0.101 kurulu. Derleme ve testler doğrulanmadı.
Remaining:
- Sahibin `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` komutunu çalıştırması gerekiyor. SDK uyuşmazlığı varsa `global.json` güncellenmeli ya da SDK 10 kurulmalı; ben dokunmadım.
- `ChartView` hiçbir sayfaya bağlanmadı. Görev yalnızca kontrolü istiyordu.
- Hover tooltip'i ve çizimin görünümü uygulama çalıştırılarak doğrulanmadı.
- Projeler SDK stili olduğu için `.cs` dosyalarını `<Compile Include>` ile eklemek gerekmedi.
