using System.Net;
using System.Numerics;

namespace ScreenRotator.Core.Devices;

/// <summary>A device seen on the network, with its last gravity reading.</summary>
public sealed record DeviceState(string Id, IPAddress Address, Vector3 Gravity, DateTimeOffset LastSeen);

/// <summary>Raised for every message, heartbeats included.</summary>
public sealed record DeviceUpdate(DeviceState Device, bool IsNew);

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
            var known = _devices.ContainsKey(message.Id);
            var state = new DeviceState(message.Id, from, message.Gravity, time.GetUtcNow());
            _devices[message.Id] = state;
            update = new DeviceUpdate(state, IsNew: !known);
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

    public DeviceState? Find(string id)
    {
        lock (_lock) return _devices.GetValueOrDefault(id);
    }

    public bool IsOnline(DeviceState device) => time.GetUtcNow() - device.LastSeen < OfflineAfter;
}
