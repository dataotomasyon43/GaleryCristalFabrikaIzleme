---
model: opus
max_turns: 60
---
# Faz 11: Mobile web app (PWA)

Read docs/MOBIL.md first. Needs T22. Separate from the .NET solution; lives in `mobile/`.

## Do
1. Vite + React + TypeScript + firebase modular SDK (auth, database only), current stable versions. No UI framework, no chart library. Config only from the VITE_FIREBASE_* variables.
2. Login: e-mail + password, "Şifremi unuttum". No sign-up. Signed in but not in /viewers: "Bu hesabın izleme yetkisi yok" with a sign-out button.
3. Home: factory values on top, then machine cards sorted by `sort`: name, state (Çalışıyor / Durdu / Bilinmiyor; text and icon, not color only), first three values. Tap opens the machine page with all its values.
4. Draw `values` exactly as they arrive (title, value with `decimals`, unit, tr-TR number format). Do not hard-code metric names. null value: "—" plus a short quality text.
5. Freshness: compare `sentAt` with server time using `.info/serverTimeOffset`, re-check every second. Older than 30 s: a fixed banner "Bağlantı yok, son veri HH:mm" (add the date when it is not today), values greyed and machine state shown as Bilinmiyor. No /live node: "Mobil yayın kapalı".
6. Unsubscribe while the page is hidden, subscribe again when visible (data usage).
7. Dark theme by default matching the desktop app (check its theme resource files), touch targets at least 44 px, works at 360 px width. manifest.webmanifest and icons made from the app icon, name "Galery Cristal". The service worker caches only the app shell, never live data.
8. build.ps1: when `mobile/package.json` exists and npm is available, run `npm install` and `npm run build` in `mobile`, fail on error; when npm is missing print a note and continue.

## Build
Do NOT run build.ps1, dotnet or npm yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish. The repo is PUBLIC: never commit passwords, e-mails, UIDs or service account keys.
