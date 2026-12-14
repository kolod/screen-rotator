using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using ScreenRotator.Core.Orientation;

namespace ScreenRotator.Core.Settings;

/// <summary>Links a device to the one monitor it is plugged into and controls.</summary>
/// <param name="DeviceId">Device id, e.g. <c>screen-rotator-b9c4</c>.</param>
/// <param name="MonitorId">Stable monitor device interface path (survives display renumbering).</param>
/// <param name="Calibration">How the device sits on the monitor. Null (settings from an older version): the monitor is never rotated until the device is set up again.</param>
public sealed record DeviceLink(string DeviceId, string MonitorId, Calibration? Calibration);

public sealed record AppSettings
{
    /// <summary>UDP port the devices send to. Must match the device setting.</summary>
    public int Port { get; init; } = 4210;

    /// <summary>When true, messages are received but no display is rotated.</summary>
    public bool Paused { get; init; }

    public IReadOnlyList<DeviceLink> Links { get; init; } = [];

    public DeviceLink? FindLink(string deviceId) => Links.FirstOrDefault(l => l.DeviceId == deviceId);

    public DeviceLink? FindLinkForMonitor(string monitorId) => Links.FirstOrDefault(l => l.MonitorId == monitorId);

    /// <summary>
    /// Returns a copy with the link added. It replaces the device's old link and any other device's
    /// link to the same monitor: a monitor is controlled by one device only.
    /// </summary>
    public AppSettings WithLink(DeviceLink link) => this with
    {
        Links = [.. Links.Where(l => l.DeviceId != link.DeviceId && l.MonitorId != link.MonitorId), link],
    };

    /// <summary>Returns a copy without the device's link.</summary>
    public AppSettings WithoutLink(string deviceId) => this with
    {
        Links = [.. Links.Where(l => l.DeviceId != deviceId)],
    };
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    Converters = [typeof(Vector3JsonConverter)])]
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

/// <summary>Writes a <see cref="Vector3"/> as <c>[x, y, z]</c>, like the device sends it.</summary>
internal sealed class Vector3JsonConverter : System.Text.Json.Serialization.JsonConverter<Vector3>
{
    public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Expected [x, y, z]");
        Span<float> v = stackalloc float[3];
        for (var i = 0; i < 3; i++)
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.Number) throw new JsonException("Expected a number");
            v[i] = reader.GetSingle();
        }
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) throw new JsonException("Expected ]");
        return new Vector3(v[0], v[1], v[2]);
    }

    public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }
}
