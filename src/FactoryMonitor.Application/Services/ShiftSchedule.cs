using FactoryMonitor.Core.Entities;

namespace FactoryMonitor.Application.Services;

/// <summary>Vardiya kuralları: ad dolu ve benzersiz, başlangıç ≠ bitiş, vardiyalar çakışmaz. Gece yarısını geçen vardiya geçerlidir.</summary>
public static class ShiftSchedule
{
    /// <summary>Hata varsa kullanıcıya gösterilecek metni, yoksa null döndürür.</summary>
    public static string? Validate(IReadOnlyList<ShiftDefinition> shifts)
    {
        foreach (var shift in shifts)
        {
            if (string.IsNullOrWhiteSpace(shift.Name)) return "Her vardiyanın adını yazın.";
            if (shift.StartTime == shift.EndTime) return $"\"{shift.Name.Trim()}\" vardiyasında başlangıç ve bitiş aynı olamaz.";
        }
        for (var i = 0; i < shifts.Count; i++)
            for (var j = i + 1; j < shifts.Count; j++)
            {
                var a = shifts[i].Name.Trim();
                var b = shifts[j].Name.Trim();
                if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return $"\"{a}\" adı birden fazla vardiyada kullanılamaz.";
                if (Overlaps(shifts[i], shifts[j])) return $"\"{a}\" ve \"{b}\" vardiyaları çakışıyor.";
            }
        return null;
    }

    private static bool Overlaps(ShiftDefinition a, ShiftDefinition b)
    {
        foreach (var x in Segments(a))
            foreach (var y in Segments(b))
                if (x.Start < y.End && y.Start < x.End) return true;
        return false;
    }

    /// <summary>Gün içinde dakika aralıkları [başlangıç, bitiş). Gece yarısını geçen vardiya iki parçaya bölünür.</summary>
    internal static IEnumerable<(int Start, int End)> Segments(ShiftDefinition shift)
    {
        var start = shift.StartTime.Hour * 60 + shift.StartTime.Minute;
        var end = shift.EndTime.Hour * 60 + shift.EndTime.Minute;
        if (start < end)
        {
            yield return (start, end);
            yield break;
        }
        yield return (start, 24 * 60);
        if (end > 0) yield return (0, end);
    }
}
