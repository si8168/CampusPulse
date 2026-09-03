using CampusPulse.Models;
using CampusPulse.Services;

namespace CampusPulse.Views;

public partial class PostDetailPage : ContentPage, IQueryAttributable
{
    private readonly AppDatabase _appDatabase;
    private readonly AuthService _authService;
    private Post? _post;
    private int _postId;

    public Post? Post
    {
        get => _post;
        private set
        {
            _post = value;
            OnPropertyChanged(nameof(Post));
            OnPropertyChanged(nameof(CanEdit));
        }
    }

    public bool CanEdit =>
        Post is not null && Post.UserId == _authService.CurrentUser?.UserId;

    public PostDetailPage(AppDatabase appDatabase, AuthService authService)
    {
        InitializeComponent();
        _appDatabase = appDatabase;
        _authService = authService;
        BindingContext = this;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("postId", out var value) &&
            int.TryParse(value?.ToString(), out var postId))
        {
            _postId = postId;
            _ = LoadPostAsync(postId);
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_postId > 0)
            await LoadPostAsync(_postId);
    }

    private async Task LoadPostAsync(int postId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        Post = await database.FindAsync<Post>(postId);
    }

    private async void OnEditPostClicked(object sender, EventArgs e)
    {
        if (CanEdit && Post is not null)
            await Shell.Current.GoToAsync($"{nameof(EditPostPage)}?postId={Post.PostId}");
    }
}
