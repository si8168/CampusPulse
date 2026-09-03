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

        await _database.ExecuteAsync("PRAGMA foreign_keys = ON;");

        await _database.CreateTableAsync<User>();
        await _database.CreateTableAsync<Category>();
        await _database.ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS "Post"
            (
                "PostId" INTEGER PRIMARY KEY AUTOINCREMENT,
                "SeedKey" TEXT NULL,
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

        var postColumns = await _database.GetTableInfoAsync(nameof(Post));
        if (postColumns.All(column => column.Name != nameof(Post.SeedKey)))
            await _database.ExecuteAsync("ALTER TABLE \"Post\" ADD COLUMN \"SeedKey\" TEXT NULL;");

        await _database.ExecuteAsync(
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Post_SeedKey\" ON \"Post\" (\"SeedKey\");");

        await _database.CreateTableAsync<Comment>();
        await _database.CreateTableAsync<Reaction>();
        await _database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Comment_PostId\" ON \"Comment\" (\"PostId\");");
        await _database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Comment_Post_User\" ON \"Comment\" (\"PostId\", \"UserId\");");
        await _database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Reaction_PostId\" ON \"Reaction\" (\"PostId\");");
        await _database.ExecuteAsync(
            """
            DELETE FROM "Reaction"
            WHERE "ReactionId" NOT IN
            (
                SELECT MIN("ReactionId")
                FROM "Reaction"
                GROUP BY "PostId", "UserId", "ReactionType"
            );
            """);
        await _database.ExecuteAsync(
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Reaction_Post_User_Type"
            ON "Reaction" ("PostId", "UserId", "ReactionType");
            """);
        await _database.CreateTableAsync<Event>();
        await _database.CreateTableAsync<EventRegistration>();
        await _database.CreateTableAsync<Report>();
        await _database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Report_Target\" ON \"Report\" (\"TargetType\", \"TargetId\");");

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

        await SeedUsersAsync();
        await SeedPostsAsync();
    }

    private async Task SeedUsersAsync()
    {
        var seededUsers = new[] // Add new users here
        {
            new SeedUser(
                DisplayName: "Admin",
                Email: "admin@campus.ac.nz",
                Password: "Admin123!",
                Role: "Admin"),
            new SeedUser(
                DisplayName: "Student",
                Email: "student@campus.ac.nz",
                Password: "Student123!",
                Role: "Student")
        };

        foreach (var seed in seededUsers)
        {
            var user = await _database!.Table<User>()
                .FirstOrDefaultAsync(existing => existing.Email == seed.Email);

            if (user is null)
            {
                await _database.InsertAsync(new User
                {
                    DisplayName = seed.DisplayName,
                    Email = seed.Email,
                    PasswordHash = Helpers.PasswordHasher.HashPassword(seed.Password),
                    Role = seed.Role,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                });
                continue;
            }

            var passwordChanged =
                !Helpers.PasswordHasher.VerifyPassword(seed.Password, user.PasswordHash);
            var hasChanges =
                user.DisplayName != seed.DisplayName ||
                user.Role != seed.Role ||
                !user.IsActive ||
                passwordChanged;

            if (!hasChanges)
                continue;

            user.DisplayName = seed.DisplayName;
            user.Role = seed.Role;
            user.IsActive = true;

            if (passwordChanged)
                user.PasswordHash = Helpers.PasswordHasher.HashPassword(seed.Password);

            await _database.UpdateAsync(user);
        }
    }

    private async Task SeedPostsAsync()
    {
        var adminUser = await _database!.Table<User>()
            .FirstOrDefaultAsync(user => user.Role == "Admin");

        if (adminUser is null)
            return;

        var categories = (await _database.Table<Category>().ToListAsync())
            .ToDictionary(category => category.Name, StringComparer.OrdinalIgnoreCase);

        // These posts are just for testing and will be hidden/removed later
        var seededPosts = new[] // Add new posts here
        {
            new SeedPost(
                Key: "test-post-1",
                Title: "Test post1, length length length length length length length length length length length length length length1",
                Content: "Test Post2, length length length length length length length length length length length length length length2",
                CategoryName: "General"),
            new SeedPost(
                Key: "test-post-2",
                Title: "Test post3, 3",
                Content: "Test Post4, 4",
                CategoryName: "Academic"),
            new SeedPost(
                Key: "test-post-3",
                Title: "Test post3, length length length length5",
                Content: "Test Post4, length length length length 6",
                CategoryName: "Clubs & Societies"),
            new SeedPost(
                Key: "test-post-4",
                Title: "Test post7, length length length length length length length length length length length length length length length length length length length length length length length length length length length length7",
                Content: "Test Post8, length length length length length length length length length length length length length length length length length length length length length length length length length length length length8",
                CategoryName: "Campus Announcements")
        };

        foreach (var seed in seededPosts)
        {
            if (!categories.TryGetValue(seed.CategoryName, out var category))
                continue;

            var post = await _database.Table<Post>()
                .FirstOrDefaultAsync(existing => existing.SeedKey == seed.Key);

            if (post is null)
            {
                var now = DateTime.UtcNow;
                await _database.InsertAsync(new Post
                {
                    SeedKey = seed.Key,
                    UserId = adminUser.UserId,
                    Title = seed.Title,
                    Content = seed.Content,
                    CategoryId = category.CategoryId,
                    CreatedDate = now,
                    UpdatedDate = now,
                    IsHidden = false
                });
                continue;
            }

            var hasChanges =
                post.SeedKey != seed.Key ||
                post.UserId != adminUser.UserId ||
                post.Title != seed.Title ||
                post.Content != seed.Content ||
                post.CategoryId != category.CategoryId;

            if (!hasChanges)
                continue;

            post.SeedKey = seed.Key;
            post.UserId = adminUser.UserId;
            post.Title = seed.Title;
            post.Content = seed.Content;
            post.CategoryId = category.CategoryId;
            post.UpdatedDate = DateTime.UtcNow;
            await _database.UpdateAsync(post);
        }
    }

    private sealed record SeedPost(
        string Key,
        string Title,
        string Content,
        string CategoryName);

    private sealed record SeedUser(
        string DisplayName,
        string Email,
        string Password,
        string Role);
}
