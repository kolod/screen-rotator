using System.Net;

namespace ScreenRotator.Core.Devices;

/// <summary>A device seen on the network.</summary>
public sealed record DeviceState(string Id, IPAddress Address, Rotation Rotation, DateTimeOffset LastSeen);

/// <summary>Raised for every message; <see cref="RotationChanged"/> marks a new rotation.</summary>
public sealed record DeviceUpdate(DeviceState Device, bool IsNew, bool RotationChanged);

/// <summary>
/// Keeps the last known state of every device. Thread-safe: the network listener
/// calls <see cref="Process"/> from a background thread.
/// </summary>
public sealed class DeviceRegistry(TimeProvider time)
{
    /// <summary>A device is offline after this long without a message (it sends one every 5 s).</summary>
    public static readonly TimeSpan OfflineAfter = TimeSpan.FromSeconds(15);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, DeviceState> _devices = new(StringComparer.Ordinal);

    public event EventHandler<DeviceUpdate>? DeviceUpdated;

    public DeviceUpdate Process(Protocol.DeviceMessage message, IPAddress from)
    {
        DeviceUpdate update;
        lock (_lock)
        {
            var known = _devices.TryGetValue(message.Id, out var previous);
            var state = new DeviceState(message.Id, from, message.Rotation, time.GetUtcNow());
            _devices[message.Id] = state;
            update = new DeviceUpdate(state, IsNew: !known, RotationChanged: !known || previous!.Rotation != message.Rotation);
        }
        DeviceUpdated?.Invoke(this, update);
        return update;
    }

    public IReadOnlyList<DeviceState> Devices
    {
        get
        {
            lock (_lock) return [.. _devices.Values.OrderBy(d => d.Id, StringComparer.Ordinal)];
        }
    }

    public bool IsOnline(DeviceState device) => time.GetUtcNow() - device.LastSeen < OfflineAfter;
}
