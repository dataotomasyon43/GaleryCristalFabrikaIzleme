namespace FactoryMonitor.Application.History;

/// <summary>Grafik ekseni: 0'dan başlayan, 1/2/5 × 10^n adımlı yuvarlak ölçek. Saf fonksiyon.</summary>
public readonly record struct AxisScale(double Min, double Max, double Step)
{
    public int TickCount => (int)Math.Round((Max - Min) / Step) + 1;

    /// <summary>Verilen üst değeri kapsayan ölçek. Negatif/boş veri 0..1 verir.</summary>
    public static AxisScale For(double dataMax, int targetTicks = 5)
    {
        if (double.IsNaN(dataMax) || double.IsInfinity(dataMax) || dataMax <= 0) return new(0, 1, 0.2);
        var step = NiceStep(dataMax / Math.Max(1, targetTicks - 1));
        var max = Math.Ceiling(dataMax / step - 1e-9) * step;
        return new(0, max, step);
    }

    /// <summary>Ham adımı yukarı doğru 1, 2, 5 veya 10 katına yuvarlar.</summary>
    public static double NiceStep(double raw)
    {
        if (raw <= 0 || double.IsNaN(raw) || double.IsInfinity(raw)) return 1;
        var pow = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var f = raw / pow;
        var nice = f <= 1 + 1e-9 ? 1 : f <= 2 + 1e-9 ? 2 : f <= 5 + 1e-9 ? 5 : 10;
        return nice * pow;
    }
}
