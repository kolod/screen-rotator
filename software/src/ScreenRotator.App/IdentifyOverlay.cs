using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using ScreenRotator.App.Services;
using Windows.Graphics;

namespace ScreenRotator.App;

/// <summary>Shows a big number in the corner of each monitor for a few seconds, like Windows' "Identify".</summary>
internal static class IdentifyOverlay
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(3);

    /// <summary>Size of each label in physical pixels; the content scales to fit.</summary>
    private const int Width = 300, Height = 220, Margin = 48;

    public static void Show(IReadOnlyList<(int Number, DisplayInfo Display)> displays)
    {
        var windows = new List<Window>();
        foreach (var (number, display) in displays)
        {
            var window = new Window
            {
                Content = new Border
                {
                    Background = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"],
                    Padding = new Thickness(16),
                    Child = new Viewbox
                    {
                        Child = new StackPanel
                        {
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = number.ToString(System.Globalization.CultureInfo.CurrentCulture),
                                    FontSize = 120,
                                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                                    HorizontalAlignment = HorizontalAlignment.Center,
                                    Foreground = new SolidColorBrush(Colors.White),
                                },
                                new TextBlock
                                {
                                    Text = display.Name,
                                    FontSize = 24,
                                    HorizontalAlignment = HorizontalAlignment.Center,
                                    Foreground = new SolidColorBrush(Colors.White),
                                },
                            },
                        },
                    },
                },
            };

            var presenter = OverlappedPresenter.Create();
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            window.AppWindow.SetPresenter(presenter);
            window.AppWindow.IsShownInSwitchers = false;
            window.AppWindow.MoveAndResize(new RectInt32(display.X + Margin, display.Y + Margin, Width, Height));
            window.AppWindow.Show(activateWindow: false);
            windows.Add(window);
        }

        var timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = Duration;
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            foreach (var window in windows) window.Close();
        };
        timer.Start();
    }
}
