using System.Collections.ObjectModel;
using CampusPulse.Models;
using SQLite;

namespace CampusPulse.Views;

[QueryProperty(nameof(UserId), "userId")]
public partial class MyPostsPage : ContentPage
{
    public ObservableCollection<Post.Posts> Posts { get; } = [];

    public int UserId { get; set; }

    public MyPostsPage()
    {
        InitializeComponent();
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

        var databasePath = Path.Combine(FileSystem.AppDataDirectory, "campuspulse.db3");
        var database = new SQLiteAsyncConnection(databasePath);

        await database.CreateTableAsync<Post.Posts>();

        var posts = await database.Table<Post.Posts>()
            .Where(post => post.UserId == currentUserId)
            .OrderByDescending(post => post.CreatedDate)
            .ToListAsync();

        foreach (var post in posts)
            Posts.Add(post);
    }
}
