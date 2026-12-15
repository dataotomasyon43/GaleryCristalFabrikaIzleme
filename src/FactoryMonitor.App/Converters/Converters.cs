using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Time;
using MahApps.Metro.IconPacks;

namespace FactoryMonitor.App.Converters;

/// <summary>Veritabanındaki ikon adını Lucide ikonuna çevirir; bilinmeyen ad uygulamayı bozmaz.</summary>
public sealed class IconKindConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Enum.TryParse<PackIconLucideKind>(value as string, out var kind) ? kind : PackIconLucideKind.Cog;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class VisibleWhenConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var on = value switch { bool b => b, string s => s.Length > 0, null => false, _ => true };
        return on != (parameter as string == "not") ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class LocalTimeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is DateTime t
        ? FactoryCalendar.Istanbul.ToLocal(t).ToString(parameter as string ?? "HH:mm:ss", culture) : "Okuma yok";
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class VerificationTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        TagVerification.VerifiedOnSite => "Sahada doğrulandı",
        TagVerification.FromProjectFiles => "Proje dosyasından",
        _ => "Doğrulanmadı",
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
