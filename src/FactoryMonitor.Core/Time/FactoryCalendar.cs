namespace FactoryMonitor.Core.Time;

public readonly record struct Period(DateTime StartUtc, DateTime EndUtc);

/// <summary>Saat/gün/hafta/ay sınırlarını fabrika yerel saatine göre hesaplar, UTC döndürür.</summary>
public sealed class FactoryCalendar(TimeZoneInfo zone)
{
    public static FactoryCalendar Istanbul { get; } = new(FindIstanbul());

    /// <summary>ICU bulunmayan Windows kurulumlarında IANA adı çözülmez; Windows adına düşülür.</summary>
    private static TimeZoneInfo FindIstanbul() =>
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Istanbul", out var zone)
            ? zone : TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");

    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, zone);

    public Period Hour(DateTime utc) => new(utc.Date.AddHours(utc.Hour), utc.Date.AddHours(utc.Hour + 1));

    public Period Day(DateTime utc)
    {
        var d = ToLocal(utc).Date;
        return Local(d, d.AddDays(1));
    }

    /// <summary>Hafta pazartesi 00:00'da başlar.</summary>
    public Period Week(DateTime utc)
    {
        var d = ToLocal(utc).Date;
        var monday = d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
        return Local(monday, monday.AddDays(7));
    }

    public Period Month(DateTime utc)
    {
        var d = ToLocal(utc);
        var first = new DateTime(d.Year, d.Month, 1);
        return Local(first, first.AddMonths(1));
    }

    /// <summary>Yerel takvim gününün (saat dilimsiz tarih) UTC karşılığı.</summary>
    public Period LocalDay(DateTime localDate) => Local(localDate.Date, localDate.Date.AddDays(1));

    public Period Year(DateTime utc)
    {
        var first = new DateTime(ToLocal(utc).Year, 1, 1);
        return Local(first, first.AddYears(1));
    }

    private Period Local(DateTime start, DateTime end) =>
        new(TimeZoneInfo.ConvertTimeToUtc(start, zone), TimeZoneInfo.ConvertTimeToUtc(end, zone));
}
