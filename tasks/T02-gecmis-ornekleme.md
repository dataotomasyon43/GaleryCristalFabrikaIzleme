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
