using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json;

namespace ScreenRotator.Core.Protocol;

/// <summary>
/// A message from a device: <c>{"id":"screen-rotator-b9c4","g":[-0.922,-0.367,-0.122]}</c>, sent by UDP
/// when the device comes to rest in a new position and every few seconds as a heartbeat.
/// <see cref="Gravity"/> is the accelerometer reading in g, in the device's own axes: the device
/// does not know how it is mounted, the app works out the rotation from its calibration.
/// See firmware/readme.md.
/// </summary>
public sealed record DeviceMessage(string Id, Vector3 Gravity);

public static class DeviceMessageParser
{
    public const int MaxIdLength = 64;

    /// <summary>The sensor measures up to ±2 g per axis; anything longer is not a gravity reading.</summary>
    public const float MaxGravityLength = 4f;

    /// <summary>
    /// Parses a UTF-8 JSON datagram. Returns false for anything malformed, a <c>g</c> that is not
    /// three finite numbers, and oversized ids. Unknown properties are ignored so the firmware can add fields.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<byte> utf8Json, [NotNullWhen(true)] out DeviceMessage? message)
    {
        message = null;
        string? id = null;
        Vector3? gravity = null;

        try
        {
            var reader = new Utf8JsonReader(utf8Json);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                return false;

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                if (reader.ValueTextEquals("id"u8))
                {
                    if (!reader.Read() || reader.TokenType != JsonTokenType.String) return false;
                    id = reader.GetString();
                }
                else if (reader.ValueTextEquals("g"u8))
                {
                    if (!TryReadVector(ref reader, out var g)) return false;
                    gravity = g;
                }
                else
                {
                    reader.Read();
                    reader.Skip();
                }
            }
        }
        catch (JsonException)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(id) || id.Length > MaxIdLength) return false;
        if (gravity is not { } v || !float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z)
            || v.Length() > MaxGravityLength)
            return false;

        message = new DeviceMessage(id, v);
        return true;
    }

    private static bool TryReadVector(ref Utf8JsonReader reader, out Vector3 vector)
    {
        vector = default;
        Span<float> v = stackalloc float[3];
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray) return false;
        for (var i = 0; i < 3; i++)
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetSingle(out v[i]))
                return false;
        }
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) return false;
        vector = new Vector3(v[0], v[1], v[2]);
        return true;
    }
}
