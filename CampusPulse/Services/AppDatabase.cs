using CampusPulse.Models;
using SQLite;

namespace CampusPulse.Services;

public class AppDatabase
{
    private static readonly string DbPath =
        Path.Combine(FileSystem.AppDataDirectory, "campuspulse.db3");

    private SQLiteAsyncConnection? _database;

    public async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        if (_database is not null)
            return _database;

        _database = new SQLiteAsyncConnection(DbPath);

        // Foreign keys must be enabled on every SQLite connection.
        await _database.ExecuteAsync("PRAGMA foreign_keys = ON;");

        // Create the referenced tables before Post.
        await _database.CreateTableAsync<User>();
        await _database.CreateTableAsync<Category>();
        await _database.ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS "Post"
            (
                "PostId" INTEGER PRIMARY KEY AUTOINCREMENT,
                "UserId" INTEGER NOT NULL,
                "Title" TEXT NOT NULL,
                "Content" TEXT NOT NULL,
                "CategoryId" INTEGER NOT NULL,
                "CreatedDate" INTEGER NOT NULL,
                "UpdatedDate" INTEGER NOT NULL,
                "IsHidden" INTEGER NOT NULL DEFAULT 0,
                FOREIGN KEY ("UserId") REFERENCES "User" ("UserId"),
                FOREIGN KEY ("CategoryId") REFERENCES "Category" ("CategoryId")
            );
            """);

        await _database.CreateTableAsync<Comment>();
        await _database.CreateTableAsync<Reaction>();
        await _database.CreateTableAsync<Event>();
        await _database.CreateTableAsync<EventRegistration>();
        await _database.CreateTableAsync<Report>();

        await SeedDefaultDataAsync();
        return _database;
    }

    private async Task SeedDefaultDataAsync()
    {
        if (await _database!.Table<Category>().CountAsync() == 0)
        {
            await _database.InsertAllAsync(
            new List<Category>
            {
                new Category { Name = "General" },
                new Category { Name = "Academic" },
                new Category { Name = "Clubs & Societies" },
                new Category { Name = "Sports" },
                new Category { Name = "Campus Announcements" }
            });
        }

        if (await _database.Table<User>().CountAsync() == 0)
        {
            await _database.InsertAsync(new User
            {
                DisplayName = "Campus Admin",
                Email = "admin@campus.ac.nz",
                PasswordHash = Helpers.PasswordHasher.HashPassword("Admin123!"),
                Role = "Admin",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });
        }

        if (await _database.Table<Post>().CountAsync() == 0)
        {
            var adminUser = await _database.Table<User>().FirstOrDefaultAsync(u => u.Role == "Admin");
            var generalCategory = await _database.Table<Category>().FirstOrDefaultAsync(c => c.Name == "General");
            if (adminUser != null && generalCategory != null)
            {
                await _database.InsertAsync(new Post
                {
                    // Will removed once completed
                    UserId = adminUser.UserId,
                    Title = "Test post1, length length length length length length length length length length length length length length1",
                    Content = "Test Post2, length length length length length length length length length length length length length length2",
                    CategoryId = generalCategory.CategoryId,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow,
                    IsHidden = false
                });
            }
        }
    }
}
