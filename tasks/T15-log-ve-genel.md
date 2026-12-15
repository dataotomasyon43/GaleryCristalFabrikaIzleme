---
model: haiku
max_turns: 15
---
# Log page and general settings

## Files
- SettingsViewModels.cs (`Planned("Loglar"...)`, `Planned("Genel ayarlar"...)`), ShiftDefinition entity
- src/FactoryMonitor.Infrastructure/Logging/ (log file names)

## Do
1. "Loglar": choose app or collector, level filter (Tümü, Uyarı ve hata), search box, last 1000 lines read with FileShare.ReadWrite, "Klasörü aç".
2. "Genel ayarlar": edit ShiftDefinition rows (Ad, Başlangıç, Bitiş, HH:mm). Overlap is an error, passing midnight is allowed. Seed nothing.
3. Add both pages to installer/smoke-test.ps1.

## Accept
- Validation unit test for overlap and midnight.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`
