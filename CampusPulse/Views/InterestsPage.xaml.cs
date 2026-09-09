using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class InterestsPage : ContentPage
{
    private readonly InterestsViewModel _viewModel;

    public InterestsPage(InterestsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadInterestsAsync();
    }
}
