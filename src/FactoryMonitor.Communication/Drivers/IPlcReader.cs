using FactoryMonitor.Communication.Addressing;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Communication.Drivers;

/// <summary>Bilinçli olarak yalnızca okuma içerir. PLC'ye yazma ayrı, yetkilendirilmiş bir özellik olacaktır.</summary>
public interface IPlcReader : IAsyncDisposable
{
    Task<ushort[]> ReadRegistersAsync(ModbusArea area, int offset, int count, CancellationToken ct);
    Task<bool[]> ReadBitsAsync(ModbusArea area, int offset, int count, CancellationToken ct);
}

public sealed record PlcEndpoint(string IpAddress, int Port, byte UnitId, int TimeoutMs);

public interface IPlcReaderFactory
{
    Task<IPlcReader> ConnectAsync(PlcProtocol protocol, PlcEndpoint endpoint, CancellationToken ct);
}

/// <summary>Hat koptu veya yanıt gelmedi; bağlantı yeniden kurulmalıdır.</summary>
public sealed class PlcConnectionException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>PLC yanıt verdi ama bu isteği reddetti; bağlantı sağlamdır.</summary>
public sealed class PlcRequestRejectedException(string message) : Exception(message);
