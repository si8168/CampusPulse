using System.Collections.ObjectModel;
using CampusPulse.Models;
using CampusPulse.Services;

namespace CampusPulse.Views;

public partial class MyPostsPage : ContentPage
{
    private readonly AppDatabase _appDatabase;
    private readonly AuthService _authService;

    public ObservableCollection<Post> Posts { get; } = [];

    public MyPostsPage(AppDatabase appDatabase, AuthService authService)
    {
        InitializeComponent();
        _appDatabase = appDatabase;
        _authService = authService;
        BindingContext = this;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadPostsAsync();
    }

    private async Task LoadPostsAsync()
    {
        var currentUserId = _authService.CurrentUser?.UserId ?? 0;

        Posts.Clear();

        if (currentUserId <= 0)
            return;

        var database = await _appDatabase.GetConnectionAsync();

        var posts = await database.Table<Post>()
            .Where(post => post.UserId == currentUserId)
            .OrderByDescending(post => post.CreatedDate)
            .ToListAsync();

        foreach (var post in posts)
            Posts.Add(post);
    }
}
