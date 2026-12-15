using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Time;

namespace FactoryMonitor.App.Controls;

public enum ReadingState { Valid, Outdated, Empty }

/// <summary>Uygulamadaki bütün ölçümler bu kontrolle gösterilir; kalite kuralı tek yerde kalır.</summary>
public sealed class ReadingDisplay : Control
{
    static ReadingDisplay() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(ReadingDisplay), new FrameworkPropertyMetadata(typeof(ReadingDisplay)));

    public static readonly DependencyProperty LabelProperty = Register<string?>(nameof(Label), null);
    public static readonly DependencyProperty ReadingProperty = Register<Reading?>(nameof(Reading), null, Refresh);
    public static readonly DependencyProperty DecimalsProperty = Register<int?>(nameof(Decimals), null, Refresh);
    public static readonly DependencyProperty FallbackUnitProperty = Register<string?>(nameof(FallbackUnit), null, Refresh);
    public static readonly DependencyProperty IsBitProperty = Register(nameof(IsBit), false, Refresh);
    public static readonly DependencyProperty ValueTextProperty = Register(nameof(ValueText), "–");
    public static readonly DependencyProperty UnitTextProperty = Register<string?>(nameof(UnitText), null);
    public static readonly DependencyProperty QualityTextProperty = Register<string?>(nameof(QualityText), null);
    public static readonly DependencyProperty StateProperty = Register(nameof(State), ReadingState.Empty);

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public Reading? Reading { get => (Reading?)GetValue(ReadingProperty); set => SetValue(ReadingProperty, value); }
    /// <summary>Verilirse tag'in ondalık sayısının yerine geçer.</summary>
    public int? Decimals { get => (int?)GetValue(DecimalsProperty); set => SetValue(DecimalsProperty, value); }
    /// <summary>Tag tanımlı değilken gösterilecek birim.</summary>
    public string? FallbackUnit { get => (string?)GetValue(FallbackUnitProperty); set => SetValue(FallbackUnitProperty, value); }
    /// <summary>Sayı yerine Açık/Kapalı gösterir.</summary>
    public bool IsBit { get => (bool)GetValue(IsBitProperty); set => SetValue(IsBitProperty, value); }
    public string ValueText { get => (string)GetValue(ValueTextProperty); private set => SetValue(ValueTextProperty, value); }
    public string? UnitText { get => (string?)GetValue(UnitTextProperty); private set => SetValue(UnitTextProperty, value); }
    public string? QualityText { get => (string?)GetValue(QualityTextProperty); private set => SetValue(QualityTextProperty, value); }
    public ReadingState State { get => (ReadingState)GetValue(StateProperty); private set => SetValue(StateProperty, value); }

    private static void Refresh(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((ReadingDisplay)d).Refresh();

    private void Refresh()
    {
        var r = Reading ?? Reading.None;
        State = r.IsValid ? ReadingState.Valid
            : r.Value is not null && r.Quality is DataQuality.Stale or DataQuality.Disconnected && r.ReadAtUtc is not null
                ? ReadingState.Outdated : ReadingState.Empty;
        ValueText = State == ReadingState.Empty || r.Value is null ? "–"
            : IsBit ? r.Value != 0 ? "Açık" : "Kapalı"
            : r.Value.Value.ToString("N" + (Decimals ?? r.Decimals), CultureInfo.CurrentCulture);
        UnitText = string.IsNullOrEmpty(r.Unit) ? FallbackUnit : r.Unit;
        QualityText = Describe(r);
    }

    private static string Describe(Reading r)
    {
        var text = QualityDescriptions.Of(r.Quality);
        if (r.ReadAtUtc is { } t) text += $"\nSon okuma: {FactoryCalendar.Istanbul.ToLocal(t):dd.MM.yyyy HH:mm:ss}";
        if (r.IsSimulated) text += "\nSimülasyon verisi";
        return text;
    }

    private static DependencyProperty Register<T>(string name, T defaultValue, PropertyChangedCallback? changed = null) =>
        DependencyProperty.Register(name, typeof(T), typeof(ReadingDisplay), new PropertyMetadata(defaultValue, changed));
}
