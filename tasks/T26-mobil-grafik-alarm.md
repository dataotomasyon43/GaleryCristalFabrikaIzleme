---
model: sonnet
max_turns: 40
---
# Faz 11: Daily chart and active alarms on the phone

Read docs/MOBIL.md first. Needs T23 and T25.

## Do
1. "Tüketim" page: last 30 days from /daily, electricity / gas switch, all machines or one machine. Plain SVG bars, tap shows date and value. Days with coverage below 100 are hatched with the note "eksik veri"; missing days are empty, not zero. Today is marked "devam ediyor". Total under the chart.
2. "Alarmlar" page: active alarms from /alarms, newest first: severity (text and icon), machine, message, time. Count badge on the tab. Empty: "Aktif alarm yok". No acknowledge button: the phone is read-only.
3. Hide a tab when `/live/features/daily` or `/live/features/alarms` is false. An absent /alarms node with the feature on means "Aktif alarm yok".
4. While data is stale (see T25), keep the same banner on both pages.

## Build
Do NOT run build.ps1, dotnet or npm yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish. The repo is PUBLIC: never commit passwords, e-mails, UIDs or service account keys.
