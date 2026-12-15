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
