---
model: opus
max_turns: 60
---
# Faz 11: MobilePublishWorker in the collector

Read docs/MOBIL.md first. The publisher lives in FactoryMonitor.Background so phones stay live while the WPF window is closed.

## Files
- Pattern: Background/HistoryWorker.cs, AlarmWorker.cs (DatabaseReadiness, PeriodicTimer, TimeProvider), Background/Program.cs
- Data: Application IDashboardService, ConsumptionService; Core IAlarmStore; MetricCatalog for Turkish titles
- Storage pattern: HomeLayoutStore (one key in SystemSettings), InfrastructureServices

## Do
1. Core/Models/MobileSettings.cs: Enabled (default false), ApiKey, DatabaseUrl, Email, IncludeSimulated (default false), and Selection = map of key -> bool that stores ONLY what the user changed. A missing key means the default from docs/MOBIL.md, so new machines work without editing. Stable keys: `f:e:ActivePower`, `f:g:Today`, `f:running`, `m:<machineId>:e:Today`, `m:<machineId>:g:Today`, `m:<machineId>:tag:<tagId>`, `m:<machineId>:p:ton|kwhPerTon|run|stop`, `daily`, `alarms`.
2. Core/Interfaces/IMobileSettingsStore.cs + Infrastructure store. Password is saved separately, encrypted with DPAPI (ProtectedData, DataProtectionScope.LocalMachine: the UI runs as the user, the service as LocalSystem). Add the package to Directory.Packages.props with version $(Ms) if needed. Loading must not throw when decryption fails (backup moved to another PC): treat as "password missing".
3. Application/Mobile/MobilePayloadBuilder.cs: pure function (FactorySnapshot + selection + aggregates + alarms -> payload). No HTTP here. Each value has key, title, value, unit, decimals, quality. value is null unless Reading.IsValid. With IncludeSimulated=false simulated readings are left out, AND a machine whose run state comes from simulated data is sent as "unknown". Simulated alarms and aggregates are left out too. Include `features: { daily, alarms }` (what is ticked). Factory totals and the running count must follow the same rule. HTTP(S) DatabaseUrl validation: only https.
4. Background/Mobile/FirebaseClient.cs: plain HttpClient, no SDK. Sign in with `https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key=`, refresh with `https://securetoken.googleapis.com/v1/token?key=` 5 minutes before expiry. Realtime Database REST: PUT /live.json with `sentAt: {".sv":"timestamp"}`, PATCH/PUT/DELETE for /daily and /alarms, `?auth=<idToken>&print=silent`. Use the system proxy with DefaultProxyCredentials. Timeout 10 s. NEVER log request URLs, tokens or passwords; do not register it through IHttpClientFactory (its logger writes URLs).
5. Background/MobilePublishWorker.cs: re-read settings every tick; /live every 10 s; /alarms when the set changes; /daily today's row every 5 minutes and the last 30 days once after start and after midnight, deleting older days. On errors back off 10 s, 30 s, 60 s, then 5 min; wrong password must not be retried faster than every 5 min. An internet failure never affects PLC polling.
6. Removing data: when `daily` or `alarms` is unticked, delete that node; /live is always replaced as a whole. When Enabled goes from true to false, delete /live, /daily and /alarms once (keep a "cleanup pending" flag in SystemSettings so it is retried after a network failure or restart).
7. Status in SystemSettings for the UI: last success (UTC, written at most once a minute), last error (short Turkish text, no URL).
8. Tests: payload builder (defaults, override, invalid -> null, simulated hidden, unknown state), backoff, FirebaseClient against a fake HttpMessageHandler (login, refresh, 401 -> login again once), settings round trip.

## Accept
- Mobile disabled (default): no network call at all.
- No firebase value or address is hard-coded.

## Build
Do NOT run build.ps1, dotnet or npm yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish. The repo is PUBLIC: never commit passwords, e-mails, UIDs or service account keys.
