using CampusPulse.Models;
using CampusPulse.Services;

namespace CampusPulse.Views;

public partial class PostDetailPage : ContentPage, IQueryAttributable
{
    private readonly AppDatabase _appDatabase;
    private Post? _post;

    public Post? Post
    {
        get => _post;
        private set
        {
            _post = value;
            OnPropertyChanged(nameof(Post));
        }
    }

    public PostDetailPage(AppDatabase appDatabase)
    {
        InitializeComponent();
        _appDatabase = appDatabase;
        BindingContext = this;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("postId", out var value) &&
            int.TryParse(value?.ToString(), out var postId))
            _ = LoadPostAsync(postId);
    }

    private async Task LoadPostAsync(int postId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        Post = await database.FindAsync<Post>(postId);
    }
}
