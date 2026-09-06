/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj --verbosity quiet
*/
using Xunit;
using CampusPulse.Services;
using CampusPulse.Models;

namespace CampusPulse.Tests
{
    public class AppShellTests
    {
        [Fact]
        public async Task AdminRouteAccess_ForNonAdminUser_ShouldBeDenied()
        {
            // Arrange
            var database = new AppDatabase();
            var authService = new AuthService(database);

            // Register and log in a regular student
            string email = "student_guard@campus.ac.nz";
            await authService.RegisterAsync("Guard Student", email, "Password123!");
            await authService.LoginAsync(email, "Password123!");

            // Act
            bool isAdmin = authService.IsAdmin;

            // Assert
            Assert.False(isAdmin);
            Assert.NotEqual("Admin", authService.CurrentUser?.Role);

            // Cleanup
            var db = await database.GetConnectionAsync();
            var user = await db.Table<User>().FirstOrDefaultAsync(u => u.Email == email);
            if (user != null)
            {
                await db.DeleteAsync(user);
            }
        }

        [Fact]
        public async Task AdminRouteAccess_ForAdminUser_ShouldBeAllowed()
        {
            // Arrange
            var database = new AppDatabase();
            var authService = new AuthService(database);

            // Register an account and manually assign Admin role in SQLite
            string email = "admin_guard@campus.ac.nz";
            await authService.RegisterAsync("Guard Admin", email, "Password123!");

            var db = await database.GetConnectionAsync();
            var user = await db.Table<User>().FirstOrDefaultAsync(u => u.Email == email);
            if (user != null)
            {
                user.Role = "Admin";
                await db.UpdateAsync(user);
            }

            // Log in as Admin
            await authService.LoginAsync(email, "Password123!");

            // Act
            bool isAdmin = authService.IsAdmin;

            // Assert
            Assert.True(isAdmin);
            Assert.Equal("Admin", authService.CurrentUser?.Role);

            // Cleanup
            if (user != null)
            {
                await db.DeleteAsync(user);
            }
        }
    }
}