using Xunit;
using SQLite;
using CampusPulse.Services;
using CampusPulse.Models;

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
}