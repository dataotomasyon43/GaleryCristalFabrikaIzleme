---
model: sonnet
max_turns: 50
---
# Faz 9: Users and roles

## Files
- SettingsPasswordViewModels.cs, SettingsLockView.xaml, ISettingsPassword and its implementation, SettingsViewModels.cs, BrandingSettingsViewModel, Infrastructure database (EF Core SQLite, migrations pattern used in the project)

## Do
1. Users table: name, role (Yonetici, Operator), password hash (PBKDF2 like the existing settings password), active flag.
2. Migration of the existing settings password: on first start, if no users exist and a settings password exists, create user "yonetici" (role Yonetici) with that password hash. If neither exists, settings stay open as today until a user is added.
3. Settings lock: ask user name + password. Operator can open machine/PLC/alarm/screen settings; Branding (marka) and Users pages only for Yonetici (hidden for Operator).
4. "Kullanıcılar" settings page (Yonetici only): list, add, change password, deactivate. The last active Yonetici cannot be deactivated or demoted.
5. Tests: password migration, last-admin rule, role check for branding.

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.
