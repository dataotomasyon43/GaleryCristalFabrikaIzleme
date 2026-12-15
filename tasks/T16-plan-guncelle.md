---
model: haiku
max_turns: 8
---
# Update docs

## Files
- docs/CLAUDE_DEVELOPMENT_PLAN.md, README.md, tasks/done/*.md (only the `## Result` blocks)

## Do
1. Mark phases done only when their task is in tasks/done. Phases: 5 = T09, 6 = T01, 7 = T02-T06, 8 = T10-T11, 9 = T08, T12, T13, T15, 10 = T14.
2. Add a "Kalanlar" list: production tonnage and energy per ton (register address needed), cost, users and roles, dashboard layout editor, long running test.
3. README: one line per new page under the feature list. Turkish, short.

## Accept
- No claim that is not backed by a Result block.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`
