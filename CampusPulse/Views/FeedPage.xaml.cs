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
        await NavigateToPostPageAsync(sender, nameof(EditPostPage));

    private async void OnCreatePostClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync(nameof(CreatePostPage));

    private static void OnPostMenuClicked(object sender, EventArgs e)
    {
        if (sender is Button button && button.Parent?.Parent?.Parent is Grid grid)
        {
            var menu = grid.Children.OfType<Border>().First();
            menu.IsVisible = !menu.IsVisible;
        }
    }

    private async void OnDeletePostClicked(object sender, EventArgs e)
    {
        var postId = GetPostId(sender);
        if (postId <= 0 ||
            !await DisplayAlert("Delete Post", "Are you sure you want to delete this post?", "Delete", "Cancel"))
            return;

        if (!await _viewModel.DeletePostAsync(postId))
        {
            await DisplayAlert("Unable to Delete Post", "You no longer have permission to delete this post.", "OK");
            return;
        }

        await _viewModel.LoadPostsAsync();
    }

    private async void OnLikePostClicked(object sender, EventArgs e)
    {
        var postId = GetPostId(sender);
        if (postId <= 0)
            return;

        var result = await _viewModel.ToggleLikeAsync(postId);
        if (!result.Success)
            await DisplayAlert("Unable to Like Post", result.Message, "OK");
    }

    private async void OnReportPostClicked(object sender, EventArgs e) =>
        await NavigateToPostPageAsync(sender, nameof(ReportPostPage));

    private async void OnViewPostClicked(object sender, EventArgs e) =>
        await NavigateToPostPageAsync(sender, nameof(PostDetailPage));

    private static async Task NavigateToPostPageAsync(object sender, string route)
    {
        var postId = GetPostId(sender);
        if (postId > 0)
            await Shell.Current.GoToAsync($"{route}?postId={postId}");
    }

    private static int GetPostId(object sender) => sender switch
    {
        Button { CommandParameter: int postId } => postId,
        _ => 0
    };
}
