---
model: sonnet
max_turns: 40
---
# Faz 9: Energy cost

## Files
- Settings view models (SettingsViewModels.cs, GeneralSettingsViewModel.cs as pattern), configuration/settings store
- Application consumption service used by EnergyAnalysisViewModel, Reporting ReportService/ReportCatalog

## Do
1. Settings "Maliyet" section (under Genel or its own settings page): electricity unit price (TL/kWh), gas unit price (TL/m³), currency text default "TL". Stored with the existing settings mechanism. Empty/0 means cost is not shown.
2. Energy Analysis page: when a price is set, add "Maliyet" columns (electricity, gas, total) to the grid and a total cost line in the summary. Formula: consumption × unit price; no price history (one current price), say so in a small hint text: "Güncel birim fiyatla hesaplanır."
3. Reports: add cost columns to the consumption reports when a price is set (Excel and PDF use the same ReportModel).
4. Unit tests for the cost calculation (null consumption → null cost, price 0 → no cost column).

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.
