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
