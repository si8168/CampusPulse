using CampusPulse.Models;

namespace CampusPulse.Services;

public class CategoryService
{
    private readonly AppDatabase _database;

    public CategoryService(AppDatabase database)
    {
        _database = database;
    }

    public async Task<List<int>> GetFollowedCategoryIdsAsync(int userId)
    {
        if (userId <= 0) return new List<int>();

        var db = await _database.GetConnectionAsync();
        var interests = await db.Table<UserInterest>()
                                .Where(ui => ui.UserId == userId)
                                .ToListAsync();

        return interests.Select(ui => ui.CategoryId).ToList();
    }

    public async Task<bool> FollowCategoryAsync(int userId, int categoryId)
    {
        if (userId <= 0 || categoryId <= 0) return false;

        var db = await _database.GetConnectionAsync();

        var existing = await db.Table<UserInterest>()
                               .FirstOrDefaultAsync(ui => ui.UserId == userId && ui.CategoryId == categoryId);

        if (existing != null) return true;

        var userInterest = new UserInterest
        {
            UserId = userId,
            CategoryId = categoryId,
            CreatedDate = DateTime.UtcNow
        };

        return await db.InsertAsync(userInterest) > 0;
    }

    public async Task<bool> UnfollowCategoryAsync(int userId, int categoryId)
    {
        if (userId <= 0 || categoryId <= 0) return false;

        var db = await _database.GetConnectionAsync();

        var existing = await db.Table<UserInterest>()
                               .FirstOrDefaultAsync(ui => ui.UserId == userId && ui.CategoryId == categoryId);

        if (existing == null) return true;

        return await db.DeleteAsync(existing) > 0;
    }
}