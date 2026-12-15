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
