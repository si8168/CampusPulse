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
    public class LoginViewModelTests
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
                    else if (request.Method == HttpMethod.Post && uri.Contains("api/users/login"))
                    {
                        var body = request.Content?.ReadFromJsonAsync<Dictionary<string, string>>().Result;
                        var email = body?.GetValueOrDefault("Email") ?? string.Empty;
                        var db = database.GetConnectionAsync().Result;
                        var existing = db.Table<User>().FirstOrDefaultAsync(u => u.Email == email).Result;

                        if (existing != null)
                        {
                            return new HttpResponseMessage(HttpStatusCode.OK)
                            {
                                Content = JsonContent.Create(existing)
                            };
                        }
                        return new HttpResponseMessage(HttpStatusCode.BadRequest)
                        {
                            Content = new StringContent("Invalid credentials.")
                        };
                    }

                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                });

            return new HttpClient(handlerMock.Object)
            {
                BaseAddress = new Uri("https://localhost:7123/")
            };
        }

        [Fact]
        public async Task LoginCommand_WithEmptyCredentials_ShouldSetErrorMessage()
        {
            // Arrange
            var database = new AppDatabase();
            var httpClient = CreateMockHttpClient(database);
            var authService = new AuthService(httpClient);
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
            var httpClient = CreateMockHttpClient(database);
            var authService = new AuthService(httpClient);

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