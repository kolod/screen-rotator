using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using ScreenRotator.App.ViewModels;

namespace ScreenRotator.App;

/// <summary>Devices, their monitor links and the list of displays.</summary>
public sealed partial class MainPage : Page
{
    public MainPageViewModel ViewModel { get; } = App.Instance!.Services.GetRequiredService<MainPageViewModel>();

    public MainPage()
    {
        InitializeComponent();
    }
}
