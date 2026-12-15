namespace FactoryMonitor.Core.Models;

/// <summary>Olay geçmişi satırı. Zaman UTC'dir; ekranda yerel saate çevrilir.</summary>
public sealed record TimelineEntry(DateTime TimeUtc, string Machine, string Kind, string Text);
