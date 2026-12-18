---
model: sonnet
max_turns: 40
---
# Faz 5: Home page KPI layout editor

## Files
- DashboardViewModel (PageViewModels.cs), home page view (KPI cards), Settings (ScreenSettingsViewModel as pattern), settings store

## Do
1. Settings "Ana sayfa düzeni": list of the existing home KPI cards with a visible checkbox and up/down buttons for order. Stored with the existing settings mechanism; default = current layout.
2. Home page builds its KPI cards from this list (hidden cards not created, order respected). Changes apply when returning to the home page, no restart.
3. Tests: default layout equals the current card list; order/visibility round-trip.

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.
