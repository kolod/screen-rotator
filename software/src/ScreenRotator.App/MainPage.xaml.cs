using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using ScreenRotator.App.ViewModels;

namespace ScreenRotator.App;

/// <summary>Devices, the monitors they control and the list of displays. Cached, so it keeps its view model.</summary>
public sealed partial class MainPage : Page
{
    public MainPageViewModel ViewModel { get; } = App.Instance!.Services.GetRequiredService<MainPageViewModel>();

    public MainPage()
    {
        InitializeComponent();
        ViewModel.SetupRequested += (_, deviceId) => Frame.Navigate(typeof(SetupPage), deviceId);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.NavigationMode == NavigationMode.Back) _ = ViewModel.RefreshDisplaysAsync();
    }
}
