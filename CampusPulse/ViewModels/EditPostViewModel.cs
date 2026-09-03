using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CampusPulse.Helpers;
using CampusPulse.Services;

namespace CampusPulse.ViewModels;

public partial class EditPostViewModel : ObservableObject
{
    private readonly PostService _postService;
    private readonly AuthService _authService;
    private int _postId;
    private string _title = string.Empty;
    private string _description = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isLoaded;
    private bool _isBusy = true;

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool IsLoaded
    {
        get => _isLoaded;
        set
        {
            if (SetProperty(ref _isLoaded, value))
                OnPropertyChanged(nameof(CanInteract));
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
                OnPropertyChanged(nameof(CanInteract));
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool CanInteract => IsLoaded && !IsBusy;

    public EditPostViewModel(PostService postService, AuthService authService)
    {
        _postService = postService;
        _authService = authService;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("postId", out var value) ||
            !int.TryParse(value?.ToString(), out var postId) ||
            postId <= 0)
        {
            _ = RejectNavigationAsync("That post could not be found.");
            return;
        }

        _postId = postId;
        _ = LoadPostAsync();
    }

    private async Task LoadPostAsync()
    {
        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var currentUserId = _authService.CurrentUser?.UserId ?? 0;
            var post = currentUserId > 0
                ? await _postService.GetOwnedPostAsync(_postId, currentUserId)
                : null;

            if (post is null)
            {
                await RejectNavigationAsync("You can only edit posts that you own.");
                return;
            }

            Title = post.Title;
            Description = post.Content;
            IsLoaded = true;
        }
        catch (Exception)
        {
            await RejectNavigationAsync("The post could not be loaded. Please try again.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SavePostAsync()
    {
        if (!CanInteract)
            return;

        var title = (Title ?? string.Empty).Trim();
        var description = (Description ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(title))
        {
            ErrorMessage = "Enter a title for the post.";
            return;
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            ErrorMessage = "Enter a description for the post.";
            return;
        }

        if (ContentModeration.ContainsFilteredLanguage(title, description))
        {
            ErrorMessage = ContentModeration.PostRejectedMessage;
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var currentUserId = _authService.CurrentUser?.UserId ?? 0;
            var wasUpdated = currentUserId > 0 &&
                await _postService.UpdateOwnedPostAsync(
                    _postId,
                    currentUserId,
                    title,
                    description,
                    DateTime.UtcNow);

            if (!wasUpdated)
            {
                ErrorMessage = "This post could not be saved because you no longer have permission to edit it.";
                return;
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception)
        {
            ErrorMessage = "The post could not be saved. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!IsBusy)
            await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task DeletePostAsync()
    {
        if (!CanInteract)
            return;

        var confirmed = await Shell.Current.DisplayAlert(
            "Delete Post",
            "Are you sure you want to permanently delete this post?",
            "Delete",
            "Cancel");

        if (!confirmed)
            return;

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var currentUserId = _authService.CurrentUser?.UserId ?? 0;
            var wasDeleted = currentUserId > 0 &&
                await _postService.DeleteOwnedPostAsync(_postId, currentUserId);

            if (!wasDeleted)
            {
                ErrorMessage = "This post could not be deleted because you no longer have permission to edit it.";
                return;
            }

            await Shell.Current.GoToAsync("//MyPostsPage");
        }
        catch (Exception)
        {
            ErrorMessage = "The post could not be deleted. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static async Task RejectNavigationAsync(string message)
    {
        await Shell.Current.DisplayAlert("Unable to Edit Post", message, "OK");
        await Shell.Current.GoToAsync("..");
    }
}
