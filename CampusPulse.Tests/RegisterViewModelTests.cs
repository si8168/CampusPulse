/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj
*/

using System.Net;
using System.Net.Http.Json;
using CampusPulse.Models;
using CampusPulse.Services;
using CampusPulse.ViewModels;
using Moq;
using Moq.Protected;
using Xunit;

namespace CampusPulse.Tests
{
    public class RegisterViewModelTests
    {
        private HttpClient CreateMockHttpClient(AppDatabase database)
        {
            var handlerMock = new Mock<HttpMessageHandler>(MockBehavior.Strict);

            handlerMock
                .Protected()
                .Setup<Task<HttpResponseMessage>>(
                    "SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>()
                )
                .ReturnsAsync((HttpRequestMessage request, CancellationToken token) =>
                {
                    var uri = request.RequestUri?.ToString() ?? string.Empty;

                    if (request.Method == HttpMethod.Post && uri.Contains("api/users/register"))
                    {
                        var user = request.Content?.ReadFromJsonAsync<User>().Result;
                        if (user != null)
                        {
                            var db = database.GetConnectionAsync().Result;
                            db.InsertAsync(user).Wait();
                            return new HttpResponseMessage(HttpStatusCode.OK)
                            {
                                Content = JsonContent.Create(user)
                            };
                        }
                    }

                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                });

            return new HttpClient(handlerMock.Object)
            {
                BaseAddress = new Uri("https://localhost:7123/")
            };
        }

        [Fact]
        public async Task RegisterCommand_WithBlankDisplayName_ShouldFailValidation()
        {
            // Arrange
            var database = new AppDatabase();
            var httpClient = CreateMockHttpClient(database);
            var authService = new AuthService(httpClient);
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
        public async Task RegisterCommand_WithMismatchedPasswords_ShouldFailValidation()
        {
            // Arrange
            var database = new AppDatabase();
            var httpClient = CreateMockHttpClient(database);
            var authService = new AuthService(httpClient);
            var viewModel = new RegisterViewModel(authService)
            {
                DisplayName = "Jane Doe",
                Email = "student@campus.ac.nz",
                Password = "Password123!",
                ConfirmPassword = "DifferentPassword123!"
            };

            // Act
            await viewModel.RegisterCommand.ExecuteAsync(null);

            // Assert
            Assert.Contains("do not match", viewModel.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task RegisterCommand_WithValidDetails_ShouldCreateUserRecord()
        {
            // Arrange
            var database = new AppDatabase();
            var httpClient = CreateMockHttpClient(database);
            var authService = new AuthService(httpClient);
            string email = "newuser@campus.ac.nz";

            var viewModel = new RegisterViewModel(authService)
            {
                DisplayName = "Jane Doe",
                Email = email,
                Password = "SecurePassword123!",
                ConfirmPassword = "SecurePassword123!"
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
