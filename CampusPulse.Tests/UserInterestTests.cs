using CampusPulse.Models;
using CampusPulse.Services;
using CampusPulse.ViewModels;
using Microsoft.Maui;
using Moq;
using Moq.Protected;
using SQLite;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace CampusPulse.Tests;

public class UserInterestTests
{
    private readonly List<UserInterest> _inMemoryInterests = new();

    private HttpClient CreateMockHttpClient()
    {
        var defaultCategories = new List<Category>
        {
            new Category { CategoryId = 1, Name = "General" },
            new Category { CategoryId = 2, Name = "Academic" }
        };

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

                if (request.Method == HttpMethod.Get && uri.Contains("api/categories/followed/"))
                {
                    var userIdStr = uri.Split('/').Last();
                    if (int.TryParse(userIdStr, out int userId))
                    {
                        var ids = _inMemoryInterests
                            .Where(ui => ui.UserId == userId)
                            .Select(ui => ui.CategoryId)
                            .ToList();

                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(ids)
                        };
                    }
                }
                else if (request.Method == HttpMethod.Get && uri.Contains("api/categories"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(defaultCategories)
                    };
                }
                else if (request.Method == HttpMethod.Get && uri.Contains("api/posts"))
                {
                    var dummyPosts = new List<Post>
                    {
                        new Post { PostId = 101, UserId = 101, Title = "General Post", Content = "Test", CategoryId = 1, AuthorName = "General Author", IsHidden = false, IsFlagged = false },
                        new Post { PostId = 102, UserId = 102, Title = "Academic Post", Content = "Test", CategoryId = 2, AuthorName = "Academic Author", IsHidden = false, IsFlagged = false }
                    };

                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(dummyPosts)
                    };
                }
                else if (request.Method == HttpMethod.Post && uri.Contains("api/categories/follow"))
                {
                    var dto = request.Content?.ReadFromJsonAsync<UserInterest>().Result;
                    if (dto != null)
                    {
                        if (!_inMemoryInterests.Any(ui => ui.UserId == dto.UserId && ui.CategoryId == dto.CategoryId))
                        {
                            _inMemoryInterests.Add(new UserInterest { UserId = dto.UserId, CategoryId = dto.CategoryId, CreatedDate = DateTime.UtcNow });
                        }
                    }
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }
                else if (request.Method == HttpMethod.Post && uri.Contains("api/categories/unfollow"))
                {
                    var dto = request.Content?.ReadFromJsonAsync<UserInterest>().Result;
                    if (dto != null)
                    {
                        var existing = _inMemoryInterests.FirstOrDefault(ui => ui.UserId == dto.UserId && ui.CategoryId == dto.CategoryId);
                        if (existing != null)
                        {
                            _inMemoryInterests.Remove(existing);
                        }
                    }
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

        return new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("https://localhost:7123/")
        };
    }

    private async Task<AppDatabase> GetTestDatabaseAsync()
    {
        var database = new AppDatabase();
        var conn = await database.GetConnectionAsync();
        await conn.CreateTableAsync<UserInterest>();
        return database;
    }

    [Fact]
    public async Task FollowCategory_SavesRecord_ForCorrectUser()
    {
        _inMemoryInterests.Clear();
        var httpClient = CreateMockHttpClient();
        var service = new CategoryService(httpClient);

        var result = await service.FollowCategoryAsync(userId: 1, categoryId: 10);
        var followedIds = await service.GetFollowedCategoryIdsAsync(1);

        Assert.True(result);
        Assert.Contains(10, followedIds);
    }

    [Fact]
    public async Task FollowCategory_DuplicateFollow_IsPrevented()
    {
        _inMemoryInterests.Clear();
        var httpClient = CreateMockHttpClient();
        var service = new CategoryService(httpClient);

        await service.FollowCategoryAsync(userId: 1, categoryId: 10);
        await service.FollowCategoryAsync(userId: 1, categoryId: 10);
        var followedIds = await service.GetFollowedCategoryIdsAsync(1);

        Assert.Single(followedIds);
    }

    [Fact]
    public async Task UnfollowCategory_RemovesRecord_Correctly()
    {
        _inMemoryInterests.Clear();
        var httpClient = CreateMockHttpClient();
        var service = new CategoryService(httpClient);
        await service.FollowCategoryAsync(userId: 1, categoryId: 10);

        var unfollowResult = await service.UnfollowCategoryAsync(userId: 1, categoryId: 10);
        var followedIds = await service.GetFollowedCategoryIdsAsync(1);

        Assert.True(unfollowResult);
        Assert.DoesNotContain(10, followedIds);
    }

    [Fact]
    public async Task UserInterests_AreIsolated_BetweenUsers()
    {
        _inMemoryInterests.Clear();
        var httpClient = CreateMockHttpClient();
        var service = new CategoryService(httpClient);

        await service.FollowCategoryAsync(userId: 1, categoryId: 10);
        await service.FollowCategoryAsync(userId: 2, categoryId: 20);

        var user1Interests = await service.GetFollowedCategoryIdsAsync(1);
        var user2Interests = await service.GetFollowedCategoryIdsAsync(2);

        Assert.Contains(10, user1Interests);
        Assert.DoesNotContain(20, user1Interests);
        Assert.Contains(20, user2Interests);
        Assert.DoesNotContain(10, user2Interests);
    }

    [Fact]
    public async Task FollowingFeed_FiltersAndUpdatesWhenCategoriesChange()
    {
        _inMemoryInterests.Clear();
        var httpClient = CreateMockHttpClient();
        var database = await GetTestDatabaseAsync();
        var connection = await database.GetConnectionAsync();
        var categoryService = new CategoryService(httpClient);
        var postService = new PostService(httpClient);
        var authService = new AuthService(httpClient);

        var user = new User
        {
            DisplayName = "Following Feed User",
            Email = $"following-{Guid.NewGuid():N}@campus.ac.nz",
            PasswordHash = "test-only-password-hash",
            Role = "Student",
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };
        await connection.InsertAsync(user);

        try
        {
            var categories = await postService.GetCategoriesAsync();
            var general = categories.Single(category => category.Name == "General");
            var academic = categories.Single(category => category.Name == "Academic");
            await categoryService.FollowCategoryAsync(user.UserId, general.CategoryId);
            authService.SetCurrentUserForTesting(user);

            var viewModel = new FeedViewModel(postService, authService, categoryService);
            await viewModel.LoadPostsAsync();
            viewModel.ShowFollowingPosts();

            Assert.NotEmpty(viewModel.Posts);
            Assert.All(viewModel.Posts, item =>
                Assert.Equal(general.CategoryId, item.Post.CategoryId));
            Assert.All(viewModel.Posts, item =>
                Assert.Equal(general.Name, item.Post.Category));
            Assert.All(viewModel.Posts, item =>
                Assert.NotEqual("Unknown user", item.AuthorDisplayName));
            Assert.True(viewModel.Categories.Single(item =>
                item.CategoryId == general.CategoryId).IsFollowed);
            Assert.Equal("Categories (1) ▼", viewModel.CategoryMenuButtonText);

            viewModel.ToggleCategoryMenu();
            Assert.Equal("Categories (1) ▲", viewModel.CategoryMenuButtonText);
            viewModel.ShowAllPosts();
            viewModel.ShowFollowingPosts();
            Assert.Equal("Categories (1) ▼", viewModel.CategoryMenuButtonText);

            var followAcademic = await viewModel.ToggleCategoryFollowAsync(academic.CategoryId);

            Assert.True(followAcademic.Success);
            Assert.Contains(viewModel.Posts, item =>
                item.Post.CategoryId == academic.CategoryId);

            var unfollowGeneral = await viewModel.ToggleCategoryFollowAsync(general.CategoryId);

            Assert.True(unfollowGeneral.Success);
            Assert.DoesNotContain(viewModel.Posts, item =>
                item.Post.CategoryId == general.CategoryId);
            Assert.All(viewModel.Posts, item =>
                Assert.Equal(academic.CategoryId, item.Post.CategoryId));
        }
        finally
        {
            await connection.ExecuteAsync(
                "DELETE FROM \"UserInterests\" WHERE \"UserId\" = ?",
                user.UserId);
            await connection.DeleteAsync(user);
        }
    }
}
