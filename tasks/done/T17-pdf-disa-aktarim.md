---
model: sonnet
max_turns: 40
---
# Faz 8: PDF export for reports

## Files
- src/FactoryMonitor.Reporting (ReportModel.cs, ReportService.cs, ExcelExporter.cs as pattern), Directory.Packages.props
- src/FactoryMonitor.App/ViewModels (reports page view model), Services/ReportFileSaver.cs, Services/ReportPrinter.cs

## Do
1. Add PdfSharp-MigraDoc (MIT, newest stable 6.x) via Directory.Packages.props and Reporting.csproj.
2. New PdfExporter in Reporting: same ReportModel as ExcelExporter → A4 PDF: logo + title + period header, table with header row repeated on each page, totals row, page numbers "Sayfa x / y". Landscape when the table has more than 6 columns. Turkish characters must render (use a font that has them, e.g. Segoe UI / Arial via a font resolver for Windows fonts).
3. Reports page: "PDF olarak kaydet" button next to the Excel button, using ReportFileSaver with .pdf filter.
4. Unit test: PdfExporter produces a non-empty file starting with %PDF for a 2-page report.

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.


## Result (2026-12-18 14:34, opus)
Local build: build.ps1 ok

Build hatası düzeltildi. Neden: PDFsharp-MigraDoc 6.2.1, güvenlik açığı bilinen `System.Security.Cryptography.Pkcs` 8.0.1 sürümünü dolaylı olarak getiriyor. Proje uyarıları hata saydığı için NU1902/NU1903 build'i durduruyordu.
Çözüm: Pkcs paketini Reporting projesinde doğrudan referans verip yamalı 10.0.15 sürümüne sabitledim.
- Bu sürüm yerel NuGet önbelleğinde var, `net10.0` hedefini destekliyor.
- `$(Ms)` (10.0.16) yerine 10.0.15'i seçtim. Bu paketin 10.0.16 sürümünün yayınlandığını doğrulayamadım.
- UnitTests projesi Reporting'e ProjectReference ile bağlı. Sabitlenen sürüm oraya da geçer, bu yüzden test projesine ayrıca bir şey eklemedim.
STATUS: SUCCESS
Files changed: Directory.Packages.props, src/FactoryMonitor.Reporting/FactoryMonitor.Reporting.csproj
Build/Test: Çalıştırılmadı (görev kuralı gereği build/test'i runner yapacak)
Remaining: none
