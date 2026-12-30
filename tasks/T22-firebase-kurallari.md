---
model: sonnet
max_turns: 30
---
# Faz 11: Firebase rules and project files

Read docs/MOBIL.md first (decisions, data layout, security). No C# in this task.

## Do
1. `mobile/firebase.json`: Realtime Database rules file + Hosting (public `dist`, SPA rewrite to /index.html).
2. `mobile/database.rules.json`:
   - default read/write false at the root
   - `/live`, `/daily`, `/alarms`: read only when `root.child('viewers').child(auth.uid).val() === true`; write only when `root.child('publishers').child(auth.uid).val() === true`
   - `/viewers`, `/publishers`: a signed-in user may read only its own uid entry; nobody can write (managed from the console)
   - validate `live/schema` is a number and `live/sentAt` equals `now`
3. `mobile/.env.example` with VITE_FIREBASE_API_KEY, VITE_FIREBASE_AUTH_DOMAIN, VITE_FIREBASE_DATABASE_URL, VITE_FIREBASE_PROJECT_ID, VITE_FIREBASE_APP_ID (empty values). Add `mobile/.env`, `mobile/.env.local`, `mobile/node_modules/`, `mobile/dist/`, `mobile/.firebaserc`, `mobile/.firebase/` to .gitignore.
4. `mobile/README.md` (Turkish): console setup steps from docs/MOBIL.md in order, plus the copy-paste deploy commands.

## Accept
- Signed in but not in /viewers: cannot read anything except its own (missing) entry.
- A deletion of /live, /daily or /alarms by the publisher is allowed (validate rules do not run on delete).

## Build
Do NOT run build.ps1, dotnet or npm yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish. The repo is PUBLIC: never commit passwords, e-mails, UIDs or service account keys.
