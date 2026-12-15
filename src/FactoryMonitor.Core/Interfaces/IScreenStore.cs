using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.Core.Interfaces;

public sealed record ScreenVersion(int LayoutId, int MachineId, int Version, LayoutStatus Status, DateTime CreatedAtUtc, DateTime? PublishedAtUtc, int WidgetCount);

public sealed record TagLive(int TagId, string? Unit, int Decimals, LiveValue? Live);

/// <summary>Makine ekranı tasarımlarının deposu.</summary>
public interface IScreenStore
{
    /// <summary>Bütün makinelerin sürümleri, yeniden eskiye.</summary>
    Task<IReadOnlyList<ScreenVersion>> GetVersionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ScreenItem>> LoadAsync(int layoutId, CancellationToken ct = default);

    /// <summary>Makinenin tek taslağını yazar; yayındaki ekran değişmez.</summary>
    Task SaveDraftAsync(int machineId, IReadOnlyList<ScreenItem> items, CancellationToken ct = default);

    /// <summary>Taslağı yayına alır. Önceki yayın arşivlenir, en eski arşivler silinir.</summary>
    Task PublishAsync(int machineId, IReadOnlyList<ScreenItem> items, CancellationToken ct = default);

    /// <summary>Yayını arşivler; makine standart ekrana döner.</summary>
    Task UnpublishAsync(int machineId, CancellationToken ct = default);

    Task<IReadOnlyList<TagLive>> GetLiveAsync(IReadOnlyCollection<int> tagIds, CancellationToken ct = default);

    Task<int> AddImageAsync(byte[] data, CancellationToken ct = default);
    Task<byte[]?> GetImageAsync(int imageId, CancellationToken ct = default);
}
