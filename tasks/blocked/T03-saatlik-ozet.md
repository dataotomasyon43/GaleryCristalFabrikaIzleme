---
model: sonnet
max_turns: 30
---
# Hourly and daily aggregates from counters

## Files
- src/FactoryMonitor.Core/Entities/AggregateEntities.cs, Enums (AggregateMetric, AggregateSource)
- IHistoryStore/HistoryStore and HistoryWorker from T02
- src/FactoryMonitor.Core/Time/FactoryCalendar.cs

## Do
1. Application/History/CounterMath.cs (pure, static): consumption of a period from ordered (time, value, simulated) samples = sum of positive differences between consecutive valid samples of the same kind. A negative difference means counter reset or Int32 overflow: count the new value as consumption only if it is smaller than 5 % of the previous value, otherwise ignore that step. Also return coverage 0-1 (minutes with valid samples / minutes in period).
2. HistoryStore.RebuildHourAsync(Period hour) writes HourlyAggregate (Source PcComputed) for ElectricityKwh and GasM3 per machine; include the last sample before the hour as start point. RebuildDayAsync sums hours using FactoryCalendar.Istanbul.Day. Upsert, do not duplicate.
3. HistoryWorker: after each minute rebuild current hour; when an hour closes rebuild it once more and its day. On start rebuild the last 48 hours.
4. Simulated samples never enter aggregates.
5. Unit tests for CounterMath (normal, gap, reset, overflow, empty), one integration test.

## Accept
- Re-running gives identical rows.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 17:03)
STATUS: BLOCKED
Files changed: src/FactoryMonitor.Application/History/CounterMath.cs (new), src/FactoryMonitor.Core/Interfaces/IHistoryStore.cs, src/FactoryMonitor.Infrastructure/Repositories/HistoryStore.cs, src/FactoryMonitor.Background/HistoryWorker.cs, tests/FactoryMonitor.UnitTests/CounterMathTests.cs (new), tests/FactoryMonitor.IntegrationTests/HistoryStoreTests.cs
Build/Test: `build.ps1` was not run. Both the direct call and the nested `powershell` call were refused for approval in this session. The build and tests are unverified, so the Accept criteria are not confirmed. The projects are SDK-style, so no `Compile Include` was needed.
Remaining:
- Someone with approval must run `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`. The most likely compile risk is the EF projection `new Row(...)` in `HistoryStore.cs`, which is a private record.
- **What is written:**
  - `CounterMath` (reset rule at 5 %, coverage 0-1).
  - `RebuildHourAsync` and `RebuildDayAsync` (idempotent upsert, `Source` = PcComputed).
  - `HistoryWorker` calls: rebuild the current hour every minute, rebuild the closed hour and its day at the top of the hour, and rebuild the last 48 hours at start.
  - 7 `CounterMath` unit tests and 1 integration test that rebuilds twice, checks the row counts, and includes a simulated outlier.
- **Simulated samples:** they are excluded in the DB query, and `CounterMath` also never differences samples of different kinds.
- **Zero-coverage hours:** no new row is created for an hour with no valid sample unless a row already exists.
- **Day totals:** a day's total only includes closed hours, because the day is rebuilt only when an hour closes.
- **Hardware:** nothing was checked against a real PLC (donanimda dogrulanmadi).
