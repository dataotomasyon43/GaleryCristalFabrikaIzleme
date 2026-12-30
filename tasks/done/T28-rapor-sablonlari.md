---
model: sonnet
max_turns: 40
---
# Faz 8: Ready report templates

User complaint: "rapor şablonları yok". Today the Reports page template list is empty until the user saves a filter preset (IReportTemplateStore / ReportTemplateStore, ReportsViewModel).

## Files
- ReportsViewModel.cs, ReportsView.xaml, ReportTemplateStore.cs, ReportService (Reporting), PDF/Excel export code

## Do
1. Built-in ready templates, always listed first and marked "Hazır" (cannot be deleted/overwritten; user may "Kopyala" to make an editable copy): Günlük enerji raporu, Vardiya raporu, Haftalık enerji özeti, Aylık enerji ve maliyet raporu, Üretim ve ton başına enerji raporu, Alarm ve duruş özeti. Each = report type + date range rule (bugün, dün, son vardiya, bu hafta, geçen ay...) + which machines (all by default) + columns/sections. Use only report types/data that already exist in ReportService; if one is impossible with existing data, leave it out and say so in Result.
2. Selecting a template fills the filters (dates computed from the rule at selection time) and one click produces preview/PDF/Excel. Template name appears as the report title in preview, PDF and Excel.
3. User templates stay as they are (save/delete), listed after the ready ones.
4. Tests: every built-in template produces a valid request; date rules give correct ranges (fixed TimeProvider); built-ins cannot be deleted.

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.


## Result (2026-12-18 15:04, sonnet)
Local build: build.ps1 ok

STATUS: SUCCESS
Files changed: src/FactoryMonitor.Reporting/BuiltInReportTemplates.cs (yeni), src/FactoryMonitor.Reporting/ReportService.cs (`ReportRequest.Title` isteğe bağlı eklendi, rapor başlığı olarak kullanılıyor), src/FactoryMonitor.App/ViewModels/ReportsViewModel.cs, src/FactoryMonitor.App/Views/ReportsView.xaml, tests/FactoryMonitor.UnitTests/BuiltInReportTemplatesTests.cs (yeni)
Build/Test: Çalıştırılmadı. Görev gereği build ve test runner'a bırakıldı. Kodu okuyarak kontrol ettim. Üç proje de SDK-style olduğu için `<Compile Include>` gerekmiyor.
Remaining:
- **Hazır şablonlar (6):** Günlük enerji raporu, Dünkü enerji raporu, Haftalık enerji özeti, Aylık enerji ve maliyet raporu (önceki ay, fiyat tanımlıysa maliyet sütunu çıkar), Günlük gaz raporu, Çalışma ve duruş özeti (dün).
  - Listede önce çıkarlar ve "[Hazır]" etiketi taşırlar.
  - Silinemezler; "Kopyala" düzenlenebilir kullanıcı şablonu üretir.
  - Hazır şablonlarla aynı adla kullanıcı şablonu kaydedilemez.
- **Şablon seçimi:** Hazır şablon seçilince filtreler dolar, tarihler o andaki saatten hesaplanır ve tüm makineler seçilir. Şablon adı önizleme, PDF ve Excel başlığı olur. Kullanıcı şablonları aynı şekilde çalışır.
- **Dışarıda bırakılanlar:**
  - **Vardiya raporu:** ReportService'te vardiya aralığı hesabı yok. Vardiyalar Ayarlar'da tanımlı ama raporlamaya bağlı değil.
  - **Üretim ve ton başına enerji raporu:** ReportService'te üretim/ton verisi yok.
  - **Alarm ve duruş özeti:** Alarm verisi yok. Yerine mevcut duruş verisiyle "Çalışma ve duruş özeti" eklendi.
- **Doğrulanmadı:** Çalıştırılan test yok. Hazır şablon seçimi sırasında önizlemenin tek seferde yenilenmesi arayüzde denenmedi.

Numara notu: bu görev yerelde T22 olarak yapıldı (commit 391ce08). T22-T27 mobil takibe ayrıldığı için T28 oldu.
