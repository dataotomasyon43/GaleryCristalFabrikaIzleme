---
model: sonnet
max_turns: 30
---
# Energy analysis page

## Files
- ChartView (T07), HistoryStore aggregates (T03)
- MainViewModel.cs (replace `Planned("Enerji Analizi"...)`), MainWindow.xaml, App.xaml.cs

## Do
1. Application/History/ConsumptionService.cs: GetAsync(ConsumptionQuery(From, To, Step Hour|Day|Week|Month|Year, Metric, MachineIds)) -> rows per step and machine with value and coverage. Weeks, months and years are summed from daily rows with FactoryCalendar.Istanbul.
2. EnergyAnalysisViewModel/View: toolbar with energy type (Elektrik, Gaz), step, quick ranges (Bugün, Dün, Bu hafta, Önceki hafta, Bu ay, Önceki ay, Bu yıl, Özel) with two DatePickers, machine multi-select (CheckBox list), chart kind. Below: ChartView, then DataGrid with a total row. Show the exact range text.
3. If coverage < 0.95 in any row show: "Bu aralıkta eksik veri var, toplam gerçek tüketimden düşük olabilir."
4. Add the page to installer/smoke-test.ps1.

## Accept
- Unit or integration test: monthly sum equals sum of its days.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`
