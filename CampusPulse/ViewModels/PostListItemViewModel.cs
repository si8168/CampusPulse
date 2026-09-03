using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CampusPulse.ViewModels;

public class PostListItemViewModel : ObservableObject
{
    public const int TitlePreviewLength = 35;
    public const int DescriptionPreviewLength = 100;

    private int _likeCount;
    private int _commentCount;
    private bool _isLikedByCurrentUser;

    public Post Post { get; }

    public string AuthorDisplayName { get; }

    public string DisplayTitle => Truncate(Post.Title, TitlePreviewLength);

    public string DisplayDescription => Truncate(Post.Content, DescriptionPreviewLength);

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

    public bool IsLikedByCurrentUser
    {
        get => _isLikedByCurrentUser;
        private set => SetProperty(ref _isLikedByCurrentUser, value);
    }

    public string LikeButtonText =>
        $"{(IsLikedByCurrentUser ? "Liked" : "Like")} ({LikeCount})";

    public string CommentCountText =>
        $"Comments ({CommentCount})";

    public PostListItemViewModel(
        Post post,
        string authorDisplayName,
        PostInteractionSummary? interactions = null)
    {
        Post = post;
        AuthorDisplayName = authorDisplayName;

        if (interactions is not null)
            UpdateInteractions(interactions);
    }

    public void UpdateInteractions(PostInteractionSummary interactions)
    {
        LikeCount = interactions.LikeCount;
        CommentCount = interactions.CommentCount;
        IsLikedByCurrentUser = interactions.IsLikedByCurrentUser;
        OnPropertyChanged(nameof(LikeButtonText));
        OnPropertyChanged(nameof(CommentCountText));
    }

    private static string Truncate(string? value, int maximumLength)
    {
        var text = value ?? string.Empty;
        return text.Length <= maximumLength
            ? text
            : $"{text[..maximumLength].TrimEnd()}...";
    }
}
