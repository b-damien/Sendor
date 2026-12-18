using Sendor.App.ViewModels;

namespace Sendor.App.Views;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;

    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    private void OnToggleWindowClicked(object? sender, EventArgs e)
    {
        Window? window = GetParentWindow();
        if (window is null)
        {
            return;
        }

        if (window.DisplayDensity > 0)
        {
            bool isMaximized = window.Width >= 1400 && window.Height >= 850;
            window.Width = isMaximized ? 1100 : 1600;
            window.Height = isMaximized ? 720 : 960;
        }
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        await _viewModel.DisposeAsync();
    }
}