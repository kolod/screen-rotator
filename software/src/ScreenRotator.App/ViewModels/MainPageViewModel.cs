using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using ScreenRotator.App.Services;
using ScreenRotator.Core;
using ScreenRotator.Core.Devices;
using ScreenRotator.Core.Settings;

namespace ScreenRotator.App.ViewModels;

public sealed partial class DisplayItemViewModel(DisplayInfo display, string? linkedDevice) : ObservableObject
{
    public DisplayInfo Display { get; } = display;
    public string Name => Display.Name;
    public string Details =>
        $"{Display.Width} × {Display.Height} · {Display.Rotation.ToDisplayString()}{(Display.IsPrimary ? " · primary" : "")} · {Display.AdapterName}"
        + (linkedDevice is null ? " · no device" : $" · {linkedDevice}");
}

public sealed partial class DeviceItemViewModel(MainPageViewModel owner, DeviceState state) : ObservableObject
{
    public string Id { get; } = state.Id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    public partial DeviceState State { get; set; } = state;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    public partial bool IsOnline { get; set; }

    /// <summary>The linked monitor and its rotation, or a hint to set the device up.</summary>
    [ObservableProperty]
    public partial string LinkText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SetupLabel))]
    public partial bool IsLinked { get; set; }

    public string SetupLabel => IsLinked ? "Recalibrate" : "Set up";

    public string Status => $"{(IsOnline ? "Online" : "Offline")} · {State.Address}";

    [RelayCommand]
    private void Setup() => owner.RequestSetup(Id);

    [RelayCommand]
    private void Unlink() => owner.Unlink(Id);
}

public sealed partial class MainPageViewModel : ObservableObject, IDisposable
{
    private readonly DeviceRegistry _registry;
    private readonly SettingsService _settings;
    private readonly DisplayService _displays;
    private readonly RotationCoordinator _coordinator;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly DispatcherQueueTimer _timer;
    private IReadOnlyList<DisplayInfo> _displayList = [];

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

    /// <summary>The user wants to set up (or recalibrate) a device; the page navigates to the wizard.</summary>
    public event EventHandler<string>? SetupRequested;

    public ObservableCollection<DeviceItemViewModel> Devices { get; } = [];
    public ObservableCollection<DisplayItemViewModel> Displays { get; } = [];

    public string ListenerStatus { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoDevices))]
    public partial int DeviceCount { get; set; }

    public bool HasNoDevices => DeviceCount == 0;

    [ObservableProperty]
    public partial bool Paused { get; set; }

    partial void OnPausedChanged(bool value) => _settings.Update(s => s with { Paused = value });

    [RelayCommand]
    public async Task RefreshDisplaysAsync()
    {
        _displayList = await _displays.GetDisplaysAsync();
        Displays.Clear();
        foreach (var d in _displayList)
        {
            Displays.Add(new DisplayItemViewModel(d, _settings.Current.FindLinkForMonitor(d.MonitorId)?.DeviceId));
        }
        foreach (var device in Devices) UpdateLink(device);
    }

    internal void RequestSetup(string deviceId) => SetupRequested?.Invoke(this, deviceId);

    internal void Unlink(string deviceId) => _settings.Update(s => s.WithoutLink(deviceId));

    private void UpdateLink(DeviceItemViewModel device)
    {
        var link = _settings.Current.FindLink(device.Id);
        device.IsLinked = link is not null;
        if (link is null)
        {
            device.LinkText = "Not set up: this device rotates nothing yet.";
            return;
        }

        var display = _displayList.FirstOrDefault(d => d.MonitorId == link.MonitorId);
        var monitor = display is null ? "Disconnected monitor" : $"{display.Name} ({display.AdapterName})";
        if (link.Calibration is null)
        {
            device.LinkText = $"{monitor} · needs recalibration";
            return;
        }
        var position = _coordinator.RotationFor(device.State)?.ToDisplayString() ?? "between positions";
        device.LinkText = $"{monitor} · device says {position}";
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
        }
        var before = _coordinator.RotationFor(item.State);
        item.State = update.Device;
        item.IsOnline = true;
        DeviceCount = Devices.Count;
        UpdateLink(item);
        if (_coordinator.RotationFor(item.State) != before) _ = RefreshDisplaysAsync();  // its monitor may have rotated
    });

    private void OnSettingsChanged(object? sender, AppSettings settings) => _dispatcher.TryEnqueue(() =>
    {
        if (Paused != settings.Paused) Paused = settings.Paused;
        _ = RefreshDisplaysAsync();
    });

    public void Dispose()
    {
        _timer.Stop();
        _registry.DeviceUpdated -= OnDeviceUpdated;
        _settings.Changed -= OnSettingsChanged;
    }
}
