using System.Collections.ObjectModel;
using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

public partial class InterestsViewModel : ObservableObject
{
    private readonly AuthService _authService;
    private readonly CategoryService _categoryService;
    private readonly PostService _postService;

    public ObservableCollection<InterestItemViewModel> AvailableInterests { get; } = [];
    public ObservableCollection<InterestItemViewModel> FollowedInterests { get; } = [];
    public ObservableCollection<Post> RelevantPosts { get; } = [];

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private bool isSignedIn;

    public bool HasFollowedInterests => FollowedInterests.Count > 0;
    public bool HasNoFollowedInterests => !HasFollowedInterests;
    public bool HasRelevantPosts => RelevantPosts.Count > 0;
    public bool HasNoRelevantPosts => !HasRelevantPosts;

    public InterestsViewModel(AuthService authService, CategoryService categoryService, PostService postService)
    {
        _authService = authService;
        _categoryService = categoryService;
        _postService = postService;
    }

    [RelayCommand]
    public async Task LoadInterestsAsync()
    {
        if (IsBusy)
            return;

        var user = _authService.CurrentUser;
        IsSignedIn = user is not null;
        if (user is null)
        {
            ClearCollections();
            StatusMessage = "Sign in to choose the campus content you want to follow.";
            return;
        }

        try
        {
            IsBusy = true;
            StatusMessage = string.Empty;
            var categories = await _postService.GetCategoriesAsync();
            var followedCategoryIds = (await _categoryService.GetFollowedCategoryIdsAsync(user.UserId)).ToHashSet();

            AvailableInterests.Clear();
            FollowedInterests.Clear();
            foreach (var category in categories)
            {
                var interest = new InterestItemViewModel(category, followedCategoryIds.Contains(category.CategoryId));
                AvailableInterests.Add(interest);
                if (interest.IsFollowed)
                    FollowedInterests.Add(interest);
            }

            await LoadRelevantPostsAsync(followedCategoryIds);
            NotifyCollectionStateChanged();
            StatusMessage = HasFollowedInterests
                ? $"Following {FollowedInterests.Count} interest{(FollowedInterests.Count == 1 ? string.Empty : "s")}."
                : "Choose an interest to personalise your campus feed.";
        }
        catch
        {
            ClearCollections();
            StatusMessage = "We couldn't load your interests. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ToggleInterestAsync(InterestItemViewModel? interest)
    {
        if (IsBusy || interest is null || _authService.CurrentUser is not { } user)
            return;

        try
        {
            IsBusy = true;
            var isNowFollowed = !interest.IsFollowed;
            var saved = isNowFollowed
                ? await _categoryService.FollowCategoryAsync(user.UserId, interest.Category.CategoryId)
                : await _categoryService.UnfollowCategoryAsync(user.UserId, interest.Category.CategoryId);
            if (!saved)
            {
                StatusMessage = "Your interests could not be updated. Please try again.";
                return;
            }

            interest.IsFollowed = isNowFollowed;
            if (isNowFollowed)
                FollowedInterests.Add(interest);
            else
                FollowedInterests.Remove(interest);

            await LoadRelevantPostsAsync(FollowedInterests.Select(item => item.Category.CategoryId).ToHashSet());
            NotifyCollectionStateChanged();
            StatusMessage = isNowFollowed
                ? $"You're now following {interest.Category.Name}."
                : $"You unfollowed {interest.Category.Name}.";
        }
        catch
        {
            StatusMessage = "Your interests could not be updated. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadRelevantPostsAsync(ISet<int> followedCategoryIds)
    {
        RelevantPosts.Clear();
        if (followedCategoryIds.Count == 0)
            return;

        var posts = await _postService.GetVisiblePostsAsync();
        foreach (var post in posts.Where(post => followedCategoryIds.Contains(post.CategoryId)))
            RelevantPosts.Add(post);
    }

    private void ClearCollections()
    {
        AvailableInterests.Clear();
        FollowedInterests.Clear();
        RelevantPosts.Clear();
        NotifyCollectionStateChanged();
    }

    private void NotifyCollectionStateChanged()
    {
        OnPropertyChanged(nameof(HasFollowedInterests));
        OnPropertyChanged(nameof(HasNoFollowedInterests));
        OnPropertyChanged(nameof(HasRelevantPosts));
        OnPropertyChanged(nameof(HasNoRelevantPosts));
    }
}

public partial class InterestItemViewModel : ObservableObject
{
    public Category Category { get; }

    [ObservableProperty] private bool isFollowed;
    public string ActionText => IsFollowed ? "Unfollow" : "Follow";

    public InterestItemViewModel(Category category, bool isFollowed)
    {
        Category = category;
        IsFollowed = isFollowed;
    }

    partial void OnIsFollowedChanged(bool value) => OnPropertyChanged(nameof(ActionText));
}
