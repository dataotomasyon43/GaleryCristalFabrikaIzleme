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
