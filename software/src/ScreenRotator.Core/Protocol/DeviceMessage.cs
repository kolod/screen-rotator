using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace ScreenRotator.Core.Protocol;

/// <summary>
/// A message from a device: <c>{"id":"screen-rotator-b9c4","rotation":90}</c>, sent by UDP
/// on every rotation change and every few seconds as a heartbeat.
/// See firmware/readme.md.
/// </summary>
public sealed record DeviceMessage(string Id, Rotation Rotation);

public static class DeviceMessageParser
{
    public const int MaxIdLength = 64;

    /// <summary>
    /// Parses a UTF-8 JSON datagram. Returns false for anything malformed, unknown
    /// rotation values (including -1, "unknown") and oversized ids.
    /// Unknown properties are ignored so the firmware can add fields.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<byte> utf8Json, [NotNullWhen(true)] out DeviceMessage? message)
    {
        message = null;
        string? id = null;
        int? degrees = null;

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
                else if (reader.ValueTextEquals("rotation"u8))
                {
                    if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var d))
                        return false;
                    degrees = d;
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
        if (degrees is not { } deg || !RotationExtensions.TryFromDegrees(deg, out var rotation)) return false;

        message = new DeviceMessage(id, rotation);
        return true;
    }
}
