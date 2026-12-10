using ScreenRotator.Core.Settings;

namespace ScreenRotator.App.Services;

/// <summary>Holds the current settings and saves every change.</summary>
public sealed class SettingsService
{
    private readonly SettingsStore _store;
    private readonly Lock _lock = new();

    public SettingsService(SettingsStore store)
    {
        _store = store;
        Current = store.Load();
    }

    public AppSettings Current { get; private set; }

    public event EventHandler<AppSettings>? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        AppSettings updated;
        lock (_lock)
        {
            updated = change(Current);
            if (updated == Current) return;
            _store.Save(updated);
            Current = updated;
        }
        Changed?.Invoke(this, updated);
    }
}
