namespace FactoryMonitor.Infrastructure.Database;

/// <summary>Süreçler arası kilit. Süreç çökse de Windows dosyayı kapattığı için kilit takılı kalmaz.</summary>
public sealed class FileLock : IDisposable
{
    private readonly FileStream _stream;

    private FileLock(FileStream stream) => _stream = stream;

    public static FileLock? TryAcquire(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try { return new FileLock(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)); }
        catch (IOException) { return null; }
    }

    public static async Task<FileLock> AcquireAsync(string path, TimeSpan timeout, CancellationToken ct)
    {
        for (var end = DateTime.UtcNow + timeout; ; await Task.Delay(100, ct))
        {
            if (TryAcquire(path) is { } l) return l;
            if (DateTime.UtcNow > end) throw new IOException("Veritabanı başka bir işlem tarafından hazırlanıyor.");
        }
    }

    public void Dispose() => _stream.Dispose();
}
