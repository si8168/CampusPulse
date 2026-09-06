using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class CreatePostPage : ContentPage
{
    private readonly CreatePostViewModel _viewModel;

    public CreatePostPage(CreatePostViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
