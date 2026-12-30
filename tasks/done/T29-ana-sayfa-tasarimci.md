---
model: opus
max_turns: 60
---
# Faz 5: Home page edited in the screen designer

User request: home page layout must be edited in the screen designer (DesignerWindow / DesignerViewModel): drag to move, resize, add, remove. T21's checkbox + up/down list (HomeLayoutSettingsView) is not enough.

## Files
- DesignerWindow.xaml(.cs), DesignerViewModel.cs, ScreenService, home page view + DashboardViewModel (PageViewModels.cs), HomeLayoutSettingsView, T21 home layout store

## Do
1. Designer gets a "Ana sayfa" target next to machine screens. Palette for it: every home KPI card, the home charts (energy/power trend etc. that exist today), machine status tiles, text/label, plus the existing designer elements that make sense. Elements bind to existing data sources only.
2. Free placement on the canvas: drag to move, resize handles, add from palette, delete (Delete key + button), snap to grid, undo if the designer already has it. Save / Yayınla like machine screens.
3. Home page renders the published home screen. If none published, it renders a default layout generated from the current home page (so nothing changes for existing installs). "Varsayılana dön" button in the designer.
4. Settings "Ana sayfa düzeni" becomes a button "Ana sayfayı düzenle" that opens the designer on the home target (keep T21 store only as migration source for the default: hidden cards hidden, order respected). Header/home page may also get an edit button visible only to roles allowed by T20 (yönetici).
5. Tests: default home layout contains all current cards; save/load round-trip; migration from T21 settings.

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.

## Sonuç
STATUS: SUCCESS. 30.12.2026 build.ps1 ile derleme ve bütün testler geçti; ekranda görsel kontrol yapılmadı.
Numara notu: bu görev yerelde T23 olarak yapıldı (commit fdd03f1). T22-T27 mobil takibe ayrıldığı için T29 oldu.
