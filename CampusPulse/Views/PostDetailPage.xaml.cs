using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class PostDetailPage : ContentPage, IQueryAttributable
{
    private readonly PostDetailViewModel _viewModel;

    public PostDetailPage(PostDetailViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        _viewModel.ApplyQueryAttributes(query);

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_viewModel.HasPostId)
        {
            await _viewModel.LoadAsync();
            await ScrollToTargetCommentAsync();
        }
    }

    private async Task ScrollToTargetCommentAsync()
    {
        if (!_viewModel.HasTargetComment)
            return;

        await Task.Yield();
        var targetView = CommentsList.Children
            .OfType<View>()
            .FirstOrDefault(view =>
                view.BindingContext is PostCommentItemViewModel { IsTargetComment: true });

        if (targetView is not null)
            await PostScrollView.ScrollToAsync(targetView, ScrollToPosition.Center, true);
    }

    private void OnEditCommentClicked(object sender, EventArgs e)
    {
        var comment = GetComment(sender);
        if (comment is not null)
            _viewModel.BeginEditingComment(comment);
    }

    private void OnCancelCommentEditClicked(object sender, EventArgs e)
    {
        var comment = GetComment(sender);
        if (comment is not null)
            _viewModel.CancelEditingComment(comment);
    }

    private async void OnSaveCommentClicked(object sender, EventArgs e)
    {
        var comment = GetComment(sender);
        if (comment is not null)
            await _viewModel.SaveCommentAsync(comment);
    }

    private async void OnDeleteCommentClicked(object sender, EventArgs e)
    {
        var comment = GetComment(sender);
        if (comment is null)
            return;

        var confirmed = await DisplayAlert(
            "Delete Comment",
            "Are you sure you want to permanently delete this comment?",
            "Delete",
            "Cancel");

        if (confirmed)
            await _viewModel.DeleteCommentAsync(comment);
    }

    private async void OnReportCommentClicked(object sender, EventArgs e)
    {
        var comment = GetComment(sender);
        if (comment is not null && comment.CanReport)
        {
            await Shell.Current.GoToAsync(
                $"{nameof(ReportPostPage)}?postId={comment.Comment.PostId}&commentId={comment.Comment.CommentId}");
        }
    }

    private static PostCommentItemViewModel? GetComment(object sender) =>
        sender is Button { CommandParameter: PostCommentItemViewModel comment }
            ? comment
            : null;
}
