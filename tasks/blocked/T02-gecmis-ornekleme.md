---
model: sonnet
max_turns: 30
---
# Record minute samples in the collector

## Files
- src/FactoryMonitor.Core/Entities/HistoryEntities.cs (EnergySample, GasSample, TagSample), Enums
- src/FactoryMonitor.Background/HeartbeatWorker.cs (pattern), Program.cs
- src/FactoryMonitor.Application/Services/DashboardService.cs (`MaxValueAge` = 15 s)
- src/FactoryMonitor.Infrastructure/Repositories/ScreenStore.cs (pattern), InfrastructureServices.cs, Database/Configurations/HistoryConfigurations.cs

## Do
1. Core/Interfaces/IHistoryStore.cs + Infrastructure/Repositories/HistoryStore.cs: `WriteSamplesAsync(DateTime minuteUtc, ct)` and `DeleteOldAsync(DateTime beforeUtc, ct)`.
2. WriteSamples, from LiveValues joined with mappings: one EnergySample per machine having an energy mapping (Total, ActivePower, CurrentAverage), one GasSample per machine having a gas Total mapping, one TagSample per active tag that is used by a Trend widget of a published layout OR belongs to a machine connection (not bool). A live value older than 15 s or not Good is stored as null with its real quality, never as a number. Copy IsSimulated. Same minute twice must not fail (skip existing).
3. Background/HistoryWorker.cs: wait for DatabaseReadiness, run at each full minute; once a day delete TagSamples older than 90 days and Energy/Gas samples older than 400 days. An exception is logged and the loop continues.
4. Integration tests: good value stored, stale value stored as null, second call same minute ok, old rows deleted.

## Accept
- No schema change unless strictly needed.
- Worker registered in Program.cs.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 17:01)
- **`IHistoryStore` / `HistoryStore`:**
  - `WriteSamplesAsync`, anlık değerleri mapping'lerle birleştirip makine başına bir `EnergySample` yazar. Bunun için Total, ActivePower ve CurrentAverage kullanılır.
  - Gaz mapping'i olan makine için bir `GasSample`, kapsama giren her aktif, bool olmayan tag için bir `TagSample` yazılır. Kapsam: yayınlanmış bir layout'taki Trend widget'ının tag'i veya Machine rolündeki bağlantıya ait tag.
  - 15 saniyeden eski ya da Good olmayan değer null yazılır, kalitesi gerçek haliyle kalır. `IsSimulated` kopyalanır. O dakikada zaten var olan satırlar atlanır.
- **`HistoryWorker`:** `DatabaseReadiness`'i bekler, her tam dakikada çalışır. Günde bir kez silme yapar. Hatayı loglar ve döngü devam eder. `Program.cs` içinde kayıtlı, `HistoryStore` da `InfrastructureServices.cs` içinde.
- **`HistoryStoreTests.cs`:** istenen dört test var (iyi değer, bayat değer, aynı dakika iki kez, eski satır silme).
Görev metninden iki sapma var:
- **`DeleteOldAsync`:** tek tarih yerine iki sınır alır: `DeleteOldAsync(tagBeforeUtc, energyGasBeforeUtc, ct)`. Tag için 90 gün, enerji/gaz için 400 gün olduğundan tek parametre yetmedi.
- **Bayatlık yaşı:** `minuteUtc` ile `ReadAtUtc` farkından hesaplanır, `UtcNow` kullanılmaz. Böylece testler belirli bir zamana bağlı kalır.
Trend widget için yalnızca widget'ın `TagId` alanına baktım. `Rows` gibi çoklu tag özellikleri kapsam dışı.
Şema değişmedi. Projeler SDK stilinde olduğu için `Compile Include` gerekmedi.
STATUS: BLOCKED
Files changed: src/FactoryMonitor.Core/Interfaces/IHistoryStore.cs, src/FactoryMonitor.Infrastructure/Repositories/HistoryStore.cs, src/FactoryMonitor.Infrastructure/InfrastructureServices.cs, src/FactoryMonitor.Background/HistoryWorker.cs, src/FactoryMonitor.Background/Program.cs, tests/FactoryMonitor.IntegrationTests/HistoryStoreTests.cs
Build/Test: `build.ps1` ve `dotnet test` çalıştırma izni verilmediği için çalıştırılamadı. Derleme ve test sonucu doğrulanmadı.
Remaining: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` sahibi tarafından çalıştırılmalı. Derleme hatası çıkarsa en olası yer `HistoryStore.cs` içindeki EF sorguları. Gerçek PLC ile doğrulama yapılmadı (donanimda dogrulanmadi).
