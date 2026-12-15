using FactoryMonitor.Core.Time;

namespace FactoryMonitor.UnitTests;

public class FactoryCalendarTests
{
    private static DateTime Utc(int y, int m, int d, int h = 0, int min = 0) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

    [Fact]
    public void Day_starts_at_local_midnight()
    {
        // 14 Aralık 22:30 UTC, fabrikada 15 Aralık 01:30'dur.
        var p = FactoryCalendar.Istanbul.Day(Utc(2026, 12, 14, 22, 30));
        Assert.Equal(new Period(Utc(2026, 12, 14, 21), Utc(2026, 12, 15, 21)), p);
    }

    [Fact]
    public void Week_starts_on_monday_including_for_sunday()
    {
        var expected = new Period(Utc(2026, 12, 13, 21), Utc(2026, 12, 20, 21));
        Assert.Equal(expected, FactoryCalendar.Istanbul.Week(Utc(2026, 12, 15, 8)));
        Assert.Equal(expected, FactoryCalendar.Istanbul.Week(Utc(2026, 12, 20, 12)));
    }

    [Fact]
    public void Month_crosses_year_end() =>
        Assert.Equal(new Period(Utc(2026, 12, 31, 21), Utc(2027, 1, 31, 21)),
            FactoryCalendar.Istanbul.Month(Utc(2026, 12, 31, 21, 5)));

    [Fact]
    public void Hour_is_aligned() =>
        Assert.Equal(new Period(Utc(2026, 12, 15, 23), Utc(2026, 12, 16, 0)), FactoryCalendar.Istanbul.Hour(Utc(2026, 12, 15, 23, 59)));
}
