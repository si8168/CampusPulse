using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class AdminModerationPage : ContentPage
{
    private readonly AdminModerationViewModel _viewModel;

    public AdminModerationPage(AdminModerationViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
