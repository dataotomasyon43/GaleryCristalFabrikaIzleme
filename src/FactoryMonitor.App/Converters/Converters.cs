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
        TagVerification.VerifiedOnSite => "Doğrulandı",
        TagVerification.FromProjectFiles => "Proje dosyası",
        _ => "Doğrulanmadı",
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>"Success" gibi tema rengi adını fırçaya çevirir.</summary>
public sealed class ThemeBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        System.Windows.Application.Current.TryFindResource(value + "Brush");
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NotConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

public sealed class DirtyTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is true ? "Kaydedilmemiş değişiklik var" : "Kaydedildi";
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
