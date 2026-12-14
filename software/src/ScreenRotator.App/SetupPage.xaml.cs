using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using ScreenRotator.App.ViewModels;

namespace ScreenRotator.App;

/// <summary>Setup wizard for one device. Navigated to with the device id as the parameter.</summary>
public sealed partial class SetupPage : Page
{
    public SetupViewModel ViewModel { get; } = App.Instance!.Services.GetRequiredService<SetupViewModel>();

    public SetupPage()
    {
        InitializeComponent();
        ViewModel.Finished += (_, _) =>
        {
            if (Frame.CanGoBack) Frame.GoBack();
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.InitializeAsync((string)e.Parameter);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.Dispose();
    }
}
