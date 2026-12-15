using System.Text.Json;

namespace FactoryMonitor.Reporting;

/// <summary>Kayıtlı şablonun içeriği: rapor anahtarı ve filtreler. Hazır dönemlerde tarih saklanmaz, özel aralıkta saklanır.</summary>
public sealed record ReportTemplateDefinition(string Key, IReadOnlyList<int> MachineIds, DateTime? FromDate, DateTime? ToDate)
{
    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>Bozuk veya eksik JSON'da null döner.</summary>
    public static ReportTemplateDefinition? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ReportTemplateDefinition>(json) is { Key: not null, MachineIds: not null } d ? d : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
