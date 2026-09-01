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
}
