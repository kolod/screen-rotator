using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScreenRotator.Core;
using ScreenRotator.Core.Devices;
using ScreenRotator.Core.Orientation;
using ScreenRotator.Core.Settings;

namespace ScreenRotator.App.Services;

/// <summary>
/// Turns device readings into rotations of the linked monitor. Each device controls only the one
/// monitor it was set up on; monitors without a device are never touched.
/// </summary>
public sealed partial class RotationCoordinator(
    DeviceRegistry registry,
    SettingsService settings,
    DisplayService displays,
    ILogger<RotationCoordinator> logger) : IHostedService
{
    private readonly RotationTracker _tracker = new();
    private readonly Lock _lock = new();
    private readonly HashSet<string> _suspended = new(StringComparer.Ordinal);
    private bool _paused;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _paused = settings.Current.Paused;
        registry.DeviceUpdated += OnDeviceUpdated;
        settings.Changed += OnSettingsChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        registry.DeviceUpdated -= OnDeviceUpdated;
        settings.Changed -= OnSettingsChanged;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Stops rotating the device's monitor until the result is disposed: used while the device is
    /// being set up, when the monitor is turned on purpose. Afterwards the next reading is applied.
    /// </summary>
    public IDisposable Suspend(string deviceId)
    {
        lock (_lock) _suspended.Add(deviceId);
        return new Resume(this, deviceId);
    }

    /// <summary>The rotation a device's last reading stands for, or null if not set up or undecided.</summary>
    public Rotation? RotationFor(DeviceState device) =>
        settings.Current.FindLink(device.Id)?.Calibration?.Classify(device.Gravity);

    private void OnDeviceUpdated(object? sender, DeviceUpdate update)
    {
        var device = update.Device;
        lock (_lock)
        {
            if (_paused || _suspended.Contains(device.Id)) return;
        }
        if (settings.Current.FindLink(device.Id) is not { Calibration: { } calibration } link) return;
        if (!_tracker.TryUpdate(device.Id, device.Gravity, calibration, out var rotation)) return;

        LogApplying(device.Id, (int)rotation);
        if (!displays.SetRotation(link.MonitorId, rotation))
        {
            // Try again on the next heartbeat (e.g. the monitor was off).
            _tracker.Forget(device.Id);
        }
    }

    private void OnSettingsChanged(object? sender, AppSettings current)
    {
        lock (_lock)
        {
            // Resuming: bring every monitor in line with its device on the next heartbeat.
            if (_paused && !current.Paused) _tracker.Clear();
            _paused = current.Paused;
        }
    }

    private sealed class Resume(RotationCoordinator owner, string deviceId) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            lock (owner._lock) owner._suspended.Remove(deviceId);
            owner._tracker.Forget(deviceId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Device {Id}: rotating its monitor to {Degrees} deg")]
    private partial void LogApplying(string id, int degrees);
}
