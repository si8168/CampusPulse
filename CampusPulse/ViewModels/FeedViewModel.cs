using System.Collections.ObjectModel;
using CampusPulse.Models;
using CampusPulse.Services;

namespace CampusPulse.ViewModels;

public class FeedViewModel
{
    private readonly PostService _postService;
    private readonly AuthService _authService;

    public ObservableCollection<FeedPostItemViewModel> Posts { get; } = [];

    public FeedViewModel(PostService postService, AuthService authService)
    {
        _postService = postService;
        _authService = authService;
    }

    public async Task LoadPostsAsync()
    {
        var posts = await _postService.GetVisiblePostsAsync();
        var currentUser = _authService.CurrentUser;
        var isAdmin = _authService.IsAdmin;

        Posts.Clear();
        foreach (var post in posts)
        {
            var isOwner = currentUser?.UserId == post.UserId;
            Posts.Add(new FeedPostItemViewModel(
                post,
                isOwner,
                isOwner || isAdmin,
                !isOwner,
                isAdmin));
        }
    }
}

public record FeedPostItemViewModel(
    Post Post,
    bool CanEdit,
    bool CanDelete,
    bool CanReport,
    bool ShowUpdatedDate);
