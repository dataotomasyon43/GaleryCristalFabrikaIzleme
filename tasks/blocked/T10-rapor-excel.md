---
model: sonnet
max_turns: 30
---
# Reports page with Excel export

## Files
- src/FactoryMonitor.Reporting/ (empty project), Directory.Packages.props
- ConsumptionService, RunTimeMath/HistoryStore, Branding (Core) for company text and logo
- MainViewModel.cs (replace `Planned("Raporlar"...)`)

## Do
1. Package allowed: ClosedXML (latest stable). Reporting/ReportModel.cs: title, range text, created time, company text, columns, rows, total row. Reporting/ReportCatalog.cs: ready reports for electricity and gas: last hour, today, yesterday, this/previous week, this/previous month, custom range; plus run/stop time report. Reporting/ExcelExporter.cs: formatted header, number formats, total row, frozen header, autofit, coverage warning row when data is incomplete.
2. ReportsViewModel/View: report list left, machine filter, date range for the custom one, preview DataGrid, "Excel'e aktar" with SaveFileDialog.
3. Saved templates: ReportTemplate entity (DefinitionJson = report key + filters); save, load, delete.
4. Test: exporter output opened again with ClosedXML has the expected total.
5. Add the page to installer/smoke-test.ps1.

## Accept
- Period borders are printed in the report.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 17:20)
- Yeni: `tests/FactoryMonitor.UnitTests/ExcelExporterTests.cs`
- Değişen: `Reporting.csproj`, `Directory.Packages.props`, `InfrastructureServices.cs`, `App.xaml.cs`, `App.csproj`, `MainViewModel.cs`, `MainWindow.xaml`, `UnitTests.csproj`, `installer/smoke-test.ps1`
Build/Test:
- `build.ps1` çalıştırılamadı. Nested PowerShell onay istedi ve bu oturum etkileşimsiz.
- Derleme zaten engelliydi: `global.json` SDK 10.0.100 istiyor, makinede yalnızca 11.0.101 var (T08 notunda da aynı). Hiçbir kod derlenmedi, testler çalışmadı.
- ClosedXML sürümünü NuGet'ten doğrulayamadım, ağ ve WebSearch izni verilmedi. `0.105.0` yazdım, bu bilgi doğrulanmadı. Paket önbellekte de yok.
- Ekran, Excel görünümü (logo konumu, sütun genişliği) ve smoke-test eklemesi donanimda dogrulanmadi.
Remaining:
- SDK 10.0.100'ü kurun ve `build.ps1` çalıştırın. ClosedXML sürümünü NuGet'ten kontrol edin, gerekirse `Directory.Packages.props`'ta güncelleyin. Derleme hatası çıkarsa bana verin.
- Kararlar:
  - "Son saat" = tamamlanan son saat, çünkü saatlik özetler saat başına hizalı.
  - Çalışma/duruş süresi hesap anına kadar yapılır, gelecek süre sayılmaz.
  - Şablon için migration gerekmedi: `ReportTemplate` entity'si zaten vardı.
- Dönem sınırları Excel'de "Dönem (bitiş hariç): …" satırı olarak, ekranda da aynı metinle yazılıyor (kabul kriteri).
- Testlerde `ReportTemplateStore` için entegrasyon testi yok. Exporter toplamı, dondurulmuş başlık, uyarı satırı, katalog sınırları ve şablon JSON'u unit test ile kapsandı.
