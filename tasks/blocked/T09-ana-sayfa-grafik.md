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


## BLOCKED (2026-12-15 17:16)
I couldn't run the verify command (`build.ps1`) because the tool permissions blocked it. This session has no way to approve it.
The previous attempt's code is in the working tree, and I haven't changed it. From reading `git diff`, it looks complete, but it hasn't been compiled or tested.
- **ViewModel (`PageViewModels.cs`):**
  - `DashboardViewModel` now takes `ConsumptionService`, `TimeProvider` and a logger.
  - `ActivateAsync` loads the charts.
  - `Update` reloads them at most every 5 minutes, in the background, so the 2 s refresh isn't blocked.
  - It builds two series: all machines summed per hour for the last 24 hours, and one column per machine for today.
- **Wiring (`MainViewModel.cs`):** The constructor change is applied. It receives `ConsumptionService`, `TimeProvider` and `ILogger<DashboardViewModel>`, and passes them to `DashboardViewModel`.
- **View (`DashboardView.xaml`):** Two `Panel` borders sit side by side under the machine cards. They are "Son 24 saat elektrik" and "Makinelere göre bugün", and both show "Geçmiş veri birikiyor." when empty.
I didn't check that `ConsumptionService`, `TimeProvider` and `ILogger<DashboardViewModel>` are registered in DI. I also didn't check that the `c:` XAML namespace is declared in `DashboardView.xaml`. The build should reveal a missing namespace. A missing DI registration would only show when the app starts.
To finish, run `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` in `D:\Github\MYG.FactoryMonitor`, or approve it for me to run. Whether the charts render correctly in the running app is not verified.
STATUS: BLOCKED
Files changed: src/FactoryMonitor.App/ViewModels/MainViewModel.cs, src/FactoryMonitor.App/ViewModels/PageViewModels.cs, src/FactoryMonitor.App/Views/DashboardView.xaml (all from the previous attempt; none changed this session)
Build/Test: `build.ps1` not run. Every attempt to run it was denied by permissions.
Remaining: Run `build.ps1` and fix any compile errors. If `c:` is not declared in `DashboardView.xaml`, add it. Check the DI registrations.
