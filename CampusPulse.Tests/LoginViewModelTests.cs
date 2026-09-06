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
    public class LoginViewModelTests
    {
        [Fact]
        public async Task LoginCommand_WithEmptyCredentials_ShouldSetErrorMessage()
        {
            // Arrange
            var database = new AppDatabase();
            var authService = new AuthService(database);
            var viewModel = new LoginViewModel(authService)
            {
                Email = "",
                Password = ""
            };

            // Act
            await viewModel.LoginCommand.ExecuteAsync(null);

            // Assert
            Assert.False(authService.IsLoggedIn);
            Assert.NotNull(viewModel.ErrorMessage);
            Assert.NotEmpty(viewModel.ErrorMessage);
        }

        [Fact]
        public async Task LoginCommand_WithValidCredentials_ShouldAuthenticateUser()
        {
            // Arrange
            var database = new AppDatabase();
            var authService = new AuthService(database);

            // Register test user first
            string email = "teststudent@campus.ac.nz";
            string password = "Password123!";
            await authService.RegisterAsync("Test Student", email, password);

            var viewModel = new LoginViewModel(authService)
            {
                Email = email,
                Password = password
            };

            // Act
            await viewModel.LoginCommand.ExecuteAsync(null);

            // Assert
            Assert.True(authService.IsLoggedIn);
            Assert.Equal("Test Student", authService.CurrentUser?.DisplayName);

            // Cleanup
            var db = await database.GetConnectionAsync();
            var testUser = await db.Table<User>().FirstOrDefaultAsync(u => u.Email == email);
            if (testUser != null)
            {
                await db.DeleteAsync(testUser);
            }
        }
    }
}