using System.Text;
using System.Text.RegularExpressions;

namespace FactoryMonitor.Infrastructure.Logging;

/// <summary>Günlük dosyalarını yazıcıyla çakışmadan okur. Dosya adı: kaynak-yyyyMMdd.log.</summary>
public static class LogReader
{
    public const int MaxLines = 1000;

    // Serilog varsayılan biçimi: "2026-12-18 10:00:00.000 +03:00 [WRN] ..."
    private static readonly Regex EntryHeader = new(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2} \[(\w{3})\]", RegexOptions.Compiled);

    /// <summary>En yeni dosyadan geriye doğru, en fazla maxLines satır; eski satırlar önce gelir.</summary>
    public static IReadOnlyList<string> ReadTail(string directory, string source, int maxLines = MaxLines)
    {
        if (!Directory.Exists(directory)) return [];
        var files = Directory.GetFiles(directory, source + "-*.log").OrderByDescending(Path.GetFileName, StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var file in files)
        {
            var remaining = maxLines - result.Count;
            if (remaining <= 0) break;
            result.InsertRange(0, TailOf(file, remaining));
        }
        return result;
    }

    /// <summary>
    /// Uyarı ve hata filtresi kayıt bazında uygulanır: istisna satırları kendi kaydının düzeyini izler.
    /// Arama metni satır bazında, büyük/küçük harf duyarsız aranır.
    /// </summary>
    public static IReadOnlyList<string> Filter(IReadOnlyList<string> lines, bool warningsAndErrors, string? search)
    {
        var result = new List<string>();
        var keep = !warningsAndErrors;
        foreach (var line in lines)
        {
            var header = EntryHeader.Match(line);
            if (header.Success) keep = !warningsAndErrors || header.Groups[1].Value is "WRN" or "ERR" or "FTL";
            if (keep && (string.IsNullOrEmpty(search) || line.Contains(search, StringComparison.OrdinalIgnoreCase))) result.Add(line);
        }
        return result;
    }

    private static List<string> TailOf(string path, int count)
    {
        var tail = new Queue<string>(count);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (reader.ReadLine() is { } line)
        {
            tail.Enqueue(line);
            if (tail.Count > count) tail.Dequeue();
        }
        return [.. tail];
    }
}
