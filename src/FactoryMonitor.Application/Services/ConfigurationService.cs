using System.Globalization;
using System.Text;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Plc;
using FluentValidation;

namespace FactoryMonitor.Application.Services;

public sealed record MappingInput(MetricInfo Metric, string? Address);

/// <summary>Tanım kuralları. Kaydetme işlemleri hata varsa kullanıcıya gösterilecek metni, yoksa null döndürür.</summary>
public sealed class ConfigurationService(
    IConfigurationStore store, IValidator<Machine> machines, IValidator<PlcConnection> connections, IValidator<PlcTag> tags)
{
    public IConfigurationStore Store => store;

    public async Task<string?> SaveMachineAsync(Machine machine, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(machine.Code)) machine.Code = CreateCode(machine.Name);
        if (Error(machines, machine) is { } error) return error;
        var others = (await store.GetMachinesAsync(ct)).Where(m => m.Id != machine.Id).ToList();
        if (others.Any(m => m.Code == machine.Code)) return $"\"{machine.Code}\" kodu başka bir makinede kullanılıyor.";
        if (others.Any(m => Same(m.Name, machine.Name))) return $"\"{machine.Name}\" adında bir makine zaten var.";
        if (machine.Id == 0) machine.SortOrder = others.Select(m => m.SortOrder).DefaultIfEmpty().Max() + 1;
        await store.SaveAsync(machine, ct);
        return null;
    }

    /// <summary>Makineyi listede bir sıra yukarı (-1) veya aşağı (+1) taşır.</summary>
    public async Task MoveMachineAsync(int machineId, int direction, CancellationToken ct = default)
    {
        var list = (await store.GetMachinesAsync(ct)).ToList();
        var from = list.FindIndex(m => m.Id == machineId);
        var to = from + direction;
        if (from < 0 || to < 0 || to >= list.Count) return;
        (list[from], list[to]) = (list[to], list[from]);
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].SortOrder == i + 1) continue;
            list[i].SortOrder = i + 1;
            await store.SaveAsync(list[i], ct);
        }
    }

    public async Task<string?> SaveConnectionAsync(PlcConnection connection, CancellationToken ct = default)
    {
        if (Error(connections, connection) is { } error) return error;
        if ((await store.GetConnectionsAsync(ct)).Any(c => c.Id != connection.Id && Same(c.Name, connection.Name)))
            return $"\"{connection.Name}\" adında bir bağlantı zaten var.";
        await store.SaveAsync(connection, ct);
        return null;
    }

    public async Task<string?> SaveTagAsync(PlcTag tag, CancellationToken ct = default)
    {
        tag.Address = tag.Address.Trim().ToUpperInvariant();
        var owner = (await store.GetConnectionsAsync(ct)).FirstOrDefault(c => c.Id == tag.ConnectionId);
        if (owner is null) return "Tag için bir PLC seçin.";
        tag.Connection = owner;
        var error = Error(tags, tag);
        tag.Connection = null;
        if (error is not null) return error;
        if ((await store.GetTagsAsync(ct)).Any(t => t.Id != tag.Id && t.ConnectionId == tag.ConnectionId && Same(t.Name, tag.Name)))
            return $"Bu PLC'de \"{tag.Name}\" adında bir tag zaten var.";
        await store.SaveAsync(tag, ct);
        return null;
    }

    /// <param name="machine">Null ise fabrika toplamı.</param>
    public async Task<string?> SaveMappingsAsync(Machine? machine, bool gas, IReadOnlyList<MappingInput> inputs, CancellationToken ct = default)
    {
        var source = (await store.GetConnectionsAsync(ct)).FirstOrDefault(c => c.Role == ConnectionRole.Energy);
        if (source is null) return "Merkezi enerji PLC'si tanımlı değil.";

        var changes = new List<MappingChange>();
        foreach (var (metric, text) in inputs)
        {
            var address = string.IsNullOrWhiteSpace(text) ? null : text.Trim().ToUpperInvariant();
            if (address is not null)
            {
                if (!ModbusAddress.TryParse(source.Family, address, out var parsed)) return $"{metric.Label}: \"{address}\" geçerli bir adres değil.";
                if (parsed.IsBit != (metric.DataType == TagDataType.Bool))
                    return metric.DataType == TagDataType.Bool ? $"{metric.Label}: M0 gibi bir bit adresi girin." : $"{metric.Label}: D21000 gibi bir register adresi girin.";
                if (changes.FirstOrDefault(c => c.Address == address) is not null) return $"{address} adresi iki ölçümde birden kullanılmış.";
            }
            changes.Add(new MappingChange(metric.Energy, metric.Gas, address, metric.CreateTag(source.Id, machine?.Code ?? "FABRIKA", address ?? "")));
        }
        await store.SaveMappingsAsync(machine?.Id, gas, changes, ct);
        return null;
    }

    /// <summary>"Değirmen 2" adından "DEGIRMEN_2" kodunu üretir.</summary>
    public static string CreateCode(string name)
    {
        var sb = new StringBuilder();
        foreach (var ch in name.Trim().Replace('ı', 'i').Normalize(NormalizationForm.FormD).ToUpperInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');
        }
        return sb.ToString().TrimEnd('_');
    }

    private static bool Same(string a, string b) => string.Compare(a.Trim(), b.Trim(), CultureInfo.GetCultureInfo("tr-TR"), CompareOptions.IgnoreCase) == 0;

    private static string? Error<T>(IValidator<T> validator, T value) =>
        validator.Validate(value) is { IsValid: false } r ? r.Errors[0].ErrorMessage : null;
}
