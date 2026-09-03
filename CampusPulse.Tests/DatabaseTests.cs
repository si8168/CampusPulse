using Xunit;
using CampusPulse.Services;
using CampusPulse.Models;

namespace CampusPulse.Tests
{
    public class DatabaseTests
    {
        [Fact]
        public async Task GetConnectionAsync_ShouldInitializeDatabaseAndTables()
        {
            // Arrange (SR-04)
            var database = new AppDatabase();

            // Act
            var connection = await database.GetConnectionAsync();

            // Assert
            Assert.NotNull(connection);
        }

        [Fact]
        public async Task Database_ShouldInsertAndRetrieveUserSafely()
        {
            // Arrange (SR-04)
            var database = new AppDatabase();
            var db = await database.GetConnectionAsync();

            var testUser = new User
            {
                DisplayName = "SQL Test User",
                Email = $"test_{Guid.NewGuid():N}@campus.ac.nz",
                PasswordHash = "HashedPassword123!",
                Role = "Student",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            // Act - Parameterized insertion via SQLite-net ORM
            await db.InsertAsync(testUser);

            var retrievedUser = await db.Table<User>()
                                       .FirstOrDefaultAsync(u => u.Email == testUser.Email);

            // Assert
            Assert.NotNull(retrievedUser);
            Assert.Equal(testUser.DisplayName, retrievedUser.DisplayName);
            Assert.Equal(testUser.Email, retrievedUser.Email);
            Assert.True(retrievedUser.UserId > 0);

            #region Cleanup
            await db.DeleteAsync(retrievedUser);
            #endregion
        }
    }
}