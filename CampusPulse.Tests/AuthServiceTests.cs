/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj --verbosity quiet
*/

using Xunit;
using CampusPulse.Services;
using CampusPulse.Models;
using CampusPulse.Helpers;

namespace CampusPulse.Tests
{
    public class AuthServiceTests
    {
        [Fact]
        public void PasswordHasher_ShouldGenerateSaltedVerifiableHash()
        {
            // Arrange (SR-01)
            string rawPassword = "SecurePassword123!";

            // Act
            string hash1 = PasswordHasher.HashPassword(rawPassword);
            string hash2 = PasswordHasher.HashPassword(rawPassword);

            // Assert
            Assert.NotNull(hash1);
            Assert.NotEmpty(hash1);
            Assert.NotEqual(hash1, hash2);
            Assert.NotEqual(rawPassword, hash1);
            Assert.True(PasswordHasher.VerifyPassword(rawPassword, hash1));
            Assert.True(PasswordHasher.VerifyPassword(rawPassword, hash2));
            Assert.False(PasswordHasher.VerifyPassword("WrongPassword", hash1));
            Assert.False(PasswordHasher.NeedsRehash(hash1));
        }

        [Fact]
        public void Logout_ShouldNullifyCurrentUserSession()
        {
            // Arrange (SR-09)
            var authService = new AuthService(null!);
            var testUser = new User
            {
                UserId = 1,
                DisplayName = "Test Student",
                Email = "student@test.com",
                Role = "Student"
            };

            authService.SetCurrentUserForTesting(testUser);
            Assert.NotNull(authService.CurrentUser);

            // Act
            authService.Logout();

            // Assert
            Assert.Null(authService.CurrentUser);
            Assert.False(authService.IsAdmin);
        }
    }
}
