using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FactoryMonitor.Application.Screens;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Screens;
using FactoryMonitor.Designer;

namespace FactoryMonitor.App.Services;

/// <summary>Bir ekranın çizilmesi için gereken değerleri, tag adlarını ve resimleri toplar.</summary>
public sealed class ScreenLoader(ScreenService service)
{
    private const int MaxImagePixels = 1600;

    private readonly Dictionary<int, ImageSource> _images = [];

    public ScreenService Service => service;

    public async Task<ScreenData> ReadAsync(int machineId, IReadOnlyList<ScreenItem> items, MachineSnapshot? machine)
    {
        var (readings, tags) = await Task.Run(async () => (await service.ReadAsync(items), await service.GetTagsAsync(machineId)));
        await LoadImagesAsync(items);
        return new ScreenData(readings, tags.DistinctBy(t => t.Id).ToDictionary(t => t.Id), machine, service.Trends, _images);
    }

    /// <summary>Ana sayfa: tag'ler fabrika toplamı ölçümleridir, kartlar ve makineler <paramref name="home"/> içinden çizilir.</summary>
    public async Task<ScreenData> ReadHomeAsync(IReadOnlyList<ScreenItem> items, HomeData home)
    {
        var (readings, tags) = await Task.Run(async () => (await service.ReadAsync(items), await service.GetHomeTagsAsync()));
        await LoadImagesAsync(items);
        return new ScreenData(readings, tags.DistinctBy(t => t.Id).ToDictionary(t => t.Id), null, service.Trends, _images, home);
    }

    private async Task LoadImagesAsync(IReadOnlyList<ScreenItem> items)
    {
        foreach (var id in items.Select(i => i.Integer(WidgetKeys.Image)).OfType<int>().Where(id => !_images.ContainsKey(id)).Distinct().ToList())
            if (LogoImage.TryLoad(await Task.Run(() => service.Store.GetImageAsync(id)), MaxImagePixels) is { } image) _images[id] = image;
    }

    /// <summary>Resmi ekran için yeterli boyuta küçültüp saklar. Okunamayan dosyada null döner.</summary>
    public async Task<int?> AddImageAsync(byte[] file)
    {
        if (LogoImage.TryLoad(file, MaxImagePixels) is not BitmapSource image) return null;
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using var stream = new MemoryStream();
        encoder.Save(stream);
        var small = stream.Length < file.Length ? stream.ToArray() : file;
        var id = await Task.Run(() => service.Store.AddImageAsync(small));
        _images[id] = image;
        return id;
    }
}
