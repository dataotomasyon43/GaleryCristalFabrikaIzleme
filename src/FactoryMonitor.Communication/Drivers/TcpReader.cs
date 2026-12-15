using System.Net.Sockets;

namespace FactoryMonitor.Communication.Drivers;

/// <summary>TCP sürücülerinin ortak bağlantı, zaman aşımı ve hata davranışı. Aynı anda tek istek gönderilir.</summary>
public abstract class TcpReader(PlcEndpoint endpoint) : IAsyncDisposable
{
    private readonly TcpClient _client = new() { NoDelay = true };

    protected PlcEndpoint Endpoint { get; } = endpoint;
    protected NetworkStream Stream => _client.GetStream();

    protected static async Task<T> OpenAsync<T>(T reader, Func<CancellationToken, Task>? handshake, CancellationToken ct) where T : TcpReader
    {
        try
        {
            await reader.GuardAsync(async t =>
            {
                await reader._client.ConnectAsync(reader.Endpoint.IpAddress, reader.Endpoint.Port, t);
                if (handshake is not null) await handshake(t);
                return true;
            }, "Bağlantı kurulamadı", ct);
            return reader;
        }
        catch
        {
            await reader.DisposeAsync();
            throw;
        }
    }

    protected async Task<T> GuardAsync<T>(Func<CancellationToken, Task<T>> action, string message, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Endpoint.TimeoutMs);
        try { return await action(timeout.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new PlcConnectionException($"{message}: {Endpoint.TimeoutMs} ms içinde cevap gelmedi ({Endpoint.IpAddress}:{Endpoint.Port}).");
        }
        catch (Exception ex) when (ex is SocketException or IOException or InvalidOperationException)
        {
            throw new PlcConnectionException($"{message}: {ex.Message}", ex);
        }
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
