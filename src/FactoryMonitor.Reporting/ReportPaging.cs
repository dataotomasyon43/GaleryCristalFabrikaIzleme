namespace FactoryMonitor.Reporting;

/// <summary>Bir sayfada yer alan satır aralığı (<see cref="Start"/> dahil, <see cref="Count"/> adet).</summary>
public readonly record struct ReportPageSlice(int Start, int Count);

public static class ReportPaging
{
    /// <summary>
    /// Satırları sayfalara böler. Bir satır asla iki sayfaya bölünmez; sayfa kapasitesini aşacak satır bir sonraki sayfaya geçer.
    /// Tek başına kapasiteden büyük satır yine de kendi sayfasında yazılır. Satır yoksa tek boş sayfa döner.
    /// </summary>
    /// <param name="heights">Satır yükseklikleri (sıra korunur).</param>
    /// <param name="firstPageCapacity">İlk sayfada satırlara ayrılabilecek yükseklik.</param>
    /// <param name="pageCapacity">Sonraki sayfalarda satırlara ayrılabilecek yükseklik.</param>
    public static IReadOnlyList<ReportPageSlice> Split(IReadOnlyList<double> heights, double firstPageCapacity, double pageCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(firstPageCapacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageCapacity);

        var pages = new List<ReportPageSlice>();
        var start = 0;
        var used = 0.0;
        var capacity = firstPageCapacity;
        for (var i = 0; i < heights.Count; i++)
        {
            if (heights[i] < 0) throw new ArgumentOutOfRangeException(nameof(heights), "Satır yüksekliği negatif olamaz.");
            if (i > start && used + heights[i] > capacity)
            {
                pages.Add(new(start, i - start));
                start = i;
                used = 0;
                capacity = pageCapacity;
            }
            used += heights[i];
        }
        pages.Add(new(start, heights.Count - start));
        return pages;
    }
}
