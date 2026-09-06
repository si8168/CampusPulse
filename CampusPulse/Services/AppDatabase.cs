using CampusPulse.Models;
using SQLite;

namespace CampusPulse.Services;

public class AppDatabase
{
    private const string DatabaseFileName = "campuspulse.db3";
    private static readonly SemaphoreSlim InitializationLock = new(1, 1);

    private SQLiteAsyncConnection? _database;

    private static string GetDatabasePath()
    {
        try
        {
            return Path.Combine(FileSystem.AppDataDirectory, DatabaseFileName);
        }
        catch
        {
            return Path.Combine(
                AppContext.BaseDirectory,
                $"campuspulse_test_{Guid.NewGuid():N}.db3");
        }
    }

    public async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        if (_database is not null)
            return _database;

        await InitializationLock.WaitAsync();
        try
        {
            if (_database is not null)
                return _database;

            var database = new SQLiteAsyncConnection(GetDatabasePath());
            await InitializeAsync(database);

            _database = database;
            return _database;
        }
        finally
        {
            InitializationLock.Release();
        }
    }

    private static async Task InitializeAsync(SQLiteAsyncConnection database)
    {
        await database.ExecuteAsync("PRAGMA foreign_keys = ON;");

        await database.CreateTableAsync<User>();
        await database.CreateTableAsync<Category>();
        await CreateOrMigratePostTableAsync(database);
        await database.CreateTableAsync<Comment>();
        await database.CreateTableAsync<Reaction>();
        await database.CreateTableAsync<Event>();
        await database.CreateTableAsync<EventRegistration>();
        await database.CreateTableAsync<Report>();

        await CreateIndexesAsync(database);
        await SeedDefaultDataAsync(database);
    }

    private static async Task CreateOrMigratePostTableAsync(SQLiteAsyncConnection database)
    {
        await database.ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS "Post"
            (
                "PostId" INTEGER PRIMARY KEY AUTOINCREMENT,
                "SeedKey" TEXT NULL,
                "UserId" INTEGER NOT NULL,
                "Title" TEXT NOT NULL,
                "Content" TEXT NOT NULL,
                "CategoryId" INTEGER NOT NULL,
                "Category" TEXT NOT NULL DEFAULT '',
                "CreatedDate" INTEGER NOT NULL,
                "UpdatedDate" INTEGER NOT NULL,
                "IsHidden" INTEGER NOT NULL DEFAULT 0,
                "AuthorId" INTEGER NOT NULL DEFAULT 0,
                "AuthorName" TEXT NOT NULL DEFAULT '',
                "IsFlagged" INTEGER NOT NULL DEFAULT 0
            );
            """);

        var columns = (await database.GetTableInfoAsync(nameof(Post)))
            .Select(column => column.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        await AddColumnIfMissingAsync(database, columns, nameof(Post.SeedKey), "TEXT NULL");
        await AddColumnIfMissingAsync(database, columns, nameof(Post.UserId), "INTEGER NOT NULL DEFAULT 0");
        await AddColumnIfMissingAsync(database, columns, nameof(Post.CategoryId), "INTEGER NOT NULL DEFAULT 0");
        await AddColumnIfMissingAsync(database, columns, nameof(Post.Category), "TEXT NOT NULL DEFAULT ''");
        await AddColumnIfMissingAsync(database, columns, nameof(Post.UpdatedDate), "INTEGER NOT NULL DEFAULT 0");
        await AddColumnIfMissingAsync(database, columns, nameof(Post.IsHidden), "INTEGER NOT NULL DEFAULT 0");
        await AddColumnIfMissingAsync(database, columns, nameof(Post.AuthorId), "INTEGER NOT NULL DEFAULT 0");
        await AddColumnIfMissingAsync(database, columns, nameof(Post.AuthorName), "TEXT NOT NULL DEFAULT ''");
        await AddColumnIfMissingAsync(database, columns, nameof(Post.IsFlagged), "INTEGER NOT NULL DEFAULT 0");
    }

    private static async Task AddColumnIfMissingAsync(
        SQLiteAsyncConnection database,
        ISet<string> existingColumns,
        string columnName,
        string declaration)
    {
        if (!existingColumns.Add(columnName))
            return;

        await database.ExecuteAsync(
            $"ALTER TABLE \"Post\" ADD COLUMN \"{columnName}\" {declaration};");
    }

    private static async Task CreateIndexesAsync(SQLiteAsyncConnection database)
    {
        await database.ExecuteAsync(
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Post_SeedKey\" ON \"Post\" (\"SeedKey\");");
        await database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Post_UserId\" ON \"Post\" (\"UserId\");");
        await database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Comment_PostId\" ON \"Comment\" (\"PostId\");");
        await database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Comment_Post_User\" ON \"Comment\" (\"PostId\", \"UserId\");");
        await database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Reaction_PostId\" ON \"Reaction\" (\"PostId\");");

        await database.ExecuteAsync(
            """
            DELETE FROM "Reaction"
            WHERE "ReactionId" NOT IN
            (
                SELECT MIN("ReactionId")
                FROM "Reaction"
                GROUP BY "PostId", "UserId", "ReactionType"
            );
            """);
        await database.ExecuteAsync(
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Reaction_Post_User_Type"
            ON "Reaction" ("PostId", "UserId", "ReactionType");
            """);
        await database.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Report_Target\" ON \"Report\" (\"TargetType\", \"TargetId\");");
    }

    private static async Task SeedDefaultDataAsync(SQLiteAsyncConnection database)
    {
        await SeedCategoriesAsync(database);
        await SeedUsersAsync(database);
        await SeedPostsAsync(database);
    }

    private static async Task SeedCategoriesAsync(SQLiteAsyncConnection database) // Add new seeded categories here
    {
        var categoryNames = new[]
        {
            "General",
            "Academic",
            "Clubs & Societies",
            "Sports",
            "Campus Announcements"
        };

        var existingNames = (await database.Table<Category>().ToListAsync())
            .Select(category => category.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in categoryNames)
        {
            if (existingNames.Add(name))
                await database.InsertAsync(new Category { Name = name });
        }
    }

    private static async Task SeedUsersAsync(SQLiteAsyncConnection database) // Add new seeded users here
    {
        var seededUsers = new[] // (DisplayName | Email | Password | Role)
        {
            new SeedUser("Admin", "admin@campus.ac.nz", "Admin123!", "Admin"),
            new SeedUser("Student", "student@campus.ac.nz", "Student123!", "Student"),
            new SeedUser("Student2", "student2@campus.ac.nz", "Student123!", "Student")
        };

        foreach (var seed in seededUsers)
        {
            var user = await database.Table<User>()
                .FirstOrDefaultAsync(existing => existing.Email == seed.Email);

            if (user is null)
            {
                await database.InsertAsync(new User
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
            var passwordNeedsRehash =
                !passwordChanged && Helpers.PasswordHasher.NeedsRehash(user.PasswordHash);
            var hasChanges =
                user.DisplayName != seed.DisplayName ||
                user.Role != seed.Role ||
                !user.IsActive ||
                passwordChanged ||
                passwordNeedsRehash;

            if (!hasChanges)
                continue;

            user.DisplayName = seed.DisplayName;
            user.Role = seed.Role;
            user.IsActive = true;

            if (passwordChanged || passwordNeedsRehash)
                user.PasswordHash = Helpers.PasswordHasher.HashPassword(seed.Password);

            await database.UpdateAsync(user);
        }
    }

    private static async Task SeedPostsAsync(SQLiteAsyncConnection database)
    {
        var users = (await database.Table<User>().ToListAsync())
            .GroupBy(user => user.Email, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.First(),
                StringComparer.OrdinalIgnoreCase);

        var categories = (await database.Table<Category>().ToListAsync())
            .ToDictionary(category => category.Name, StringComparer.OrdinalIgnoreCase);

        var seededPosts = new[] // Add new seeded posts here (SeedKey | Title | Content | CategoryName | AuthorEmail)
        {
            new SeedPost(
                "post-1",
                "The fox",
                "The quick brown fox jumped over the lazy dog, why did it do such a thing we will never know, however we do know that the quick brown fox did indeed jump over the lazy dog.",
                "General",
                "admin@campus.ac.nz"),
            new SeedPost(
                "post-2", 
                "Hi", 
                "How do i use this app?", 
                "Academic",
                "student@campus.ac.nz"),
            new SeedPost(
                "post-3",
                "Chess club sign ups",
                "Sign up for the chess club now, this will be hosted in SC096.",
                "Clubs & Societies",
                "student2@campus.ac.nz"),
            new SeedPost(
                "post-4",
                "New vending machine stock",
                "New stock has been added to the vending machines in SC173 and SC999.",
                "Campus Announcements",
                "admin@campus.ac.nz")
        };

        foreach (var seed in seededPosts)
        {
            if (!categories.TryGetValue(seed.CategoryName, out var category))
                continue;

            if (!users.TryGetValue(seed.AuthorEmail, out var author))
                continue;

            var post = await database.Table<Post>()
                .FirstOrDefaultAsync(existing => existing.SeedKey == seed.Key);

            if (post is null)
            {
                var now = DateTime.UtcNow;
                await database.InsertAsync(new Post
                {
                    SeedKey = seed.Key,
                    UserId = author.UserId,
                    Title = seed.Title,
                    Content = seed.Content,
                    CategoryId = category.CategoryId,
                    Category = category.Name,
                    CreatedDate = now,
                    UpdatedDate = now,
                    IsHidden = false,
                    AuthorId = author.UserId,
                    AuthorName = author.DisplayName,
                    IsFlagged = false
                });
                continue;
            }

            var hasChanges =
                post.UserId != author.UserId ||
                post.Title != seed.Title ||
                post.Content != seed.Content ||
                post.CategoryId != category.CategoryId ||
                post.Category != category.Name ||
                post.AuthorId != author.UserId ||
                post.AuthorName != author.DisplayName;

            if (!hasChanges)
                continue;

            post.UserId = author.UserId;
            post.Title = seed.Title;
            post.Content = seed.Content;
            post.CategoryId = category.CategoryId;
            post.Category = category.Name;
            post.AuthorId = author.UserId;
            post.AuthorName = author.DisplayName;
            post.UpdatedDate = DateTime.UtcNow;
            await database.UpdateAsync(post);
        }
    }

    private sealed record SeedPost(
        string Key,
        string Title,
        string Content,
        string CategoryName,
        string AuthorEmail);

    private sealed record SeedUser(
        string DisplayName,
        string Email,
        string Password,
        string Role);
}
