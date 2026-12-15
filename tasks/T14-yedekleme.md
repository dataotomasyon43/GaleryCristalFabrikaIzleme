---
model: haiku
max_turns: 15
---
# Automatic backup

## Files
- BackupHistory entity, HistoryWorker (pattern), InfrastructureServices.DataDirectory
- SettingsViewModels.cs (replace `Planned("Yedekleme"...)`), DataStorageView.xaml (pattern)

## Do
1. Infrastructure/Database/BackupService.cs: `VACUUM INTO` a file <data>/backup/factory-monitor-yyyyMMdd-HHmm.db, then open it and run `PRAGMA integrity_check`; write BackupHistory; keep the newest 14 files.
2. Background/BackupWorker.cs: once a day after 03:00 local time, or 10 minutes after start if the last backup is older than 24 h.
3. Settings page: last backups (time, size, result), "Şimdi yedekle", "Klasörü aç". Restore is NOT automated; show the text: "Geri yüklemek için programı ve veri toplamayı kapatıp yedek dosyasını veri klasörüne factory-monitor.db adıyla kopyalayın."
4. Integration test: backup opens and has the machines.

## Accept
- A failed backup never deletes old ones.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`
