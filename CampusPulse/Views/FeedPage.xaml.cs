using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class FeedPage : ContentPage
{
    private readonly FeedViewModel _viewModel;

    public FeedPage(FeedViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadPostsAsync();
    }

    private async void OnEditPostClicked(object sender, EventArgs e) =>
        await NavigateToPostPageAsync(sender, "EditPostPage");

    private async void OnDeletePostClicked(object sender, EventArgs e) =>
        await NavigateToPostPageAsync(sender, "DeletePostPage");

    private async void OnReportPostClicked(object sender, EventArgs e) =>
        await NavigateToPostPageAsync(sender, "ReportPostPage");

    private static async Task NavigateToPostPageAsync(object sender, string route)
    {
        if (sender is Button { CommandParameter: int postId })
            await Shell.Current.GoToAsync($"{route}?postId={postId}");
    }
}
