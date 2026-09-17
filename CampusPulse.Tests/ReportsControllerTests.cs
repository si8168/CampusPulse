using CampusPulse.API;
using CampusPulse.API.Controllers;
using ApiModels = CampusPulse.API.Models;
using CampusPulse.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CampusPulse.Tests;

public class ReportsControllerTests
{
    [Fact]
    public async Task CreateReport_WithNullReason_ReturnsBadRequest()
    {
        await using var context = await ReportingContext.CreateAsync();
        var controller = new ReportsController(context.Database);

        var result = await controller.CreateReport(new CreateReportRequest
        {
            ReportedByUserId = context.Reporter.UserId,
            TargetType = ApiModels.Report.PostTargetType,
            TargetId = context.Post.PostId,
            Reason = null!
        });

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task CreateReport_AllowsAnotherUsersPostAndRejectsOnlyTheOwner()
    {
        await using var context = await ReportingContext.CreateAsync();
        var controller = new ReportsController(context.Database);

        var otherUsersPostResult = await controller.CreateReport(new CreateReportRequest
        {
            ReportedByUserId = context.Reporter.UserId,
            TargetType = ApiModels.Report.PostTargetType,
            TargetId = context.Post.PostId,
            Reason = "This post needs moderator review."
        });

        var createdResult = Assert.IsType<CreatedAtActionResult>(otherUsersPostResult.Result);
        var createdReport = Assert.IsType<ApiModels.Report>(createdResult.Value);
        Assert.Equal(context.Reporter.UserId, createdReport.ReportedByUserId);
        Assert.Equal(context.Post.PostId, createdReport.TargetId);

        var duplicateResult = await controller.CreateReport(new CreateReportRequest
        {
            ReportedByUserId = context.Reporter.UserId,
            TargetType = ApiModels.Report.PostTargetType,
            TargetId = context.Post.PostId,
            Reason = "Duplicate pending report."
        });
        Assert.IsType<ConflictObjectResult>(duplicateResult.Result);

        var ownPostResult = await controller.CreateReport(new CreateReportRequest
        {
            ReportedByUserId = context.Author.UserId,
            TargetType = ApiModels.Report.PostTargetType,
            TargetId = context.Post.PostId,
            Reason = "Trying to report my own post."
        });
        var ownPostError = Assert.IsType<BadRequestObjectResult>(ownPostResult.Result);
        Assert.Contains("own post", ownPostError.Value?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateReport_AllowsReportingAnotherUserAccount()
    {
        await using var context = await ReportingContext.CreateAsync();
        var controller = new ReportsController(context.Database);

        var result = await controller.CreateReport(new CreateReportRequest
        {
            ReportedByUserId = context.Reporter.UserId,
            TargetType = ApiModels.Report.UserTargetType,
            TargetId = context.Author.UserId,
            Reason = "Account behaviour needs review."
        });

        var createdResult = Assert.IsType<CreatedAtActionResult>(result.Result);
        var report = Assert.IsType<ApiModels.Report>(createdResult.Value);
        Assert.Equal(ApiModels.Report.UserTargetType, report.TargetType);
        Assert.Equal(context.Author.UserId, report.TargetId);
    }

    private sealed class ReportingContext : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        public CampusPulseDbContext Database { get; }
        public ApiModels.User Reporter { get; }
        public ApiModels.User Author { get; }
        public ApiModels.Post Post { get; }

        private ReportingContext(
            SqliteConnection connection,
            CampusPulseDbContext database,
            ApiModels.User reporter,
            ApiModels.User author,
            ApiModels.Post post)
        {
            _connection = connection;
            Database = database;
            Reporter = reporter;
            Author = author;
            Post = post;
        }

        public static async Task<ReportingContext> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<CampusPulseDbContext>()
                .UseSqlite(connection)
                .Options;
            var database = new CampusPulseDbContext(options);
            await database.Database.EnsureCreatedAsync();

            var reporter = new ApiModels.User
            {
                DisplayName = "Reporter",
                Email = $"reporter-{Guid.NewGuid():N}@campus.ac.nz",
                PasswordHash = "test-only",
                IsActive = true
            };
            var author = new ApiModels.User
            {
                DisplayName = "Author",
                Email = $"author-{Guid.NewGuid():N}@campus.ac.nz",
                PasswordHash = "test-only",
                IsActive = true
            };
            database.Users.AddRange(reporter, author);
            await database.SaveChangesAsync();

            var categoryId = await database.Categories.Select(category => category.CategoryId).FirstAsync();
            var post = new ApiModels.Post
            {
                UserId = author.UserId,
                AuthorId = author.UserId,
                Title = "Another user's API post",
                Content = "Post content",
                CategoryId = categoryId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };
            database.Posts.Add(post);
            await database.SaveChangesAsync();

            return new ReportingContext(connection, database, reporter, author, post);
        }

        public async ValueTask DisposeAsync()
        {
            await Database.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
