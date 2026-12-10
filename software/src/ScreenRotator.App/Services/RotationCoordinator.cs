using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScreenRotator.Core.Devices;

namespace ScreenRotator.App.Services;

/// <summary>Rotates the linked monitor when a device reports a new rotation.</summary>
public sealed partial class RotationCoordinator(
    DeviceRegistry registry,
    SettingsService settings,
    DisplayService displays,
    ILogger<RotationCoordinator> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        registry.DeviceUpdated += OnDeviceUpdated;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        registry.DeviceUpdated -= OnDeviceUpdated;
        return Task.CompletedTask;
    }

    /// <summary>Applies a device's current rotation now, e.g. right after linking it.</summary>
    public void Apply(DeviceState device)
    {
        var current = settings.Current;
        if (current.Paused) return;
        if (current.FindLink(device.Id) is not { } link)
        {
            LogNotLinked(device.Id);
            return;
        }
        displays.SetRotation(link.MonitorId, device.Rotation);
    }

    private void OnDeviceUpdated(object? sender, DeviceUpdate update)
    {
        if (update.RotationChanged) Apply(update.Device);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Device {Id} is not linked to a monitor")]
    private partial void LogNotLinked(string id);
}
