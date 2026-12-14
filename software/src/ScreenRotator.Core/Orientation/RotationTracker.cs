using System.Numerics;

namespace ScreenRotator.Core.Orientation;

/// <summary>
/// Remembers the last rotation worked out for each device, so a monitor is rotated only when its
/// position changes, not on every heartbeat (a manual change in Windows settings stays until the
/// monitor is turned). No time debounce: the device reports only once it is at rest.
/// Thread-safe.
/// </summary>
public sealed class RotationTracker
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Rotation> _last = new(StringComparer.Ordinal);

    /// <summary>
    /// Returns true with the new rotation when the reading maps to a rotation different from the
    /// last one for this device (or the first one). Readings between positions change nothing.
    /// </summary>
    public bool TryUpdate(string deviceId, Vector3 gravity, Calibration calibration, out Rotation rotation)
    {
        if (calibration.Classify(gravity) is not { } r)
        {
            rotation = default;
            return false;
        }
        rotation = r;
        lock (_lock)
        {
            if (_last.TryGetValue(deviceId, out var last) && last == r) return false;
            _last[deviceId] = r;
            return true;
        }
    }

    /// <summary>Forgets a device, so its next reading is applied even if unchanged.</summary>
    public void Forget(string deviceId)
    {
        lock (_lock) _last.Remove(deviceId);
    }

    public void Clear()
    {
        lock (_lock) _last.Clear();
    }
}
