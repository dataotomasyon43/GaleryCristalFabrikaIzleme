---
model: haiku
max_turns: 14
---
# Dashboard charts

## Files
- src/FactoryMonitor.App/ViewModels/PageViewModels.cs (DashboardViewModel), Views/DashboardView.xaml
- ChartView, ConsumptionService

## Do
1. Under the machine cards add two Panel borders side by side: "Son 24 saat elektrik" (columns, all machines summed) and "Makinelere göre bugün" (one column per machine).
2. Load in ActivateAsync and at most every 5 minutes from Update; never block the 2 s refresh.
3. EmptyText: "Geçmiş veri birikiyor."

## Accept
- DashboardViewModel constructor change is applied in MainViewModel.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`
