---
model: sonnet
max_turns: 28
---
# Machine start/stop events and run time

## Files
- HistoryEntities.cs (MachineEvent), MachineEventType enum, HistoryWorker, HistoryStore
- src/FactoryMonitor.Application/Services/DashboardService.cs (RunState rule)

## Do
1. Background/MachineEventWorker.cs: every 5 s read IDashboardService snapshot (register Application services in Background Program.cs if missing). Write a MachineEvent only when RunState changes between Running and Stopped and the new state held for 2 consecutive reads. Unknown is recorded as its own event so run time is not counted while data is missing (add enum value if needed; enums are text, no migration).
2. Application/History/RunTimeMath.cs (pure): running and stopped seconds and number of stops for a Period from events + the state before the period.
3. HistoryStore: GetMachineEventsAsync(machineId?, from, to), GetLastEventAsync(machineId).
4. Write RunSeconds into the hourly/daily aggregates.
5. Unit tests for RunTimeMath.

## Accept
- Service restart does not create a duplicate event.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 17:07)
1. `global.json` .NET 10.0.100 SDK'sını sabitliyor (`rollForward: latestFeature`), makinede ise yalnızca **11.0.101** kurulu. `dotnet build` "A compatible .NET SDK was not found" hatasıyla duruyor. `build.ps1` de aynı nedenle exit 2 ile `.NET 10 SDK yok` verecektir.
2. `build.ps1` ve geçici bir kopyada derleme denemesi bu oturumda onay istedi, onay gelmedi.
Önceki denemenin kodunu kontrol ettim:
- **Tür ve imzalar:** `MachineSnapshot.Machine.Id`, `RunState`, `HasSimulatedData`, `AggregateMetric.RunSeconds`, `CounterResult`, `Period`, `DatabaseReadiness.WaitAsync` ve `UpsertAsync` imzası koddakiyle uyuşuyor.
- **DI kaydı:** `IDashboardService` ile `TimeProvider`, `AddFactoryMonitorApplication()` ile geliyor. `IMonitorStore` ve `IHistoryStore` Infrastructure'da kayıtlı.
- **Proje referansı:** Background projesi Application'a Infrastructure üzerinden dolaylı olarak erişiyor.
- **Başka implementasyon:** `IHistoryStore`'u uygulayan başka sınıf yok, yeni metotlar başka bir şeyi kırmıyor.
- **Günlük özet:** `RebuildDayAsync` tüm metrikleri grupladığı için `RunSeconds` günlük özete de otomatik giriyor.
- **Restart:** worker son olayı veritabanından okuyor, durum aynıysa olay yazmıyor. Bunun için `Restart_with_same_recorded_state_makes_no_event` testi var, ama testler çalıştırılmadı.
Tek değişikliğim testlerde oldu. `RunTimeMathTests.cs` içinde iki assert, xUnit'te tür çıkarımı ya da overload belirsizliği yüzünden derlenmeyebilirdi: biri tuple ile, biri nullable tuple ile karşılaştırıyordu. Bunları ayrı ayrı `Assert.Equal` çağrılarına böldüm.
Devam için ya .NET 10 SDK kurulmalı ya da `global.json` .NET 11'e çekilmeli. İkisi de senin kararın.
STATUS: BLOCKED
Files changed: src/FactoryMonitor.Application/History/RunTimeMath.cs (yeni), src/FactoryMonitor.Background/MachineEventWorker.cs (yeni), src/FactoryMonitor.Background/Program.cs, src/FactoryMonitor.Core/Enums/SystemEnums.cs, src/FactoryMonitor.Core/Interfaces/IHistoryStore.cs, src/FactoryMonitor.Infrastructure/Repositories/HistoryStore.cs, tests/FactoryMonitor.UnitTests/RunTimeMathTests.cs (yeni; bu turda 2 assert sadeleştirildi)
Build/Test: `dotnet build MYG.FactoryMonitor.slnx` → başarısız: global.json 10.0.100 istiyor, yalnızca SDK 11.0.101 kurulu. `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` → onay gelmediği için çalıştırılmadı (çalışsa da aynı SDK hatasıyla exit 2 verirdi). Derleme ve 9 test doğrulanmadı.
Remaining: .NET 10 SDK kurulmalı ya da global.json güncellenmeli (sahibinin kararı), sonra `.\build.ps1` çalıştırılmalı. Gerçek veritabanında servis restart'ında olay çoğalmaması donanimda dogrulanmadi. Commit yapılmadı.
