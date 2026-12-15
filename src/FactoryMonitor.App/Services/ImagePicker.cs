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
    /// <param name="maxWidth">Daha geniş resim bu genişliğe küçültülür; küçük resim büyütülmez.</param>
    public static ImageSource? TryLoad(byte[]? data, int maxWidth = 480)
    {
        if (data is null) return null;
        try
        {
            var width = BitmapDecoder.Create(new MemoryStream(data), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].PixelWidth;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            if (width > maxWidth) image.DecodePixelWidth = maxWidth;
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
