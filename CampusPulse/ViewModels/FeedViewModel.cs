using System.Collections.ObjectModel;
using CampusPulse.Helpers;
using CampusPulse.Models;
using CampusPulse.Services;

namespace CampusPulse.ViewModels;

public class FeedViewModel
{
    private readonly PostService _postService;
    private readonly AuthService _authService;
    private readonly List<FeedPostItemViewModel> _allPosts = [];
    private string _searchText = string.Empty;

    public ObservableCollection<FeedPostItemViewModel> Posts { get; } = [];

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
                return;

            _searchText = value ?? string.Empty;
            ApplyFilter();
        }
    }

    public FeedViewModel(PostService postService, AuthService authService)
    {
        _postService = postService;
        _authService = authService;
    }

    public async Task LoadPostsAsync()
    {
        var posts = await _postService.GetVisiblePostsAsync();
        var authorNames = await _postService.GetAuthorDisplayNamesAsync(
            posts.Select(post => post.UserId));
        var currentUser = _authService.CurrentUser;
        var isAdmin = _authService.IsAdmin;

        _allPosts.Clear();
        foreach (var post in posts)
        {
            var isOwner = currentUser?.UserId == post.UserId;
            var authorDisplayName = authorNames.GetValueOrDefault(post.UserId, "Unknown user");

            _allPosts.Add(new FeedPostItemViewModel(
                post,
                authorDisplayName,
                isOwner,
                isOwner || isAdmin,
                !isOwner));
        }

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        Posts.Clear();

        foreach (var item in _allPosts.Where(item =>
                     PostSearch.Matches(item.Post, item.AuthorDisplayName, SearchText)))
        {
            Posts.Add(item);
        }
    }
}

public record FeedPostItemViewModel(
    Post Post,
    string AuthorDisplayName,
    bool CanEdit,
    bool CanDelete,
    bool CanReport) : PostListItemViewModel(Post, AuthorDisplayName);
