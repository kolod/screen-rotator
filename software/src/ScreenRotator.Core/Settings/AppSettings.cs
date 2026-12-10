using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScreenRotator.Core.Settings;

/// <summary>Links a device to the monitor it is plugged into.</summary>
/// <param name="DeviceId">Device id, e.g. <c>screen-rotator-b9c4</c>.</param>
/// <param name="MonitorId">Stable monitor device interface path (survives display renumbering).</param>
public sealed record DeviceLink(string DeviceId, string MonitorId);

public sealed record AppSettings
{
    /// <summary>UDP port the devices send to. Must match the device setting.</summary>
    public int Port { get; init; } = 4210;

    /// <summary>When true, messages are received but no display is rotated.</summary>
    public bool Paused { get; init; }

    public IReadOnlyList<DeviceLink> Links { get; init; } = [];

    public DeviceLink? FindLink(string deviceId) => Links.FirstOrDefault(l => l.DeviceId == deviceId);

    /// <summary>Returns a copy with the device linked to the monitor, or unlinked when <paramref name="monitorId"/> is null.</summary>
    public AppSettings WithLink(string deviceId, string? monitorId)
    {
        var others = Links.Where(l => l.DeviceId != deviceId);
        return this with { Links = monitorId is null ? [.. others] : [.. others, new DeviceLink(deviceId, monitorId)] };
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;

/// <summary>Loads and saves <see cref="AppSettings"/> as JSON.</summary>
public sealed class SettingsStore(string path)
{
    public string Path { get; } = path;

    /// <summary>Default location: %LOCALAPPDATA%\ScreenRotator\settings.json.</summary>
    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenRotator", "settings.json");

    /// <summary>Returns the saved settings, or defaults when the file is missing or unreadable.</summary>
    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(Path)) return new AppSettings();
            using var stream = File.OpenRead(Path);
            return JsonSerializer.Deserialize(stream, SettingsJsonContext.Default.AppSettings) ?? new AppSettings();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    /// <summary>Writes atomically: a temp file replaces the old one, so a crash never leaves half a file.</summary>
    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, settings, SettingsJsonContext.Default.AppSettings);
        }
        File.Move(temp, Path, overwrite: true);
    }
}
