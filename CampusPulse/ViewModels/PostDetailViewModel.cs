using System.Collections.ObjectModel;
using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

public partial class PostDetailViewModel : ObservableObject
{
    private readonly PostService _postService;
    private readonly AuthService _authService;
    private int _postId;
    private int _targetCommentId;
    private Post? _post;
    private string _authorDisplayName = string.Empty;
    private string _newComment = string.Empty;
    private string _errorMessage = string.Empty;
    private int _likeCount;
    private int _commentCount;
    private int _currentUserCommentCount;
    private bool _isLikedByCurrentUser;
    private bool _isLoaded;
    private bool _isBusy = true;

    public ObservableCollection<PostCommentItemViewModel> Comments { get; } = [];

    public Post? Post
    {
        get => _post;
        private set
        {
            if (SetProperty(ref _post, value))
                OnPropertyChanged(nameof(CanEdit));
        }
    }

    public string AuthorDisplayName
    {
        get => _authorDisplayName;
        private set => SetProperty(ref _authorDisplayName, value);
    }

    public string NewComment
    {
        get => _newComment;
        set
        {
            if (!SetProperty(ref _newComment, value ?? string.Empty))
                return;

            OnPropertyChanged(nameof(CommentCharacterCount));
            OnPropertyChanged(nameof(CanSubmitComment));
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

    public int LikeCount
    {
        get => _likeCount;
        private set => SetProperty(ref _likeCount, value);
    }

    public int CommentCount
    {
        get => _commentCount;
        private set => SetProperty(ref _commentCount, value);
    }

    public int CurrentUserCommentCount
    {
        get => _currentUserCommentCount;
        private set
        {
            if (!SetProperty(ref _currentUserCommentCount, value))
                return;

            OnPropertyChanged(nameof(IsCommentLimitReached));
            OnPropertyChanged(nameof(CanWriteComment));
            OnPropertyChanged(nameof(CanSubmitComment));
            OnPropertyChanged(nameof(CommentAllowanceText));
        }
    }

    public bool IsLikedByCurrentUser
    {
        get => _isLikedByCurrentUser;
        private set => SetProperty(ref _isLikedByCurrentUser, value);
    }

    public bool IsLoaded
    {
        get => _isLoaded;
        private set
        {
            if (!SetProperty(ref _isLoaded, value))
                return;

            OnPropertyChanged(nameof(CanInteract));
            OnPropertyChanged(nameof(CanWriteComment));
            OnPropertyChanged(nameof(CanSubmitComment));
            OnPropertyChanged(nameof(ShowCommentAllowance));
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value))
                return;

            OnPropertyChanged(nameof(CanInteract));
            OnPropertyChanged(nameof(CanWriteComment));
            OnPropertyChanged(nameof(CanSubmitComment));
        }
    }

    public int MaximumCommentLength => Comment.MaximumContentLength;

    public int StudentCommentLimit => Comment.StudentLimitPerPost;

    public string CommentCharacterCount =>
        $"{NewComment.Length}/{MaximumCommentLength}";

    public string LikeButtonText =>
        $"{(IsLikedByCurrentUser ? "Liked" : "Like")} ({LikeCount})";

    public string CommentCountText =>
        $"Comments ({CommentCount})";

    public bool HasComments => Comments.Count > 0;

    public bool HasNoComments => !HasComments;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool CanInteract => IsLoaded && !IsBusy;

    public bool IsCommentLimitApplicable => !_authService.IsAdmin;

    public bool IsCommentLimitReached =>
        IsCommentLimitApplicable && CurrentUserCommentCount >= StudentCommentLimit;

    public bool CanWriteComment => CanInteract && !IsCommentLimitReached;

    public bool ShowCommentAllowance => IsLoaded && IsCommentLimitApplicable;

    public string CommentAllowanceText => IsCommentLimitReached
        ? $"You have reached the limit of {StudentCommentLimit} comments on this post."
        : $"You have used {CurrentUserCommentCount} of {StudentCommentLimit} comments on this post.";

    public bool CanSubmitComment =>
        CanWriteComment && !string.IsNullOrWhiteSpace(NewComment);

    public bool CanEdit =>
        Post is not null && Post.UserId == _authService.CurrentUser?.UserId;

    public bool HasPostId => _postId > 0;

    public bool HasTargetComment => _targetCommentId > 0;

    public PostDetailViewModel(PostService postService, AuthService authService)
    {
        _postService = postService;
        _authService = authService;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _targetCommentId = query.TryGetValue("commentId", out var commentValue) &&
                           int.TryParse(commentValue?.ToString(), out var commentId) &&
                           commentId > 0
            ? commentId
            : 0;

        if (query.TryGetValue("postId", out var value) &&
            int.TryParse(value?.ToString(), out var postId) &&
            postId > 0)
        {
            _postId = postId;
            return;
        }

        _postId = 0;
        _ = RejectNavigationAsync("That post could not be found.");
    }

    public async Task LoadAsync()
    {
        if (!HasPostId)
            return;

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var post = await _postService.GetPostAsync(_postId);
            var currentUser = _authService.CurrentUser;
            var canViewHiddenPost = currentUser is not null &&
                                    (currentUser.UserId == post?.UserId || _authService.IsAdmin);

            if (post is null || (post.IsHidden && !canViewHiddenPost))
            {
                await RejectNavigationAsync("This post is no longer available.");
                return;
            }

            var authorNames = await _postService.GetAuthorDisplayNamesAsync([post.UserId]);
            var interactionLookup = await _postService.GetInteractionSummariesAsync(
                [post.PostId],
                currentUser?.UserId ?? 0);
            var comments = await _postService.GetCommentsAsync(post.PostId);

            Post = post;
            var authorDisplayName = authorNames.GetValueOrDefault(post.UserId);
            AuthorDisplayName = string.IsNullOrWhiteSpace(authorDisplayName)
                ? string.IsNullOrWhiteSpace(post.AuthorName) ? "Unknown user" : post.AuthorName
                : authorDisplayName;
            UpdateInteractions(interactionLookup.GetValueOrDefault(post.PostId) ??
                               new PostInteractionSummary(post.PostId, 0, comments.Count, false));

            Comments.Clear();
            foreach (var comment in comments)
            {
                Comments.Add(new PostCommentItemViewModel(
                    comment.Comment,
                    comment.AuthorDisplayName,
                    comment.Comment.UserId == currentUser?.UserId,
                    currentUser is not null && comment.Comment.UserId != currentUser.UserId,
                    comment.Comment.CommentId == _targetCommentId));
            }

            CurrentUserCommentCount = comments.Count(comment =>
                comment.Comment.UserId == currentUser?.UserId);
            NotifyCommentCollectionChanged();
            IsLoaded = true;
        }
        catch (Exception)
        {
            ErrorMessage = "The post could not be loaded. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ToggleLikeAsync()
    {
        if (!CanInteract)
            return;

        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        if (currentUserId <= 0)
        {
            ErrorMessage = "Sign in to like a post.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var interactions = await _postService.ToggleLikeAsync(_postId, currentUserId);
            if (interactions is null)
            {
                ErrorMessage = "This post is no longer available.";
                return;
            }

            UpdateInteractions(interactions);
        }
        catch (Exception)
        {
            ErrorMessage = "The like could not be updated. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddCommentAsync()
    {
        if (!CanSubmitComment)
            return;

        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        if (currentUserId <= 0)
        {
            ErrorMessage = "Sign in to comment on a post.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var result = await _postService.AddCommentAsync(
                _postId,
                currentUserId,
                NewComment);

            if (result.Comment is null)
            {
                ErrorMessage = result.ErrorMessage;
                return;
            }

            Comments.Add(new PostCommentItemViewModel(
                result.Comment.Comment,
                result.Comment.AuthorDisplayName,
                true,
                false));
            CommentCount++;
            CurrentUserCommentCount++;
            NewComment = string.Empty;
            OnPropertyChanged(nameof(CommentCountText));
            NotifyCommentCollectionChanged();
        }
        catch (Exception)
        {
            ErrorMessage = "The comment could not be posted. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void BeginEditingComment(PostCommentItemViewModel comment)
    {
        if (!CanInteract || !comment.CanModify || !Comments.Contains(comment))
            return;

        foreach (var otherComment in Comments.Where(existing => existing != comment))
            otherComment.CancelEditing();

        ErrorMessage = string.Empty;
        comment.BeginEditing();
    }

    public void CancelEditingComment(PostCommentItemViewModel comment)
    {
        if (Comments.Contains(comment))
            comment.CancelEditing();
    }

    public async Task<bool> SaveCommentAsync(PostCommentItemViewModel comment)
    {
        if (!CanInteract || !comment.CanModify || !comment.CanSave || !Comments.Contains(comment))
            return false;

        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        if (currentUserId <= 0)
        {
            ErrorMessage = "Sign in to edit your comment.";
            return false;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var result = await _postService.UpdateOwnedCommentAsync(
                comment.Comment.CommentId,
                currentUserId,
                comment.DraftContent);

            if (result.Comment is null)
            {
                ErrorMessage = result.ErrorMessage;
                return false;
            }

            comment.ApplyUpdatedContent(result.Comment.Content);
            return true;
        }
        catch (Exception)
        {
            ErrorMessage = "The comment could not be updated. Please try again.";
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<bool> DeleteCommentAsync(PostCommentItemViewModel comment)
    {
        if (!CanInteract || !comment.CanModify || !Comments.Contains(comment))
            return false;

        var currentUserId = _authService.CurrentUser?.UserId ?? 0;
        if (currentUserId <= 0)
        {
            ErrorMessage = "Sign in to delete your comment.";
            return false;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var result = await _postService.DeleteOwnedCommentAsync(
                comment.Comment.CommentId,
                currentUserId);

            if (!result.Success)
            {
                ErrorMessage = result.ErrorMessage;
                return false;
            }

            Comments.Remove(comment);
            CommentCount = Comments.Count;
            CurrentUserCommentCount = Math.Max(0, CurrentUserCommentCount - 1);
            OnPropertyChanged(nameof(CommentCountText));
            NotifyCommentCollectionChanged();
            return true;
        }
        catch (Exception)
        {
            ErrorMessage = "The comment could not be deleted. Please try again.";
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task EditPostAsync()
    {
        if (CanEdit && Post is not null)
            await Shell.Current.GoToAsync($"{nameof(Views.EditPostPage)}?postId={Post.PostId}");
    }

    private void UpdateInteractions(PostInteractionSummary interactions)
    {
        LikeCount = interactions.LikeCount;
        CommentCount = interactions.CommentCount;
        IsLikedByCurrentUser = interactions.IsLikedByCurrentUser;
        OnPropertyChanged(nameof(LikeButtonText));
        OnPropertyChanged(nameof(CommentCountText));
    }

    private void NotifyCommentCollectionChanged()
    {
        OnPropertyChanged(nameof(HasComments));
        OnPropertyChanged(nameof(HasNoComments));
    }

    private static async Task RejectNavigationAsync(string message)
    {
        await Shell.Current.DisplayAlert("Unable to Open Post", message, "OK");
        await Shell.Current.GoToAsync("..");
    }
}

public sealed class PostCommentItemViewModel : ObservableObject
{
    private string _draftContent;
    private bool _isEditing;

    public Comment Comment { get; }

    public string AuthorDisplayName { get; }

    public bool CanModify { get; }

    public bool CanReport { get; }

    public bool IsTargetComment { get; }

    public string Content => Comment.Content;

    public int MaximumCommentLength => Comment.MaximumContentLength;

    public string DraftContent
    {
        get => _draftContent;
        set
        {
            if (!SetProperty(ref _draftContent, value ?? string.Empty))
                return;

            OnPropertyChanged(nameof(DraftCharacterCount));
            OnPropertyChanged(nameof(CanSave));
        }
    }

    public bool IsEditing
    {
        get => _isEditing;
        private set
        {
            if (!SetProperty(ref _isEditing, value))
                return;

            OnPropertyChanged(nameof(IsNotEditing));
            OnPropertyChanged(nameof(ShowActions));
            OnPropertyChanged(nameof(CanSave));
        }
    }

    public bool IsNotEditing => !IsEditing;

    public bool ShowActions => CanModify && !IsEditing;

    public bool CanSave =>
        IsEditing &&
        !string.IsNullOrWhiteSpace(DraftContent) &&
        DraftContent.Length <= MaximumCommentLength;

    public string DraftCharacterCount =>
        $"{DraftContent.Length}/{MaximumCommentLength}";

    public PostCommentItemViewModel(
        Comment comment,
        string authorDisplayName,
        bool canModify,
        bool canReport,
        bool isTargetComment = false)
    {
        Comment = comment;
        AuthorDisplayName = authorDisplayName;
        CanModify = canModify;
        CanReport = canReport;
        IsTargetComment = isTargetComment;
        _draftContent = comment.Content;
    }

    public void BeginEditing()
    {
        if (!CanModify)
            return;

        DraftContent = Content;
        IsEditing = true;
    }

    public void CancelEditing()
    {
        DraftContent = Content;
        IsEditing = false;
    }

    public void ApplyUpdatedContent(string content)
    {
        Comment.Content = content;
        OnPropertyChanged(nameof(Content));
        DraftContent = content;
        IsEditing = false;
    }
}
