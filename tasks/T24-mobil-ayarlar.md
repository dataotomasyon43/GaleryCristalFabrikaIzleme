---
model: sonnet
max_turns: 50
---
# Faz 11: Ayarlar > Mobil page

Read docs/MOBIL.md first. Needs T23 (IMobileSettingsStore, selection keys, status keys).

## Files
- Pattern: HomeLayoutSettingsViewModel + HomeLayoutSettingsView, SettingsViewModels.cs (Sections), SettingsView.xaml, App.xaml.cs
- PasswordBinding.cs for the password box
- RawReadWorker.cs + collector_commands for the test button

## Do
1. New section "Mobil" (icon Smartphone), adminOnly: true.
2. Connection: enable switch, API key, database URL (https only), publisher e-mail, password. The stored password is never shown; the box is empty with the hint "Kayıtlı. Değiştirmek için yeni şifre yazın."
3. Status line: last successful send, last error.
4. "Bağlantıyı dene": goes through collector_commands so the test uses the collector's own network identity and proxy. Extend the command with a kind; commands without a kind keep working as raw PLC reads. The password is not written to the command row: the test uses the saved settings, so save first.
5. Data selection: left list "Fabrika geneli" + active machines, right a checkbox list. Metrics come from MetricCatalog, machine tags from IMonitorStore.GetMachineTagsAsync. A metric without a mapping is grey and disabled with the tooltip "PLC adresi tanımlı değil". Gas only when HasGasMeter. Global checkboxes: "Günlük tüketim grafiği", "Aktif alarmlar", "Simülasyon verisini de gönder".
6. Buttons: "Bu seçimi bütün makinelere uygula" (metrics only, not tags), "Varsayılana dön", "Kaydet".
7. When the user turns mobile off, ask: "Buluttaki veriler silinecek. Mobil yayın kapatılsın mı?"
8. Store only differences from the default. Tests for the view model: defaults, save only differences, apply to all.

## Build
Do NOT run build.ps1, dotnet or npm yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish. The repo is PUBLIC: never commit passwords, e-mails, UIDs or service account keys.
