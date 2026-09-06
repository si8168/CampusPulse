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
        var interactions = await _postService.GetInteractionSummariesAsync(
            posts.Select(post => post.PostId),
            currentUser?.UserId ?? 0);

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
                !isOwner,
                interactions.GetValueOrDefault(post.PostId)));
        }

        ApplyFilter();
    }

    public async Task<(bool Success, string Message)> ToggleLikeAsync(int postId)
    {
        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        if (currentUserId <= 0)
            return (false, "Sign in to like a post.");

        var interactions = await _postService.ToggleLikeAsync(postId, currentUserId);
        if (interactions is null)
            return (false, "This post is no longer available.");

        _allPosts.FirstOrDefault(item => item.Post.PostId == postId)
            ?.UpdateInteractions(interactions);
        return (true, string.Empty);
    }

    public async Task<bool> DeletePostAsync(int postId)
    {
        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        return currentUserId > 0 &&
               await _postService.DeletePostAsync(postId, currentUserId, _authService.IsAdmin);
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

public class FeedPostItemViewModel : PostListItemViewModel
{
    public bool CanEdit { get; }
    public bool CanDelete { get; }
    public bool CanReport { get; }

    public FeedPostItemViewModel(
        Post post,
        string authorDisplayName,
        bool canEdit,
        bool canDelete,
        bool canReport,
        PostInteractionSummary? interactions)
        : base(post, authorDisplayName, interactions)
    {
        CanEdit = canEdit;
        CanDelete = canDelete;
        CanReport = canReport;
    }
}
