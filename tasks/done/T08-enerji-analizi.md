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


## BLOCKED (2026-12-15 17:15)
- **XAML:** `DataGridRow` için tanımlı stil olmadığından `BasedOn` kaldırıldı.
- **EF sorgusu:** `AggregateBase` üzerinden yazılan sorgu EF'te sorun çıkarabilirdi, bu yüzden generic yardımcıya taşındı.
- **Servis:** `GetAsync`, saatlik adımda saatlik, diğer adımlarda günlük satırlardan toplar. Hafta, ay ve yıl için `FactoryCalendar.Istanbul` kullanır. Başlamamış (gelecek) günler listelenmez. Kapsam, bugüne kadar beklenen süreye göre hesaplanır.
- **Sayfa:** İstenen araç çubuğu, `ChartView` ve toplam satırlı DataGrid eklendi. Aralık metni gösteriliyor. Kapsam 0,95'in altına düşünce uyarı çıkıyor. Seçili makine yoksa veya saatlik görünüm 31 günü aşarsa sayfa uyarı metni gösteriyor.
- **Smoke test:** `installer/smoke-test.ps1` sayfayı açıp aralık metninin göründüğünü kontrol ediyor.
- **Test:** `ConsumptionServiceTests.cs` içinde dört test var. Aylık toplamın günlerin toplamına eşitliği bunlardan biri. Henüz çalıştırılmadı.
Görsel olarak doğrulanmadı: `DatePicker` için temada stil yok, koyu temada varsayılan görünümle çıkabilir.
Elle yapılacak: uygun SDK ile (10.0.100 kurun ya da `global.json`'u 11'e uyarlayın) `build.ps1`'i çalıştırın. Derleme hatası çıkarsa bana verin.
Çıktıda iki değişiklik daha var:
- `IHistoryStore.GetAggregatesAsync` ile `AggregateRow`/`AggregateLevel` eklendi.
- `FactoryCalendar`'a `Year` ve `LocalDay` eklendi.
STATUS: BLOCKED
Files changed: src/FactoryMonitor.Application/History/ConsumptionService.cs, src/FactoryMonitor.Application/ApplicationServices.cs, src/FactoryMonitor.Core/Models/AggregateRow.cs, src/FactoryMonitor.Core/Interfaces/IHistoryStore.cs, src/FactoryMonitor.Core/Time/FactoryCalendar.cs, src/FactoryMonitor.Infrastructure/Repositories/HistoryStore.cs, src/FactoryMonitor.App/ViewModels/EnergyAnalysisViewModel.cs, src/FactoryMonitor.App/ViewModels/MainViewModel.cs, src/FactoryMonitor.App/Views/EnergyAnalysisView.xaml, src/FactoryMonitor.App/Views/EnergyAnalysisView.xaml.cs, src/FactoryMonitor.App/Views/MainWindow.xaml, src/FactoryMonitor.App/App.xaml.cs, src/FactoryMonitor.App/Themes/Charts.xaml, installer/smoke-test.ps1, tests/FactoryMonitor.IntegrationTests/ConsumptionServiceTests.cs
Build/Test: `build.ps1` onay istediği için çalıştırılamadı. `dotnet build MYG.FactoryMonitor.slnx` SDK 10.0.100 bulunamadığı için başarısız oldu (yalnızca 11.0.101 kurulu). Derleme ve testler çalıştırılmadı. Yeni testler ve smoke-test eklemesi (UI) donanimda dogrulanmadi.
Remaining: SDK 10.0.100 kurulup `build.ps1` çalıştırılmalı, derleme hataları varsa düzeltilmeli. Koyu temada `DatePicker` görünümü bakılmalı.
