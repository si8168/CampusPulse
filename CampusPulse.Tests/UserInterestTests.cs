using Xunit;
using SQLite;
using CampusPulse.Services;
using CampusPulse.Models;
using CampusPulse.ViewModels;

namespace CampusPulse.Tests;

public class UserInterestTests
{
    private async Task<AppDatabase> GetTestDatabaseAsync()
    {
        // Creates a clean, isolated database instance for each unit test run
        var database = new AppDatabase();
        var conn = await database.GetConnectionAsync();
        await conn.CreateTableAsync<UserInterest>();
        return database;
    }

    [Fact]
    public async Task FollowCategory_SavesRecord_ForCorrectUser()
    {
        var db = await GetTestDatabaseAsync();
        var service = new CategoryService(db);

        var result = await service.FollowCategoryAsync(userId: 1, categoryId: 10);
        var followedIds = await service.GetFollowedCategoryIdsAsync(1);

        Assert.True(result);
        Assert.Contains(10, followedIds);
    }

    [Fact]
    public async Task FollowCategory_DuplicateFollow_IsPrevented()
    {
        var db = await GetTestDatabaseAsync();
        var service = new CategoryService(db);

        await service.FollowCategoryAsync(userId: 1, categoryId: 10);
        await service.FollowCategoryAsync(userId: 1, categoryId: 10);
        var followedIds = await service.GetFollowedCategoryIdsAsync(1);

        Assert.Single(followedIds);
    }

    [Fact]
    public async Task UnfollowCategory_RemovesRecord_Correctly()
    {
        var db = await GetTestDatabaseAsync();
        var service = new CategoryService(db);
        await service.FollowCategoryAsync(userId: 1, categoryId: 10);

        var unfollowResult = await service.UnfollowCategoryAsync(userId: 1, categoryId: 10);
        var followedIds = await service.GetFollowedCategoryIdsAsync(1);

        Assert.True(unfollowResult);
        Assert.DoesNotContain(10, followedIds);
    }

    [Fact]
    public async Task UserInterests_AreIsolated_BetweenUsers()
    {
        var db = await GetTestDatabaseAsync();
        var service = new CategoryService(db);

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
        var database = await GetTestDatabaseAsync();
        var connection = await database.GetConnectionAsync();
        var categoryService = new CategoryService(database);
        var postService = new PostService(database);
        var authService = new AuthService(database);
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
