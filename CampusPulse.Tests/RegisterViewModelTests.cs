/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj --verbosity quiet
*/

using Xunit;
using CampusPulse.ViewModels;
using CampusPulse.Services;
using CampusPulse.Models;

namespace CampusPulse.Tests
{
    public class RegisterViewModelTests
    {
        [Fact]
        public async Task RegisterCommand_WithBlankDisplayName_ShouldFailValidation()
        {
            // Arrange
            var database = new AppDatabase();
            var authService = new AuthService(database);
            var viewModel = new RegisterViewModel(authService)
            {
                DisplayName = "",
                Email = "student@campus.ac.nz",
                Password = "Password123!"
            };

            // Act
            await viewModel.RegisterCommand.ExecuteAsync(null);

            // Assert
            Assert.NotNull(viewModel.ErrorMessage);
            Assert.Contains("required", viewModel.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task RegisterCommand_WithValidDetails_ShouldCreateUserRecord()
        {
            // Arrange
            var database = new AppDatabase();
            var authService = new AuthService(database);
            string email = "newuser@campus.ac.nz";

            var viewModel = new RegisterViewModel(authService)
            {
                DisplayName = "Jane Doe",
                Email = email,
                Password = "SecurePassword123!"
            };

            // Act
            await viewModel.RegisterCommand.ExecuteAsync(null);

            // Assert
            var db = await database.GetConnectionAsync();
            var createdUser = await db.Table<User>().FirstOrDefaultAsync(u => u.Email == email);

            Assert.NotNull(createdUser);
            Assert.Equal("Jane Doe", createdUser.DisplayName);

            // Cleanup
            if (createdUser != null)
            {
                await db.DeleteAsync(createdUser);
            }
        }
    }
}