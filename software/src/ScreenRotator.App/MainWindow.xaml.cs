using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace ScreenRotator.App;

/// <summary>Settings window. Closing it hides it: the app keeps running in the tray.</summary>
public sealed partial class MainWindow : Window
{
    private bool _exiting;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new Windows.Graphics.SizeInt32(900, 700));
        AppWindow.Closing += OnClosing;

        RootFrame.Navigate(typeof(MainPage));
    }

    public void ShowAndActivate()
    {
        AppWindow.Show();
        Activate();
    }

    /// <summary>Closes the window for real when the app exits.</summary>
    public void CloseForExit()
    {
        _exiting = true;
        Close();
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_exiting) return;
        args.Cancel = true;
        sender.Hide();
    }
}
