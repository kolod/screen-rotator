using System.Collections.ObjectModel;
using System.Numerics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using ScreenRotator.App.Services;
using ScreenRotator.Core;
using ScreenRotator.Core.Devices;
using ScreenRotator.Core.Orientation;
using ScreenRotator.Core.Settings;

namespace ScreenRotator.App.ViewModels;

public enum SetupStep { Monitor, Landscape, Portrait, Confirm }

/// <param name="Number">The number shown on the monitor by "Identify".</param>
public sealed record DisplayChoice(int Number, DisplayInfo Display, string? LinkedDevice)
{
    public string Label => $"{Number}.  {Display.Name} ({Display.AdapterName}, {Display.Width} × {Display.Height})";

    public string Note => LinkedDevice is null ? "" : $"Now controlled by {LinkedDevice}: setting up this device replaces it.";
}

/// <summary>
/// Setup of one device: pick its monitor, then read the device with the monitor in landscape and in
/// portrait, then ask which Windows portrait shows the picture upright. Saves the link only at the end.
/// </summary>
public sealed partial class SetupViewModel : ObservableObject, IDisposable
{
    /// <summary>The device repeats its reading every 5 s; wait a little longer for one.</summary>
    private static readonly TimeSpan ReadingTimeout = TimeSpan.FromSeconds(8);

    private readonly DeviceRegistry _registry;
    private readonly SettingsService _settings;
    private readonly DisplayService _displays;
    private readonly RotationCoordinator _coordinator;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private IDisposable? _suspension;
    private Vector3 _landscape;
    private Vector3 _portrait;

    public SetupViewModel(DeviceRegistry registry, SettingsService settings, DisplayService displays, RotationCoordinator coordinator)
    {
        _registry = registry;
        _settings = settings;
        _displays = displays;
        _coordinator = coordinator;
        _registry.DeviceUpdated += OnDeviceUpdated;
    }

    /// <summary>The wizard is over (saved or cancelled): go back.</summary>
    public event EventHandler? Finished;

    public string DeviceId { get; private set; } = "";

    public ObservableCollection<DisplayChoice> Displays { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMonitorStep), nameof(IsLandscapeStep), nameof(IsPortraitStep), nameof(IsConfirmStep), nameof(IsCaptureStep), nameof(StepText))]
    [NotifyCanExecuteChangedFor(nameof(BackCommand))]
    public partial SetupStep Step { get; set; }

    public bool IsMonitorStep => Step == SetupStep.Monitor;
    public bool IsLandscapeStep => Step == SetupStep.Landscape;
    public bool IsPortraitStep => Step == SetupStep.Portrait;
    public bool IsConfirmStep => Step == SetupStep.Confirm;
    public bool IsCaptureStep => Step is SetupStep.Landscape or SetupStep.Portrait;
    public string StepText => $"Step {(int)Step + 1} of 4";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedNote))]
    public partial DisplayChoice? SelectedDisplay { get; set; }

    public string SelectedNote => SelectedDisplay?.Note ?? "";

    /// <summary>The device's latest reading, so the user can see it is alive.</summary>
    [ObservableProperty]
    public partial string Reading { get; set; } = "No reading yet: is the device online?";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CaptureCommand), nameof(BackCommand))]
    public partial bool IsCapturing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; set; } = "";

    public bool HasError => Error.Length > 0;

    /// <summary>The Windows rotation being tried for the calibrated portrait position.</summary>
    [ObservableProperty]
    public partial Rotation PortraitAs { get; set; } = Rotation.Portrait;

    public async Task InitializeAsync(string deviceId)
    {
        DeviceId = deviceId;
        OnPropertyChanged(nameof(DeviceId));
        _suspension = _coordinator.Suspend(deviceId);
        if (_registry.Find(deviceId) is { } device) ShowReading(device);

        var current = _settings.Current.FindLink(deviceId)?.MonitorId;
        var number = 0;
        foreach (var display in await _displays.GetDisplaysAsync())
        {
            var linked = _settings.Current.FindLinkForMonitor(display.MonitorId)?.DeviceId;
            Displays.Add(new DisplayChoice(++number, display, linked == deviceId ? null : linked));
        }
        SelectedDisplay = Displays.FirstOrDefault(d => d.Display.MonitorId == current)
                          ?? (Displays.Count == 1 ? Displays[0] : null);
    }

    [RelayCommand]
    private void Identify() => IdentifyOverlay.Show(Displays.Select(d => (d.Number, d.Display)).ToArray());

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next()
    {
        Error = "";
        Step = SetupStep.Landscape;
    }

    private bool CanGoNext() => SelectedDisplay is not null;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back()
    {
        Error = "";
        Step = Step switch
        {
            SetupStep.Confirm => SetupStep.Portrait,
            SetupStep.Portrait => SetupStep.Landscape,
            _ => SetupStep.Monitor,
        };
    }

    private bool CanGoBack() => Step != SetupStep.Monitor && !IsCapturing;

    [RelayCommand(CanExecute = nameof(CanCapture))]
    private async Task CaptureAsync()
    {
        if (SelectedDisplay is not { } display) return;
        Error = "";
        IsCapturing = true;
        try
        {
            if (await WaitForReadingAsync() is not { } g)
            {
                Error = "No reading from the device. Check that it is online (see the Devices list) and try again.";
                return;
            }
            if (!Calibration.IsAtRest(g))
            {
                Error = "The reading is unsteady. Hold the monitor still and try again.";
                return;
            }

            if (Step == SetupStep.Landscape)
            {
                _landscape = g;
                _displays.SetRotation(display.Display.MonitorId, Rotation.Landscape);
                Step = SetupStep.Portrait;
                return;
            }

            switch (Calibration.Check(_landscape, g))
            {
                case CalibrationCheck.TooClose:
                    Error = "The monitor is in about the same position as for landscape. Turn it to portrait (90°), wait a moment, then capture.";
                    return;
                case CalibrationCheck.TooFar:
                    Error = "The monitor seems to be upside down. Turn it to portrait (90° from landscape), then capture.";
                    return;
                case CalibrationCheck.NotAtRest:
                    Error = "The reading is unsteady. Hold the monitor still and try again.";
                    return;
            }
            _portrait = g;
            PortraitAs = Rotation.Portrait;
            _displays.SetRotation(display.Display.MonitorId, PortraitAs);
            Step = SetupStep.Confirm;
        }
        finally
        {
            IsCapturing = false;
        }
    }

    private bool CanCapture() => !IsCapturing;

    /// <summary>The picture is upright: save.</summary>
    [RelayCommand]
    private void Save()
    {
        if (SelectedDisplay is not { } display) return;
        var calibration = new Calibration(_landscape, _portrait, PortraitAs);
        _settings.Update(s => s.WithLink(new DeviceLink(DeviceId, display.Display.MonitorId, calibration)));
        Finished?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The picture is upside down: try the other portrait.</summary>
    [RelayCommand]
    private void Flip()
    {
        if (SelectedDisplay is not { } display) return;
        PortraitAs = PortraitAs == Rotation.Portrait ? Rotation.PortraitFlipped : Rotation.Portrait;
        _displays.SetRotation(display.Display.MonitorId, PortraitAs);
    }

    [RelayCommand]
    private void Cancel() => Finished?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Waits for the next message from the device. The device sends only when at rest, so the
    /// message is the position the monitor is in now, not one from before it was turned.
    /// </summary>
    private async Task<Vector3?> WaitForReadingAsync()
    {
        var received = new TaskCompletionSource<Vector3>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Handler(object? sender, DeviceUpdate update)
        {
            if (update.Device.Id == DeviceId) received.TrySetResult(update.Device.Gravity);
        }

        _registry.DeviceUpdated += Handler;
        try
        {
            return await received.Task.WaitAsync(ReadingTimeout);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            _registry.DeviceUpdated -= Handler;
        }
    }

    private void OnDeviceUpdated(object? sender, DeviceUpdate update)
    {
        if (update.Device.Id == DeviceId) _dispatcher.TryEnqueue(() => ShowReading(update.Device));
    }

    private void ShowReading(DeviceState device)
    {
        var g = device.Gravity;
        Reading = $"Device reading: x {g.X:+0.00;-0.00} · y {g.Y:+0.00;-0.00} · z {g.Z:+0.00;-0.00} g, at {device.LastSeen.ToLocalTime():HH:mm:ss}";
    }

    public void Dispose()
    {
        _registry.DeviceUpdated -= OnDeviceUpdated;
        _suspension?.Dispose();
        _suspension = null;
    }
}
