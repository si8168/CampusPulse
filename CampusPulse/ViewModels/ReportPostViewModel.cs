using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

public partial class ReportPostViewModel : ObservableObject
{
    private readonly ModerationService _moderationService;
    private readonly AuthService _authService;
    private int _postId;
    private string _postTitle = string.Empty;
    private string _postDescription = string.Empty;
    private string _postAuthor = string.Empty;
    private string _reporterName = string.Empty;
    private string _reason = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isLoaded;
    private bool _isBusy = true;

    public string PostTitle
    {
        get => _postTitle;
        private set => SetProperty(ref _postTitle, value);
    }

    public string PostDescription
    {
        get => _postDescription;
        private set => SetProperty(ref _postDescription, value);
    }

    public string PostAuthor
    {
        get => _postAuthor;
        private set => SetProperty(ref _postAuthor, value);
    }

    public string ReporterName
    {
        get => _reporterName;
        private set => SetProperty(ref _reporterName, value);
    }

    public string Reason
    {
        get => _reason;
        set
        {
            if (SetProperty(ref _reason, value ?? string.Empty))
                OnPropertyChanged(nameof(ReasonCharacterCount));
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool IsLoaded
    {
        get => _isLoaded;
        private set
        {
            if (SetProperty(ref _isLoaded, value))
                OnPropertyChanged(nameof(CanInteract));
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
                OnPropertyChanged(nameof(CanInteract));
        }
    }

    public string TargetType => Report.PostTargetType;

    public string Status => Report.PendingStatus;

    public int TargetId => _postId;

    public string ReasonCharacterCount => $"{Reason.Length}/{Report.MaximumReasonLength}";

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool CanInteract => IsLoaded && !IsBusy;

    public ReportPostViewModel(
        ModerationService moderationService,
        AuthService authService)
    {
        _moderationService = moderationService;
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
        OnPropertyChanged(nameof(TargetId));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var currentUserId = _authService.CurrentUser?.UserId ?? 0;
            if (currentUserId <= 0)
            {
                await RejectNavigationAsync("You must be signed in to report a post.");
                return;
            }

            var context = await _moderationService.GetPostReportContextAsync(
                _postId,
                currentUserId);

            if (context is null)
            {
                await RejectNavigationAsync(
                    "This post is unavailable or belongs to your account.");
                return;
            }

            PostTitle = context.Post.Title;
            PostDescription = context.Post.Content;
            PostAuthor = context.AuthorDisplayName;
            ReporterName = context.ReporterDisplayName;
            IsLoaded = true;
        }
        catch (Exception)
        {
            await RejectNavigationAsync("The report form could not be loaded. Please try again.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SubmitReportAsync()
    {
        if (!CanInteract)
            return;

        var reason = Reason.Trim();
        if (string.IsNullOrWhiteSpace(reason))
        {
            ErrorMessage = "Enter a reason for reporting this post.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var currentUserId = _authService.CurrentUser?.UserId ?? 0;
            (bool Success, string Message) result = currentUserId > 0
                ? await _moderationService.SubmitPostReportAsync(
                    _postId,
                    currentUserId,
                    reason)
                : (false, "You must be signed in to report a post.");

            if (!result.Success)
            {
                ErrorMessage = result.Message;
                return;
            }

            await Shell.Current.DisplayAlert("Report Submitted", result.Message, "OK");
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception)
        {
            ErrorMessage = "The report could not be submitted. Please try again.";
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

    private static async Task RejectNavigationAsync(string message)
    {
        await Shell.Current.DisplayAlert("Unable to Report Post", message, "OK");
        await Shell.Current.GoToAsync("..");
    }
}
