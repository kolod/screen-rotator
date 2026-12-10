using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using Microsoft.UI.Xaml.Controls;
using ScreenRotator.App.Services;
using ScreenRotator.Core.Settings;

namespace ScreenRotator.App;

/// <summary>Notification area icon: double-click opens the window; right-click shows the menu.</summary>
public sealed partial class TrayIcon : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly MenuFlyoutItem _pauseItem;
    private readonly SettingsService _settings;

    public TrayIcon(App app, SettingsService settings)
    {
        _settings = settings;

        _pauseItem = new MenuFlyoutItem { Command = new RelayCommand(TogglePause) };
        var menu = new MenuFlyout();
        menu.Items.Add(new MenuFlyoutItem { Text = "Open Screen Rotator", Command = new RelayCommand(app.ShowMainWindow) });
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(new MenuFlyoutItem { Text = "Exit", Command = new AsyncRelayCommand(app.ExitAsync) });

        _icon = new TaskbarIcon
        {
            Icon = new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico")),
            ContextFlyout = menu,
            DoubleClickCommand = new RelayCommand(app.ShowMainWindow),
            NoLeftClickDelay = true,
        };
        UpdateState(settings.Current);
        settings.Changed += OnSettingsChanged;

        // No efficiency mode: the app must react to device messages promptly.
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    private void TogglePause() => _settings.Update(s => s with { Paused = !s.Paused });

    private void OnSettingsChanged(object? sender, AppSettings settings) =>
        App.Instance?.Dispatcher.TryEnqueue(() => UpdateState(settings));

    private void UpdateState(AppSettings settings)
    {
        _pauseItem.Text = settings.Paused ? "Resume automatic rotation" : "Pause automatic rotation";
        _icon.ToolTipText = settings.Paused ? "Screen Rotator (paused)" : "Screen Rotator";
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _icon.Dispose();
    }
}
