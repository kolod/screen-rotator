using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using ScreenRotator.App.Services;
using ScreenRotator.App.ViewModels;
using ScreenRotator.Core.Devices;
using ScreenRotator.Core.Settings;

namespace ScreenRotator.App;

/// <summary>
/// Tray application: starts hidden with an icon in the notification area.
/// The window opens from the tray, on a second launch, or on first run.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "Lives for the whole process; the tray icon is disposed in ExitAsync.")]
public partial class App : Application
{
    private readonly IHost _host;
    private TrayIcon? _tray;
    private MainWindow? _window;

    public App()
    {
        InitializeComponent();
        Instance = this;
        _host = BuildHost();
        UnhandledException += (_, e) => LogUnhandled(Services.GetRequiredService<ILogger<App>>(), e.Exception);
    }

    public static App? Instance { get; private set; }

    public IServiceProvider Services => _host.Services;

    public DispatcherQueue Dispatcher { get; private set; } = null!;

    private static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.SetMinimumLevel(LogLevel.Debug);

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(new SettingsStore(SettingsStore.DefaultPath));
        builder.Services.AddSingleton<SettingsService>();
        builder.Services.AddSingleton<DeviceRegistry>();
        builder.Services.AddSingleton<DisplayService>();

        builder.Services.AddSingleton<DeviceListener>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<DeviceListener>());
        builder.Services.AddSingleton<RotationCoordinator>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<RotationCoordinator>());

        builder.Services.AddTransient<MainPageViewModel>();
        builder.Services.AddTransient<SetupViewModel>();
        return builder.Build();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        Dispatcher = DispatcherQueue.GetForCurrentThread();
        _tray = new TrayIcon(this, Services.GetRequiredService<SettingsService>());

        await _host.StartAsync();

        // First run: nothing linked yet, so show the window instead of hiding in the tray.
        if (Services.GetRequiredService<SettingsService>().Current.Links.Count == 0)
        {
            ShowMainWindow();
        }
    }

    /// <summary>Opens (or brings to front) the main window. Safe to call from any thread.</summary>
    public void ShowMainWindow()
    {
        Dispatcher.TryEnqueue(() =>
        {
            _window ??= new MainWindow();
            _window.ShowAndActivate();
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private static partial void LogUnhandled(ILogger logger, Exception exception);

    public async Task ExitAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
        _tray?.Dispose();
        _window?.CloseForExit();
        Exit();
    }
}
