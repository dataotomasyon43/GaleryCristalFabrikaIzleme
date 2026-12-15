using System.Text.Json;
using System.Text.Json.Serialization;
using FactoryMonitor.Core.Interfaces;
using FactoryMonitor.Core.Models;

namespace FactoryMonitor.Infrastructure.Updates;

/// <summary>
/// Küçük JSON dosyalarıyla haberleşir. Klasöre normal kullanıcılar da yazabildiği için buradan hiçbir yol veya adres
/// okunmaz; kullanıcı en fazla "resmî son sürümü kur" diyebilir.
/// </summary>
public sealed class UpdateChannel(string directory) : IUpdateChannel
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private string PathOf(string name) => Path.Combine(directory, name);

    public UpdateState ReadState() => Read<UpdateState>("state.json") ?? UpdateState.Initial;
    public void WriteState(UpdateState state) => Write("state.json", state);
    public UpdateSettings ReadSettings() => Read<UpdateSettings>("settings.json") is { Hour: >= 0 and <= 23 } s ? s : UpdateSettings.Default;
    public void WriteSettings(UpdateSettings settings) => Write("settings.json", settings);

    public void Send(UpdateRequest request) => Write("request.json", request.ToString());

    public UpdateRequest? Take()
    {
        var text = Read<string>("request.json");
        if (text is null) return null;
        File.Delete(PathOf("request.json"));
        return Enum.TryParse<UpdateRequest>(text, out var r) ? r : null;
    }

    private T? Read<T>(string name) where T : class
    {
        try { return File.Exists(PathOf(name)) ? JsonSerializer.Deserialize<T>(File.ReadAllText(PathOf(name)), Json) : null; }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    private void Write<T>(string name, T value)
    {
        Directory.CreateDirectory(directory);
        var temp = PathOf($"{name}.{Environment.ProcessId}.tmp");
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Json));
        File.Move(temp, PathOf(name), overwrite: true);
    }
}
