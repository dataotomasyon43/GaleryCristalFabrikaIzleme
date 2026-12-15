using System.Windows;
using System.Windows.Media;
using MahApps.Metro.IconPacks;

namespace FactoryMonitor.Designer;

/// <summary>Uygulama temasındaki renk, yazı tipi ve simgeler.</summary>
internal static class Palette
{
    private static readonly Dictionary<string, Geometry> Icons = [];

    /// <param name="name">Tema adı, örneğin "Success". Bilinmeyen ad metin rengine döner.</param>
    public static Brush Brush(string? name) =>
        System.Windows.Application.Current?.TryFindResource(name + "Brush") as Brush ?? System.Windows.Application.Current?.TryFindResource("TextPrimaryBrush") as Brush ?? Brushes.White;

    public static FontFamily Font(bool numeric) =>
        System.Windows.Application.Current?.TryFindResource(numeric ? "NumericFont" : "UiFont") as FontFamily ?? new FontFamily("Segoe UI");

    public static Geometry Icon(PackIconLucideKind kind)
    {
        var key = kind.ToString();
        if (Icons.TryGetValue(key, out var geometry)) return geometry;
        geometry = Geometry.Parse(new PackIconLucide { Kind = kind }.Data ?? "");
        geometry.Freeze();
        return Icons[key] = geometry;
    }
}
