---
model: haiku
max_turns: 12
---
# Trend widget reads stored history

## Files
- src/FactoryMonitor.Application/Screens/TrendHistory.cs, ScreenService.cs (`ReadAsync`)
- src/FactoryMonitor.Core/Interfaces/IHistoryStore.cs, HistoryStore.cs
- tests/FactoryMonitor.UnitTests/ScreenTests.cs

## Do
1. IHistoryStore.GetTagHistoryAsync(int tagId, DateTime sinceUtc): valid TagSample points ordered by time.
2. ScreenService: the first time a trend tag is read, load the last 4 hours into TrendHistory (new method `Seed(tagId, points)`, only once per tag, existing newer points kept).
3. WidgetPainter `TrendGap` becomes 90 seconds because stored points are one minute apart.
4. Unit test for Seed order and no duplicates.

## Accept
- ScreenService constructor change is reflected in ScreenStoreTests.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 17:04)
Her şey kodda tamam, ama doğrulama adımı olan `build.ps1` çalıştırılamadı. Üç farklı çağrı biçimi (PowerShell, iç içe `powershell`, Bash) izin onayı istedi ve bu oturumda onay verilemiyor. Derleme ve test sonucu bu yüzden doğrulanmadı.
Önceki denemenin bıraktığı değişiklikleri `git diff` ile inceledim ve doğru buldum. Eksik bir şey yoktu, bu yüzden yeni kod yazmadım. Dört maddenin durumu:
- **`GetTagHistoryAsync`:** `IHistoryStore` arayüzüne eklenmiş. `HistoryStore` içinde kalitesi Good ve değeri dolu örnekleri zaman sırasıyla döndürüyor.
- **`TrendHistory.Seed`:** Yalnızca mevcut ilk noktadan eski örnekleri ekliyor, sıralıyor ve aynı zamanlıları ayıklıyor. Canlı noktalar korunuyor.
- **`ScreenService`:** Constructor'a `IHistoryStore` eklenmiş. Her trend tag'i için ilk okumada son 4 saati yüklüyor. Yükleme hata verirse tag işaretini geri alıyor, böylece sonraki okuma yeniden deniyor.
- **`TrendGap`:** 90 saniye yapılmış.
- **Testler:** `ScreenStoreTests` yeni constructor'a uyarlanmış. `ScreenTests` içine sıra ve tekrar kontrolü yapan `Seed_adds_older_points_in_order_without_duplicates` testi eklenmiş.
`new ScreenService(` kullanımı sadece `ScreenStoreTests` içinde. Projeler yeni dosya içermediği için `.csproj` değişikliği gerekmedi. DI kaydını ayrıca kontrol etmedim.
STATUS: BLOCKED
Files changed: src/FactoryMonitor.Application/Screens/ScreenService.cs, src/FactoryMonitor.Application/Screens/TrendHistory.cs, src/FactoryMonitor.Core/Interfaces/IHistoryStore.cs, src/FactoryMonitor.Infrastructure/Repositories/HistoryStore.cs, src/FactoryMonitor.Designer/WidgetPainter.cs, tests/FactoryMonitor.IntegrationTests/ScreenStoreTests.cs, tests/FactoryMonitor.UnitTests/ScreenTests.cs
Build/Test: `build.ps1` izin onayı istediği için çalıştırılamadı; derleme ve test sonucu yok.
Remaining: Sahibi `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` komutunu çalıştırıp sonucu doğrulamalı.
