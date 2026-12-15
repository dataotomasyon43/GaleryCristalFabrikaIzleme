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
