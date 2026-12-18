namespace FactoryMonitor.Application.History;

/// <summary>Üretim analizi hesapları. Saf fonksiyonlar; veritabanı bilmez.</summary>
public static class ProductionMath
{
    /// <summary>Ton başına enerji. Tonaj sıfır ya da negatifse (veya değerler geçersizse) hesaplanmaz.</summary>
    public static double? KwhPerTon(double kwh, double tons)
    {
        if (double.IsNaN(kwh) || double.IsInfinity(kwh) || double.IsNaN(tons) || double.IsInfinity(tons)) return null;
        return tons > 0 ? kwh / tons : null;
    }

    /// <summary>
    /// Duruş süresi = durumu bilinen süre − çalışma süresi. Bilinen süre = kapsam × dönemin geçen süresi.
    /// Durumu bilinmeyen süre duruş sayılmaz.
    /// </summary>
    public static double StopSeconds(double runSeconds, double coverage, double elapsedSeconds) =>
        Math.Max(0, Math.Clamp(coverage, 0, 1) * elapsedSeconds - runSeconds);
}
