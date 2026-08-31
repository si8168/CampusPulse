using SQLite;
using CampusPulse.Models;

namespace CampusPulse.Services;

// Temporarly disabled

public class AppDatabase
{
    /*
    private SQLiteAsyncConnection _database;
    private static readonly string DbPath = Path.Combine(FileSystem.AppDataDirectory, "campuspulse.db3");

    public AppDatabase()
    {
    }

    private async Task InitAsync()
    {
        if (_database != null)
            return;

        _database = new SQLiteAsyncConnection(DbPath);

        // Create all database tables based on shared models
        await _database.CreateTableAsync<User>();
        await _database.CreateTableAsync<Category>();
        await _database.CreateTableAsync<Post>();
        await _database.CreateTableAsync<Comment>();
        await _database.CreateTableAsync<Reaction>();
        await _database.CreateTableAsync<Event>();
        await _database.CreateTableAsync<EventRegistration>();
        await _database.CreateTableAsync<Report>();

        await SeedDefaultDataAsync();
    }

    public async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        await InitAsync();
        return _database;
    }

    private async Task SeedDefaultDataAsync()
    {
        // Seed default categories if none exist
        if (await _database.Table<Category>().CountAsync() == 0)
        {
            var defaultCategories = new List<Category>
            {
                new Category { Name = "General" },
                new Category { Name = "Academic" },
                new Category { Name = "Clubs & Societies" },
                new Category { Name = "Sports" },
                new Category { Name = "Campus Announcements" }
            };
            await _database.InsertAllAsync(defaultCategories);
        }

        // Seed default Admin user for testing
        if (await _database.Table<User>().CountAsync() == 0)
        {
            var adminUser = new User
            {
                DisplayName = "Campus Admin",
                Email = "admin@campus.ac.nz",
                PasswordHash = Helpers.PasswordHasher.HashPassword("Admin123!"),
                Role = "Admin",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            await _database.InsertAsync(adminUser);
        }
    } */
}