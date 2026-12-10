using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace ScreenRotator.App;

/// <summary>
/// Entry point. Only one instance runs: starting the exe again (e.g. from the
/// Start menu while it sits in the tray) hands over to the running instance,
/// which opens its window.
/// </summary>
public static class Program
{
    private const string InstanceKey = "ScreenRotator.Main";

    [STAThread]
    public static int Main()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        var instance = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (!instance.IsCurrent)
        {
            // Redirect off the STA thread: waiting on it here would deadlock.
            var args = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(() => instance.RedirectActivationToAsync(args).AsTask()).Wait();
            return 0;
        }

        instance.Activated += (_, _) => App.Instance?.ShowMainWindow();

        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }
}
