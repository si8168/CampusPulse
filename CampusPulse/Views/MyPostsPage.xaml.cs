using System.Collections.ObjectModel;
using CampusPulse.Helpers;
using CampusPulse.Services;
using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class MyPostsPage : ContentPage
{
    private readonly PostService _postService;
    private readonly AuthService _authService;
    private readonly List<PostListItemViewModel> _allPosts = [];

    public ObservableCollection<PostListItemViewModel> Posts { get; } = [];

    public MyPostsPage(PostService postService, AuthService authService)
    {
        InitializeComponent();
        _postService = postService;
        _authService = authService;
        BindingContext = this;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadPostsAsync();
    }

    private async Task LoadPostsAsync()
    {
        var currentUser = _authService.CurrentUser;

        _allPosts.Clear();
        Posts.Clear();

        if (currentUser is null || currentUser.UserId <= 0)
            return;

        var posts = await _postService.GetPostsByUserAsync(currentUser.UserId);
        var interactions = await _postService.GetInteractionSummariesAsync(
            posts.Select(post => post.PostId),
            currentUser.UserId);

        foreach (var post in posts)
        {
            _allPosts.Add(new PostListItemViewModel(
                post,
                currentUser.DisplayName,
                interactions.GetValueOrDefault(post.PostId)));
        }

        ApplyFilter(PostSearchBar.Text);
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e) =>
        ApplyFilter(e.NewTextValue);

    private void ApplyFilter(string? searchText)
    {
        Posts.Clear();

        foreach (var item in _allPosts.Where(item =>
                     PostSearch.Matches(item.Post, item.AuthorDisplayName, searchText)))
        {
            Posts.Add(item);
        }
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

        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        if (currentUserId <= 0 ||
            !await _postService.DeleteOwnedPostAsync(postId, currentUserId))
        {
            await DisplayAlert("Unable to Delete Post", "You no longer have permission to delete this post.", "OK");
            return;
        }

        await LoadPostsAsync();
    }

    private async void OnLikePostClicked(object sender, EventArgs e)
    {
        var postId = GetPostId(sender);
        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        if (postId <= 0 || currentUserId <= 0)
            return;

        var interactions = await _postService.ToggleLikeAsync(postId, currentUserId);
        if (interactions is null)
        {
            await DisplayAlert("Unable to Like Post", "This post is no longer available.", "OK");
            return;
        }

        _allPosts.FirstOrDefault(item => item.Post.PostId == postId)
            ?.UpdateInteractions(interactions);
    }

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
