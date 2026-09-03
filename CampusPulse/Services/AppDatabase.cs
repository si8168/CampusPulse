using SQLite;
using CampusPulse.Models;

namespace CampusPulse.Services
{
    public class AppDatabase
    {
        private SQLiteAsyncConnection? _database;

        private static string GetDatabasePath()
        {
            try
            {
                // MAUI Runtime Path
                return Path.Combine(FileSystem.AppDataDirectory, "campuspulse.db3");
            }
            catch
            {
                // Headless Test Environment Fallback
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "campuspulse_test.db3");
            }
        }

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