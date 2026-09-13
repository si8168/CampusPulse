using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace CampusPulse.ViewModels;

public partial class MyPostsViewModel : ObservableObject
{
    private readonly PostService _postService;
    private readonly AuthService _authService;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    public ObservableCollection<PostListItemViewModel> Posts { get; } = [];

    public MyPostsViewModel(PostService postService, AuthService authService)
    {
        _postService = postService;
        _authService = authService;
    }

    public async Task LoadPostsAsync()
    {
        var currentUser = _authService.CurrentUser;
        if (currentUser == null)
        {
            ErrorMessage = "You must be signed in to view your posts.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var userPosts = await _postService.GetPostsByUserAsync(currentUser.UserId);
            var authorNames = await _postService.GetAuthorDisplayNamesAsync([currentUser.UserId]);
            var interactions = await _postService.GetInteractionSummariesAsync(
                userPosts.Select(p => p.PostId),
                currentUser.UserId);

            Posts.Clear();
            foreach (var post in userPosts)
            {
                var authorName = authorNames.GetValueOrDefault(post.UserId, currentUser.DisplayName);
                var summary = interactions.GetValueOrDefault(post.PostId);
                Posts.Add(new PostListItemViewModel(post, authorName, summary));
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load your posts: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync() => await LoadPostsAsync();

    [RelayCommand]
    private async Task SelectPostAsync(PostListItemViewModel postItem)
    {
        if (postItem == null) return;
        await Shell.Current.GoToAsync($"postdetail?postId={postItem.Post.PostId}");
    }

    [RelayCommand]
    private async Task NavigateToCreatePostAsync()
    {
        await Shell.Current.GoToAsync("createpost");
    }
}