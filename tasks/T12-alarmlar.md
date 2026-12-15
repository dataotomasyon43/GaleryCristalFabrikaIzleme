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
