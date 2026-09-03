using CampusPulse.Models;

namespace CampusPulse.Services;

public class PostService
{
    private readonly AppDatabase _database;

    public PostService(AppDatabase database)
    {
        _database = database;
    }

    public async Task<List<Post>> GetVisiblePostsAsync()
    {
        var connection = await _database.GetConnectionAsync();

        return await connection.Table<Post>()
            .Where(post => post.IsHidden == false)
            .OrderByDescending(post => post.CreatedDate)
            .ToListAsync();
    }

    public async Task<IReadOnlyDictionary<int, string>> GetAuthorDisplayNamesAsync(
        IEnumerable<int> userIds)
    {
        var requestedUserIds = userIds.ToHashSet();
        if (requestedUserIds.Count == 0)
            return new Dictionary<int, string>();

        var connection = await _database.GetConnectionAsync();
        var users = await connection.Table<User>().ToListAsync();

        return users
            .Where(user => requestedUserIds.Contains(user.UserId))
            .ToDictionary(user => user.UserId, user => user.DisplayName);
    }

    public async Task<List<Category>> GetCategoriesAsync()
    {
        var connection = await _database.GetConnectionAsync();

        return await connection.Table<Category>()
            .OrderBy(category => category.Name)
            .ToListAsync();
    }

    public async Task<bool> CreatePostAsync(
        int userId,
        string title,
        string content,
        int categoryId)
    {
        var connection = await _database.GetConnectionAsync();
        var now = DateTime.UtcNow;
        var post = new Post
        {
            UserId = userId,
            Title = title,
            Content = content,
            CategoryId = categoryId,
            CreatedDate = now,
            UpdatedDate = now,
            IsHidden = false
        };

        return await connection.InsertAsync(post) == 1;
    }

    public async Task<Post?> GetOwnedPostAsync(int postId, int userId)
    {
        var connection = await _database.GetConnectionAsync();

        return await connection.Table<Post>()
            .FirstOrDefaultAsync(post => post.PostId == postId && post.UserId == userId);
    }

    public async Task<bool> UpdateOwnedPostAsync(
        int postId,
        int userId,
        string title,
        string content,
        DateTime updatedDate)
    {
        var connection = await _database.GetConnectionAsync();
        var post = await connection.Table<Post>()
            .FirstOrDefaultAsync(existing =>
                existing.PostId == postId && existing.UserId == userId);

        if (post is null)
            return false;

        post.Title = title;
        post.Content = content;
        post.UpdatedDate = updatedDate;

        return await connection.UpdateAsync(post) == 1;
    }

    public async Task<bool> DeleteOwnedPostAsync(int postId, int userId)
    {
        var connection = await _database.GetConnectionAsync();
        var post = await connection.Table<Post>()
            .FirstOrDefaultAsync(existing =>
                existing.PostId == postId && existing.UserId == userId);

        return post is not null && await connection.DeleteAsync(post) == 1;
    }
}
