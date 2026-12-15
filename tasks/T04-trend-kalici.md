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
