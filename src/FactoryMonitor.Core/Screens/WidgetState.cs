using System.Globalization;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Core.Screens;

/// <summary>Göstergenin o anki hali. Geçersiz değer hiçbir zaman güncel, açık veya alarmda sayılmaz.</summary>
/// <param name="IsDimmed">Son bilinen değer gösteriliyor, güncel değil.</param>
/// <param name="Fraction">En az ve en çok arasındaki konum (0-1); değer geçersizse null.</param>
public sealed record WidgetState(bool IsVisible, string Text, string? Unit, bool IsValid, bool IsDimmed, bool IsOn, bool IsAlarm, double? Fraction, string Color)
{
    public static WidgetState Evaluate(ScreenItem item, IReadOnlyDictionary<int, Reading> readings)
    {
        var reading = item.TagId is { } id ? readings.GetValueOrDefault(id, Reading.None) : Reading.None;
        var showOld = item.Text(WidgetKeys.Stale) != "hide";
        var old = !reading.IsValid && reading.Value is not null && reading.ReadAtUtc is not null && showOld;
        var isOn = reading is { IsValid: true, Value: not 0 };
        var value = reading.Value;
        var alarm = reading.IsValid && (value > item.Number(WidgetKeys.AlarmHigh) || value < item.Number(WidgetKeys.AlarmLow));

        double? fraction = null;
        if ((reading.IsValid || old) && item.Number(WidgetKeys.Min) is { } min && item.Number(WidgetKeys.Max) is { } max && max > min)
            fraction = Math.Clamp((value!.Value - min) / (max - min), 0, 1);

        var color = item.Text(alarm ? WidgetKeys.AlarmColor : isOn && WidgetCatalog.Find(item.Type)?.Category == "Durum" ? WidgetKeys.ActiveColor : WidgetKeys.Color);
        return new WidgetState(IsShown(item, readings),
            reading.IsValid || old ? Format(value!.Value, item.Integer(WidgetKeys.Decimals) ?? reading.Decimals) : "–",
            item.Text(WidgetKeys.Unit) ?? reading.Unit, reading.IsValid, old, isOn, alarm, fraction, color ?? "TextPrimary");
    }

    public static string Format(double value, int decimals) => value.ToString("N" + Math.Clamp(decimals, 0, 6), CultureInfo.CurrentCulture);

    /// <summary>Koşul tag'i okunamıyorsa gösterge gizlenmez; bilgi sessizce kaybolmasın.</summary>
    private static bool IsShown(ScreenItem item, IReadOnlyDictionary<int, Reading> readings)
    {
        if (item.Integer(WidgetKeys.VisibleTag) is not { } id || readings.GetValueOrDefault(id) is not { IsValid: true, Value: { } v }) return true;
        var limit = item.Number(WidgetKeys.VisibleValue) ?? 0;
        return item.Text(WidgetKeys.VisibleWhen) switch { "off" => v == 0, "gt" => v > limit, "lt" => v < limit, _ => v != 0 };
    }
}
