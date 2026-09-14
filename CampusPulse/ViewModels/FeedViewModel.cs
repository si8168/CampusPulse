using System.Collections.ObjectModel;
using CampusPulse.Helpers;
using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CampusPulse.ViewModels;

public class FeedViewModel : ObservableObject
{
    private readonly PostService _postService;
    private readonly AuthService _authService;
    private readonly CategoryService _categoryService;
    private readonly List<FeedPostItemViewModel> _allPosts = [];
    private readonly HashSet<int> _followedCategoryIds = [];
    private string _searchText = string.Empty;
    private bool _isFollowingFeed;
    private bool _isCategoryMenuVisible;

    public ObservableCollection<FeedPostItemViewModel> Posts { get; } = [];

    public ObservableCollection<FeedCategoryItemViewModel> Categories { get; } = [];

    public string SearchText
    {
        get => _searchText;
        set
        {
            value ??= string.Empty;
            if (SetProperty(ref _searchText, value))
                ApplyFilter();
        }
    }

    public bool IsFollowingFeed
    {
        get => _isFollowingFeed;
        private set
        {
            if (!SetProperty(ref _isFollowingFeed, value))
                return;

            OnPropertyChanged(nameof(IsAllFeed));
            OnPropertyChanged(nameof(EmptyMessage));

            if (!value)
                IsCategoryMenuVisible = false;

            ApplyFilter();
        }
    }

    public bool IsAllFeed => !IsFollowingFeed;

    public bool IsCategoryMenuVisible
    {
        get => _isCategoryMenuVisible;
        private set
        {
            if (SetProperty(ref _isCategoryMenuVisible, value))
                OnPropertyChanged(nameof(CategoryMenuButtonText));
        }
    }

    public string CategoryMenuButtonText =>
        $"Categories ({_followedCategoryIds.Count}) {(IsCategoryMenuVisible ? "▲" : "▼")}";

    public string EmptyMessage => IsFollowingFeed
        ? _followedCategoryIds.Count == 0
            ? "Follow one or more categories to build your feed."
            : "No posts found in your followed categories."
        : "No posts found.";

    public FeedViewModel(
        PostService postService,
        AuthService authService,
        CategoryService categoryService)
    {
        _postService = postService;
        _authService = authService;
        _categoryService = categoryService;
    }

    public async Task LoadPostsAsync()
    {
        var currentUser = _authService.CurrentUser;
        var postsTask = _postService.GetVisiblePostsAsync();
        var categoriesTask = _postService.GetCategoriesAsync();
        var followedCategoryIdsTask = currentUser is null
            ? Task.FromResult(new List<int>())
            : _categoryService.GetFollowedCategoryIdsAsync(currentUser.UserId);

        await Task.WhenAll(postsTask, categoriesTask, followedCategoryIdsTask);

        var posts = await postsTask;
        var categories = await categoriesTask;
        var categoryNames = categories.ToDictionary(category => category.CategoryId, category => category.Name);
        var authorNames = await _postService.GetAuthorDisplayNamesAsync(
            posts.Select(post => post.UserId));
        var interactions = await _postService.GetInteractionSummariesAsync(
            posts.Select(post => post.PostId),
            currentUser?.UserId ?? 0);

        _followedCategoryIds.Clear();
        _followedCategoryIds.UnionWith(await followedCategoryIdsTask);
        _followedCategoryIds.IntersectWith(categories.Select(category => category.CategoryId));

        Categories.Clear();
        foreach (var category in categories)
        {
            Categories.Add(new FeedCategoryItemViewModel(
                category,
                _followedCategoryIds.Contains(category.CategoryId)));
        }

        _allPosts.Clear();
        foreach (var post in posts)
        {
            var isOwner = currentUser?.UserId == post.UserId;
            if (string.IsNullOrWhiteSpace(post.Category) &&
                categoryNames.TryGetValue(post.CategoryId, out var categoryName))
            {
                post.Category = categoryName;
            }

            var authorDisplayName = authorNames.GetValueOrDefault(post.UserId);
            if (string.IsNullOrWhiteSpace(authorDisplayName))
                authorDisplayName = string.IsNullOrWhiteSpace(post.AuthorName) ? "Unknown user" : post.AuthorName;

            _allPosts.Add(new FeedPostItemViewModel(
                post,
                authorDisplayName,
                isOwner,
                isOwner || _authService.IsAdmin,
                !isOwner,
                interactions.GetValueOrDefault(post.PostId)));
        }

        NotifyCategoryStateChanged();
        ApplyFilter();
    }

    public void ShowAllPosts() => IsFollowingFeed = false;

    public void ShowFollowingPosts() => IsFollowingFeed = true;

    public void ToggleCategoryMenu()
    {
        if (!IsFollowingFeed)
            return;

        IsCategoryMenuVisible = !IsCategoryMenuVisible;
    }

    public async Task<(bool Success, string Message)> ToggleCategoryFollowAsync(int categoryId)
    {
        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        if (currentUserId <= 0)
            return (false, "Sign in to follow categories.");

        var category = Categories.FirstOrDefault(item => item.CategoryId == categoryId);
        if (category is null)
            return (false, "This category is no longer available.");

        if (category.IsBusy)
            return (false, string.Empty);

        category.IsBusy = true;
        try
        {
            var shouldFollow = !category.IsFollowed;
            var success = shouldFollow
                ? await _categoryService.FollowCategoryAsync(currentUserId, categoryId)
                : await _categoryService.UnfollowCategoryAsync(currentUserId, categoryId);

            if (!success)
                return (false, "Your category preferences could not be updated.");

            category.IsFollowed = shouldFollow;
            if (shouldFollow)
                _followedCategoryIds.Add(categoryId);
            else
                _followedCategoryIds.Remove(categoryId);

            NotifyCategoryStateChanged();
            ApplyFilter();
            return (true, string.Empty);
        }
        catch (Exception)
        {
            return (false, "Your category preferences could not be updated.");
        }
        finally
        {
            category.IsBusy = false;
        }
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

    private void NotifyCategoryStateChanged()
    {
        OnPropertyChanged(nameof(CategoryMenuButtonText));
        OnPropertyChanged(nameof(EmptyMessage));
    }

    private void ApplyFilter()
    {
        Posts.Clear();

        foreach (var item in _allPosts.Where(item =>
                     (!IsFollowingFeed || _followedCategoryIds.Contains(item.Post.CategoryId)) &&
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

public class FeedCategoryItemViewModel : ObservableObject
{
    private bool _isFollowed;
    private bool _isBusy;

    public int CategoryId { get; }

    public string Name { get; }

    public bool IsFollowed
    {
        get => _isFollowed;
        set
        {
            if (SetProperty(ref _isFollowed, value))
                OnPropertyChanged(nameof(FollowButtonText));
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
                OnPropertyChanged(nameof(CanToggle));
        }
    }

    public bool CanToggle => !IsBusy;

    public string FollowButtonText => IsFollowed ? "Following" : "Follow";

    public FeedCategoryItemViewModel(Category category, bool isFollowed)
    {
        CategoryId = category.CategoryId;
        Name = category.Name;
        _isFollowed = isFollowed;
    }
}
