using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using ScreenRotator.App.Services;
using ScreenRotator.Core;
using ScreenRotator.Core.Devices;
using ScreenRotator.Core.Settings;

namespace ScreenRotator.App.ViewModels;

/// <summary>A choice in a device's "monitor" drop-down. <see cref="MonitorId"/> null = not linked.</summary>
public sealed record MonitorOption(string? MonitorId, string Label)
{
    public static readonly MonitorOption None = new(null, "Not linked");
    public override string ToString() => Label;
}

public sealed partial class DisplayItemViewModel(DisplayInfo display) : ObservableObject
{
    public DisplayInfo Display { get; } = display;
    public string Name => Display.Name;
    public string Details =>
        $"{Display.Width} × {Display.Height} · {Display.Rotation.ToDisplayString()}{(Display.IsPrimary ? " · primary" : "")} · {Display.AdapterName}";
}

public sealed partial class DeviceItemViewModel : ObservableObject
{
    private readonly MainPageViewModel _owner;
    private bool _syncing;

    public DeviceItemViewModel(MainPageViewModel owner, DeviceState state)
    {
        _owner = owner;
        Id = state.Id;
        State = state;
    }

    public string Id { get; }

    public ObservableCollection<MonitorOption> MonitorOptions => _owner.MonitorOptions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Details))]
    public partial DeviceState State { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Details))]
    public partial bool IsOnline { get; set; }

    [ObservableProperty]
    public partial MonitorOption? SelectedMonitor { get; set; }

    public string Details =>
        $"{(IsOnline ? "Online" : "Offline")} · {State.Rotation.ToDisplayString()} · {State.Address}";

    /// <summary>Sets the selection from settings without treating it as a user change.</summary>
    internal void SyncSelection(MonitorOption option)
    {
        _syncing = true;
        SelectedMonitor = option;
        _syncing = false;
    }

    partial void OnSelectedMonitorChanged(MonitorOption? value)
    {
        if (!_syncing && value is not null) _owner.Link(this, value.MonitorId);
    }
}

public sealed partial class MainPageViewModel : ObservableObject, IDisposable
{
    private readonly DeviceRegistry _registry;
    private readonly SettingsService _settings;
    private readonly DisplayService _displays;
    private readonly RotationCoordinator _coordinator;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly DispatcherQueueTimer _timer;

    public MainPageViewModel(
        DeviceRegistry registry,
        SettingsService settings,
        DisplayService displays,
        RotationCoordinator coordinator,
        DeviceListener listener)
    {
        _registry = registry;
        _settings = settings;
        _displays = displays;
        _coordinator = coordinator;

        Paused = settings.Current.Paused;
        ListenerStatus = listener.Error is { } error
            ? $"Cannot listen on UDP port {listener.Port}: {error}"
            : $"Listening for devices on UDP port {listener.Port}";

        _registry.DeviceUpdated += OnDeviceUpdated;
        _settings.Changed += OnSettingsChanged;

        // Online/offline needs a clock: refresh every 2 s.
        _timer = _dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(2);
        _timer.Tick += (_, _) => RefreshOnline();
        _timer.Start();

        foreach (var device in _registry.Devices) Devices.Add(new DeviceItemViewModel(this, device));
        RefreshOnline();
        _ = RefreshDisplaysAsync();
    }

    public ObservableCollection<DeviceItemViewModel> Devices { get; } = [];
    public ObservableCollection<DisplayItemViewModel> Displays { get; } = [];
    public ObservableCollection<MonitorOption> MonitorOptions { get; } = [MonitorOption.None];

    public string ListenerStatus { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoDevices))]
    public partial int DeviceCount { get; set; }

    public bool HasNoDevices => DeviceCount == 0;

    [ObservableProperty]
    public partial bool Paused { get; set; }

    partial void OnPausedChanged(bool value) => _settings.Update(s => s with { Paused = value });

    [RelayCommand]
    private async Task RefreshDisplaysAsync()
    {
        var displays = await _displays.GetDisplaysAsync();
        Displays.Clear();
        foreach (var d in displays) Displays.Add(new DisplayItemViewModel(d));

        MonitorOptions.Clear();
        MonitorOptions.Add(MonitorOption.None);
        foreach (var d in displays) MonitorOptions.Add(new MonitorOption(d.MonitorId, $"{d.Name} ({d.AdapterName})"));
        SyncSelections();
    }

    internal void Link(DeviceItemViewModel device, string? monitorId)
    {
        _settings.Update(s => s.WithLink(device.Id, monitorId));
        if (monitorId is not null) _coordinator.Apply(device.State);
    }

    private void SyncSelections()
    {
        foreach (var device in Devices)
        {
            var monitorId = _settings.Current.FindLink(device.Id)?.MonitorId;
            device.SyncSelection(MonitorOptions.FirstOrDefault(o => o.MonitorId == monitorId)
                                 ?? new MonitorOption(monitorId, "Disconnected monitor"));
        }
    }

    private void RefreshOnline()
    {
        foreach (var device in Devices) device.IsOnline = _registry.IsOnline(device.State);
        DeviceCount = Devices.Count;
    }

    private void OnDeviceUpdated(object? sender, DeviceUpdate update) => _dispatcher.TryEnqueue(() =>
    {
        var item = Devices.FirstOrDefault(d => d.Id == update.Device.Id);
        if (item is null)
        {
            item = new DeviceItemViewModel(this, update.Device);
            Devices.Add(item);
            SyncSelections();
        }
        item.State = update.Device;
        item.IsOnline = true;
        DeviceCount = Devices.Count;
        if (update.RotationChanged) _ = RefreshDisplaysAsync();  // a monitor may have rotated
    });

    private void OnSettingsChanged(object? sender, AppSettings settings) => _dispatcher.TryEnqueue(() =>
    {
        if (Paused != settings.Paused) Paused = settings.Paused;
    });

    public void Dispose()
    {
        _timer.Stop();
        _registry.DeviceUpdated -= OnDeviceUpdated;
        _settings.Changed -= OnSettingsChanged;
    }
}
