using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace FactoryMonitor.App.Services;

public interface IImagePicker
{
    /// <summary>Vazgeçilirse null döner.</summary>
    byte[]? Pick(string title);
}

public sealed class ImagePicker : IImagePicker
{
    public byte[]? Pick(string title)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = "Resim (*.png;*.jpg)|*.png;*.jpg;*.jpeg" };
        return dialog.ShowDialog() == true ? File.ReadAllBytes(dialog.FileName) : null;
    }
}

public static class LogoImage
{
    public static ImageSource DefaultCompany { get; } = LoadDefault();

    /// <summary>Bozuk veya desteklenmeyen dosyada null döner.</summary>
    public static ImageSource? TryLoad(byte[]? data)
    {
        if (data is null) return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 480;
            image.StreamSource = new MemoryStream(data);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or IOException or ArgumentException
            or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }

    private static BitmapImage LoadDefault()
    {
        var image = new BitmapImage(new Uri("pack://application:,,,/Assets/data-otomasyon.png"));
        image.Freeze();
        return image;
    }
}
