---
model: sonnet
max_turns: 30
---
# Alarm engine

## Files
- src/FactoryMonitor.Core/Entities/ConfigurationEntities.cs (AlarmDefinition), HistoryEntities.cs (AlarmEvent), Enums (Severity)
- Background worker pattern, LiveValues

## Do
1. Application/Alarms/AlarmEvaluator.cs (pure): given definition, reading, time and previous state decide raise/clear with delay seconds and hysteresis. Invalid or stale reading neither raises nor clears. If AlarmDefinition lacks delay or hysteresis add the columns with a migration.
2. Background/AlarmWorker.cs every 2 s writes AlarmEvent (raise, clear). Simulated values are flagged.
3. Core/Interfaces/IAlarmStore + Infrastructure AlarmStore: definitions CRUD, active alarms, history filter (machine, date, severity), acknowledge (writes AcknowledgedAtUtc and an AuditLog row).
4. Unit tests for the evaluator.

## Accept
- Restart keeps active alarms active, no duplicates.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 17:25)
- **AlarmDefinition:** `DelaySeconds` ve `Hysteresis` zaten vardı. Bu yüzden migration eklemedim.
- **AlarmEvaluator:** Saf sınıf, 4 koşulu (GreaterThan, LessThan, Equal, NotEqual) destekliyor.
  - Gecikme yalnızca raise için geçerli. Clear, histerezis aşılınca hemen olur.
  - Quality Good olmayan, NaN, null veya 15 saniyeden eski okuma ne raise ne clear eder. Bekleyen gecikme sayacı sıfırlanır.
- **AlarmWorker:** 2 saniyede bir çalışıyor ve `Program.cs`'e kayıtlı. Açık alarmları her turda veritabanından okuyor, bu yüzden yeniden başlatmada aktif alarmlar aktif kalıyor. `AlarmEvent.IsSimulated`, değerin `LiveValue.IsSimulated` bilgisinden yazılıyor. Gecikme sayacı bellekte tutuluyor ve yeniden başlatmada sıfırlanıyor.
- **IAlarmStore ve AlarmStore:** `InfrastructureServices.cs`'e kayıtlı.
  - Tanım CRUD, aktif alarmlar ve makine/tarih/önem filtreli geçmiş var.
  - Acknowledge, `AcknowledgedAtUtc` ve `AuditLog` satırını tek transaction'da yazıyor.
  - Aynı tanım için açık alarm varsa `RaiseAsync` yazmıyor, tekrar oluşmuyor. Veritabanı seviyesinde benzersiz indeks yok; bu için migration gerekir.
  - Tanım silinince geçmiş olaylar silinmiyor, yalnızca tanım bağı kopuyor.
- **Testler:** `AlarmEvaluatorTests.cs` içinde gecikme, histerezis, eşitlik koşulları ve geçersiz okuma durumları var.
STATUS: BLOCKED
Files changed: src/FactoryMonitor.Application/Alarms/AlarmEvaluator.cs, src/FactoryMonitor.Core/Interfaces/IAlarmStore.cs, src/FactoryMonitor.Infrastructure/Repositories/AlarmStore.cs, src/FactoryMonitor.Infrastructure/InfrastructureServices.cs, src/FactoryMonitor.Background/AlarmWorker.cs, src/FactoryMonitor.Background/Program.cs, tests/FactoryMonitor.UnitTests/AlarmEvaluatorTests.cs
Build/Test: `build.ps1` çalıştırılamadı (komut onayı verilemedi). Derleme ve testler doğrulanmadı.
Remaining: Sahibinin `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` çalıştırması gerekiyor. Gerçek PLC ile alarm davranışı donanimda dogrulanmadi.
