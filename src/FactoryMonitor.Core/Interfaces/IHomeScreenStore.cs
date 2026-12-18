using FactoryMonitor.Core.Screens;

namespace FactoryMonitor.Core.Interfaces;

/// <summary>Ekran tasarımcısında düzenlenen ana sayfanın taslağı ve yayını.</summary>
public interface IHomeScreenStore
{
    /// <summary>Kayıt yoksa null.</summary>
    Task<IReadOnlyList<ScreenItem>?> LoadDraftAsync(CancellationToken ct = default);

    /// <summary>Yayın yoksa null; ana sayfa varsayılan düzenle gösterilir.</summary>
    Task<IReadOnlyList<ScreenItem>?> LoadPublishedAsync(CancellationToken ct = default);

    /// <summary>Taslağı yazar; yayındaki ana sayfa değişmez.</summary>
    Task SaveDraftAsync(IReadOnlyList<ScreenItem> items, CancellationToken ct = default);

    /// <summary>Yayına alır ve taslağı siler.</summary>
    Task PublishAsync(IReadOnlyList<ScreenItem> items, CancellationToken ct = default);
}
