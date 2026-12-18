---
model: haiku
max_turns: 15
---
# Print and PDF of reports

## Files
- Reporting/ReportModel.cs, App ReportsViewModel/View (T10)

## Do
1. App/Services/ReportPrinter.cs: build a FixedDocument (A4, white page, dark text, repeating table header, page numbers, company text) from ReportModel.
2. Button "Yazdır veya PDF": window with DocumentViewer as preview; its print button opens the Windows print dialog, where "Microsoft Print to PDF" creates the PDF. No new package.
3. Landscape when there are more than 6 columns.

## Accept
- 200 rows are split over pages without cutting a row (test the pure paging function in Reporting).
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 17:23)
Kod tamam görünüyor, ama build ve testleri çalıştıramadım. Bu oturum `build.ps1` ve `dotnet build` çağrılarına izin vermedi (iç içe PowerShell ve çoklu işlem reddedildi). İçeriği elle inceledim, derleyip çalıştırmadım.
- **Önceki denemeden kalanlar:** Dosyaların hepsi mevcut ve eksiksiz.
  - `ReportPrinter` A4 beyaz sayfa, koyu metin, her sayfada tekrarlayan tablo başlığı, sayfa numarası ve firma metniyle `FixedDocument` üretiyor. 6'dan fazla sütunda yatay sayfa kullanıyor.
  - `ReportPreviewWindow` içinde `DocumentViewer` var; yazdır düğmesi Windows yazdırma penceresini açar, PDF'i oradan "Microsoft Print to PDF" ile alırsınız.
  - `ReportsView.xaml`'daki "Yazdır veya PDF" düğmesi `PrintCommand`'a bağlı, `IReportPreviewer` DI'a kayıtlı.
  - `ReportPaging.Split` saf bir fonksiyon, satırı bölmüyor.
- **Testler:** `ReportPagingTests` 200 satırı 44/50/50/50/6 olarak bölmeyi, sığmayan satırın sonraki sayfaya geçmesini, sayfadan uzun satırı, boş raporu ve geçersiz kapasiteyi kapsıyor. Beklenen değerleri elle hesapladım, çalıştırmadım.
- **.csproj:** Projeler SDK tarzı (`Sdk=` var), yeni `.cs` dosyaları için `<Compile Include>` gerekmiyor.
- **Yazdırma çıktısı:** Gerçek yazıcıda ve PDF'te nasıl göründüğü donanimda dogrulanmadi.
Sizin çalıştırmanız gereken komut: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`
STATUS: BLOCKED
Files changed: src/FactoryMonitor.App/App.xaml.cs, src/FactoryMonitor.App/ViewModels/ReportsViewModel.cs, src/FactoryMonitor.App/Views/ReportsView.xaml, src/FactoryMonitor.App/Services/ReportPreviewer.cs, src/FactoryMonitor.App/Services/ReportPrinter.cs, src/FactoryMonitor.App/Views/ReportPreviewWindow.xaml, src/FactoryMonitor.App/Views/ReportPreviewWindow.xaml.cs, src/FactoryMonitor.Reporting/ReportCellFormat.cs, src/FactoryMonitor.Reporting/ReportPaging.cs, tests/FactoryMonitor.UnitTests/ReportPagingTests.cs (bu oturumda yeni değişiklik yapmadım; hepsi önceki denemeden kalma)
Build/Test: build.ps1 ve dotnet build izin nedeniyle çalıştırılamadı; yalnızca kod incelemesi yapıldı.
Remaining: build.ps1'i sahibi çalıştırmalı; yazdırma önizlemesi ve PDF çıktısı donanimda dogrulanmadi.
