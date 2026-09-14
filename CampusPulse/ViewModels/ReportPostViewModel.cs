using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

public partial class ReportPostViewModel : ObservableObject
{
    private readonly ModerationService _moderationService;
    private readonly AuthService _authService;
    private int _targetId;
    private int _commentPostId;
    private string _targetType = Report.PostTargetType;
    private string _pageTitle = "Report Post";
    private string _heading = "Report post";
    private string _introText = "Tell the moderation team why this post should be reviewed.";
    private string _targetSectionTitle = "Post being reported";
    private string _targetTitle = string.Empty;
    private string _targetDescription = string.Empty;
    private string _targetAuthor = string.Empty;
    private string _authorLine = string.Empty;
    private string _reasonPlaceholder = "Describe why this post should be reviewed";
    private string _reporterName = string.Empty;
    private string _reason = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isLoaded;
    private bool _isBusy = true;

    public int TargetId
    {
        get => _targetId;
        private set => SetProperty(ref _targetId, value);
    }

    public string TargetType
    {
        get => _targetType;
        private set => SetProperty(ref _targetType, value);
    }

    public string PageTitle
    {
        get => _pageTitle;
        private set => SetProperty(ref _pageTitle, value);
    }

    public string Heading
    {
        get => _heading;
        private set => SetProperty(ref _heading, value);
    }

    public string IntroText
    {
        get => _introText;
        private set => SetProperty(ref _introText, value);
    }

    public string TargetSectionTitle
    {
        get => _targetSectionTitle;
        private set => SetProperty(ref _targetSectionTitle, value);
    }

    public string TargetTitle
    {
        get => _targetTitle;
        private set => SetProperty(ref _targetTitle, value);
    }

    public string TargetDescription
    {
        get => _targetDescription;
        private set => SetProperty(ref _targetDescription, value);
    }

    public string TargetAuthor
    {
        get => _targetAuthor;
        private set => SetProperty(ref _targetAuthor, value);
    }

    public string AuthorLine
    {
        get => _authorLine;
        private set => SetProperty(ref _authorLine, value);
    }

    public string ReasonPlaceholder
    {
        get => _reasonPlaceholder;
        private set => SetProperty(ref _reasonPlaceholder, value);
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

    public string Status => Report.PendingStatus;

    public string ReasonCharacterCount => $"{Reason.Length}/{Report.MaximumReasonLength}";

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool CanInteract => IsLoaded && !IsBusy;

    private bool IsCommentReport => TargetType == Report.CommentTargetType;

    public ReportPostViewModel(
        ModerationService moderationService,
        AuthService authService)
    {
        _moderationService = moderationService;
        _authService = authService;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (TryGetPositiveId(query, "commentId", out var commentId))
        {
            if (!TryGetPositiveId(query, "postId", out _commentPostId))
            {
                _ = RejectNavigationAsync("The post containing that comment could not be found.");
                return;
            }

            TargetType = Report.CommentTargetType;
            TargetId = commentId;
            SetCommentPresentation();
            _ = LoadAsync();
            return;
        }

        if (TryGetPositiveId(query, "postId", out var postId))
        {
            TargetType = Report.PostTargetType;
            TargetId = postId;
            SetPostPresentation();
            _ = LoadAsync();
            return;
        }

        _ = RejectNavigationAsync("That item could not be found.");
    }

    private async Task LoadAsync()
    {
        IsBusy = true;
        IsLoaded = false;
        ErrorMessage = string.Empty;

        try
        {
            var currentUserId = _authService.CurrentUser?.UserId ?? 0;
            if (currentUserId <= 0)
            {
                await RejectNavigationAsync("You must be signed in to submit a report.");
                return;
            }

            if (IsCommentReport)
            {
                var context = await _moderationService.GetCommentReportContextAsync(
                    TargetId,
                    currentUserId,
                    _commentPostId);

                if (context is null)
                {
                    await RejectNavigationAsync(
                        "This comment is unavailable or belongs to your account.");
                    return;
                }

                TargetTitle = $"Comment on {context.Post.Title}";
                TargetDescription = context.Comment.Content;
                TargetAuthor = context.AuthorDisplayName;
                AuthorLine = $"Comment by {context.AuthorDisplayName}";
                ReporterName = context.ReporterDisplayName;
            }
            else
            {
                var context = await _moderationService.GetPostReportContextAsync(
                    TargetId,
                    currentUserId);

                if (context is null)
                {
                    await RejectNavigationAsync(
                        "This post is unavailable or belongs to your account.");
                    return;
                }

                TargetTitle = context.Post.Title;
                TargetDescription = context.Post.Content;
                TargetAuthor = context.AuthorDisplayName;
                AuthorLine = $"Posted by {context.AuthorDisplayName}";
                ReporterName = context.ReporterDisplayName;
            }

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
            ErrorMessage = $"Enter a reason for reporting this {(IsCommentReport ? "comment" : "post")}.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var currentUserId = _authService.CurrentUser?.UserId ?? 0;
            if (currentUserId <= 0)
            {
                ErrorMessage = "You must be signed in to submit a report.";
                return;
            }

            var result = IsCommentReport
                ? await _moderationService.SubmitCommentReportAsync(
                    TargetId,
                    currentUserId,
                    reason,
                    _commentPostId)
                : await _moderationService.SubmitPostReportAsync(
                    TargetId,
                    currentUserId,
                    reason);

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

    private void SetPostPresentation()
    {
        PageTitle = "Report Post";
        Heading = "Report post";
        IntroText = "Tell the moderation team why this post should be reviewed.";
        TargetSectionTitle = "Post being reported";
        ReasonPlaceholder = "Describe why this post should be reviewed";
    }

    private void SetCommentPresentation()
    {
        PageTitle = "Report Comment";
        Heading = "Report comment";
        IntroText = "Tell the moderation team why this comment should be reviewed.";
        TargetSectionTitle = "Comment being reported";
        ReasonPlaceholder = "Describe why this comment should be reviewed";
    }

    private async Task RejectNavigationAsync(string message)
    {
        await Shell.Current.DisplayAlert($"Unable to {PageTitle}", message, "OK");
        await Shell.Current.GoToAsync("..");
    }

    private static bool TryGetPositiveId(
        IDictionary<string, object> query,
        string key,
        out int id)
    {
        id = 0;
        return query.TryGetValue(key, out var value) &&
               int.TryParse(value?.ToString(), out id) &&
               id > 0;
    }
}
