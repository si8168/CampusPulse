/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj
*/
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusPulse.Models;
using CampusPulse.Services;
using Moq;
using Moq.Protected;
using Xunit;

namespace CampusPulse.Tests
{
    public class AppShellTests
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
                        var jsonString = request.Content?.ReadAsStringAsync().Result ?? "{}";
                        using var doc = JsonDocument.Parse(jsonString);
                        var root = doc.RootElement;

                        string email = string.Empty;
                        if (root.TryGetProperty("Email", out var prop) || root.TryGetProperty("email", out prop))
                        {
                            email = prop.GetString() ?? string.Empty;
                        }

                        var db = database.GetConnectionAsync().Result;
                        var existing = db.Table<User>().ToListAsync().Result
                            .FirstOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));

                        if (existing != null)
                        {
                            return new HttpResponseMessage(HttpStatusCode.OK)
                            {
                                Content = JsonContent.Create(existing)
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
        public async Task AdminRouteAccess_ForNonAdminUser_ShouldBeDenied()
        {
            // Arrange
            var database = new AppDatabase();
            var httpClient = CreateMockHttpClient(database);
            var authService = new AuthService(httpClient);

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
            var httpClient = CreateMockHttpClient(database);
            var authService = new AuthService(httpClient);

            // Register an account
            string email = "admin_guard@campus.ac.nz";
            await authService.RegisterAsync("Guard Admin", email, "Password123!");

            // Manually assign Admin role in SQLite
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