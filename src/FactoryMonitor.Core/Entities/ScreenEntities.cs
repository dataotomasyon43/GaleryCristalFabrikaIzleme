using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Entities;

/// <summary>Makine ekranının bir sürümü. Aynı makinede en fazla bir yayınlanmış sürüm olur.</summary>
public class ScreenLayout
{
    public int Id { get; set; }
    public int MachineId { get; set; }
    public Machine? Machine { get; set; }
    public int Version { get; set; }
    public LayoutStatus Status { get; set; }
    public double CanvasWidth { get; set; } = 1600;
    public double CanvasHeight { get; set; } = 900;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PublishedAtUtc { get; set; }

    public List<ScreenWidget> Widgets { get; } = [];
    public List<WidgetGroup> Groups { get; } = [];
}

public class WidgetGroup
{
    public int Id { get; set; }
    public int LayoutId { get; set; }
    public ScreenLayout? Layout { get; set; }
    public string? Name { get; set; }
}

public class ScreenWidget
{
    public int Id { get; set; }
    public int LayoutId { get; set; }
    public ScreenLayout? Layout { get; set; }
    public int? GroupId { get; set; }
    public WidgetGroup? Group { get; set; }
    /// <summary>Widget kütüphanesindeki tür anahtarı. Enum değildir; yeni türler şema değişmeden eklenir.</summary>
    public required string WidgetType { get; set; }
    public int? TagId { get; set; }
    public PlcTag? Tag { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public int ZIndex { get; set; }
    public bool IsLocked { get; set; }

    public List<WidgetProperty> Properties { get; } = [];
}

public class WidgetProperty
{
    public int Id { get; set; }
    public int WidgetId { get; set; }
    public ScreenWidget? Widget { get; set; }
    public required string Key { get; set; }
    public string? Value { get; set; }
}

/// <summary>Ekranlarda kullanılan resim. Aynı dosya bir kez saklanır.</summary>
public class ScreenImage
{
    public int Id { get; set; }
    public required string Hash { get; set; }
    public required byte[] Data { get; set; }
}
