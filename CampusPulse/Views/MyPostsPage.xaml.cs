using System.Collections.ObjectModel;
using CampusPulse.Models;
using CampusPulse.Services;

namespace CampusPulse.Views;

[QueryProperty(nameof(UserId), "userId")]
public partial class MyPostsPage : ContentPage
{
    private readonly AppDatabase _appDatabase;

    public ObservableCollection<Post> Posts { get; } = [];

    public int UserId { get; set; }

    public MyPostsPage(AppDatabase appDatabase)
    {
        InitializeComponent();
        _appDatabase = appDatabase;
        BindingContext = this;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadPostsAsync();
    }

    private async Task LoadPostsAsync()
    {
        var currentUserId = UserId > 0
            ? UserId
            : Preferences.Default.Get("CurrentUserId", 0);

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
