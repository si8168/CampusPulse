using SQLite;
using CampusPulse.Models;

namespace CampusPulse.Services
{
    public class AppDatabase
    {
        private SQLiteAsyncConnection? _database;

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
        private static string GetDatabasePath()
        {
            try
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
                Role: "Student"),
            new SeedUser(
                DisplayName: "Student2",
                Email: "student2@campus.ac.nz",
                Password: "Student123!", // Yes creative password i know
                Role: "Student")
        };

        foreach (var seed in seededUsers)
        {
            var user = await _database!.Table<User>()
                .FirstOrDefaultAsync(existing => existing.Email == seed.Email);

            if (user is null)
                // MAUI Runtime Path
                return Path.Combine(FileSystem.AppDataDirectory, "campuspulse.db3");
            }
            catch
            {
                // Headless Test Environment Fallback
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "campuspulse_test.db3");
            }
        }

        if (adminUser is null)
            return;

        var categories = (await _database.Table<Category>().ToListAsync())
            .ToDictionary(category => category.Name, StringComparer.OrdinalIgnoreCase);


        var seededPosts = new[] // Add new posts here
        {
            new SeedPost(
                Key: "post-1",
                Title: "The fox",
                Content: "The quick brown fox jumped over the lazy dog, why did it do such a thing we will never know, however we do know that the quick brown fox did indeed jump over the lazy dog.",
                CategoryName: "General"),
            new SeedPost(
                Key: "post-2",
                Title: "Hi",
                Content: "How do i use this app?",
                CategoryName: "Academic"),
            new SeedPost(
                Key: "post-3",
                Title: "Chess club sign ups",
                Content: "Sign up for the chess club now, this will be hosted in SC096.",
                CategoryName: "Clubs & Societies"),
            new SeedPost(
                Key: "post-4",
                Title: "New vending machine stock",
                Content: "New stock has been added to the vending machines in SC173 and SC999.",
                CategoryName: "Campus Announcements")
        };

        foreach (var seed in seededPosts)
        public async Task<SQLiteAsyncConnection> GetConnectionAsync()
        {
            if (_database != null)
                return _database;

            var dbPath = GetDatabasePath();
            _database = new SQLiteAsyncConnection(dbPath);

            await _database.CreateTableAsync<User>();
            await _database.CreateTableAsync<Post>();
            await _database.CreateTableAsync<Event>();

            return _database;
        }
    }
}