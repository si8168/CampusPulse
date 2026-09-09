/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj
*/

using CampusPulse.Models;
using CampusPulse.Services;
using SQLite;
using Xunit;

namespace CampusPulse.Tests;

public class PostServiceTests
{
    [Fact]
    public async Task CreatePostAsync_WithValidInputs_ShouldInsertPost()
    {
        var database = new AppDatabase();
        var postService = new PostService(database);
        var token = Guid.NewGuid().ToString("N");
        var testAuthor = new User
        {
            DisplayName = "Alex",
            Email = $"Alex{token}@campus.ac.nz"
        };
        var title = $"Campus Hackathon {token}";
        const string content = "Join us this weekend for coding and pizza!";
        const string category = "Events";

        var result = await postService.CreatePostAsync(title, content, category, testAuthor);
        var db = await database.GetConnectionAsync();
        var createdPost = await db.Table<Post>()
            .FirstOrDefaultAsync(post => post.Title == title);

        Assert.True(result.Success);
        Assert.Equal("Post created successfully.", result.Message);
        Assert.NotNull(createdPost);
        Assert.Equal(content, createdPost.Content);
        Assert.Equal(category, createdPost.Category);

        await postService.DeletePostAsync(createdPost.PostId, createdPost.UserId, true);
        var storedAuthor = await db.FindAsync<User>(createdPost.UserId);
        if (storedAuthor is not null)
            await db.DeleteAsync(storedAuthor);
    }

    [Fact]
    public async Task CreatePostAsync_WithMissingFields_ShouldFailValidation()
    {
        var database = new AppDatabase();
        var postService = new PostService(database);
        var testAuthor = new User { UserId = 1, DisplayName = "User" };

        var missingTitle = await postService.CreatePostAsync(
            "",
            "Valid content",
            "General",
            testAuthor);
        var missingAuthor = await postService.CreatePostAsync(
            "Valid Title",
            "Valid content",
            "General",
            null!);

        Assert.False(missingTitle.Success);
        Assert.False(missingAuthor.Success);
    }

    [Fact]
    public async Task CreateAndRead_ShouldExposePostToFeedAndOwningUsersPostList()
    {
        await using var context = await CrudTestContext.CreateAsync();

        var createdPost = await context.CreatePostAsync();
        var directResult = await context.PostService.GetPostAsync(createdPost.PostId);
        var feedResults = await context.PostService.GetVisiblePostsAsync();
        var myPostResults = await context.PostService.GetPostsByUserAsync(context.User.UserId);

        Assert.NotNull(directResult);
        Assert.Equal(context.User.UserId, directResult.UserId);
        Assert.Equal(context.User.DisplayName, directResult.AuthorName);
        Assert.Contains(feedResults, post => post.PostId == createdPost.PostId);
        Assert.Contains(myPostResults, post => post.PostId == createdPost.PostId);
    }

    [Fact]
    public async Task Update_ShouldBeReturnedByFeedAndOwningUsersPostList()
    {
        await using var context = await CrudTestContext.CreateAsync();
        var createdPost = await context.CreatePostAsync();
        var updatedAt = DateTime.UtcNow.AddMinutes(1);

        var wasUpdated = await context.PostService.UpdateOwnedPostAsync(
            createdPost.PostId,
            context.User.UserId,
            "Updated CRUD title",
            "Updated CRUD content.",
            updatedAt);
        var feedPost = (await context.PostService.GetVisiblePostsAsync())
            .Single(post => post.PostId == createdPost.PostId);
        var myPost = (await context.PostService.GetPostsByUserAsync(context.User.UserId))
            .Single(post => post.PostId == createdPost.PostId);

        Assert.True(wasUpdated);
        Assert.Equal("Updated CRUD title", feedPost.Title);
        Assert.Equal("Updated CRUD content.", feedPost.Content);
        Assert.Equal(updatedAt, feedPost.UpdatedDate);
        Assert.Equal(feedPost.Title, myPost.Title);
        Assert.Equal(feedPost.Content, myPost.Content);
    }

    [Fact]
    public async Task Delete_ShouldRemovePostFromFeedMyPostsAndRelatedTables()
    {
        await using var context = await CrudTestContext.CreateAsync();
        var createdPost = await context.CreatePostAsync();
        var comment = new Comment
        {
            PostId = createdPost.PostId,
            UserId = context.User.UserId,
            Content = "Comment removed with its post."
        };
        await context.Connection.InsertAsync(comment);
        await context.Connection.InsertAsync(new Reaction
        {
            PostId = createdPost.PostId,
            UserId = context.User.UserId,
            ReactionType = Reaction.LikeType
        });
        await context.Connection.InsertAsync(new Report
        {
            ReportedByUserId = context.User.UserId,
            TargetType = Report.PostTargetType,
            TargetId = createdPost.PostId,
            Reason = "Post CRUD cleanup test"
        });
        await context.Connection.InsertAsync(new Report
        {
            ReportedByUserId = context.User.UserId,
            TargetType = Report.CommentTargetType,
            TargetId = comment.CommentId,
            Reason = "Comment CRUD cleanup test"
        });

        var wasDeleted = await context.PostService.DeleteOwnedPostAsync(
            createdPost.PostId,
            context.User.UserId);

        Assert.True(wasDeleted);
        Assert.Null(await context.PostService.GetPostAsync(createdPost.PostId));
        Assert.DoesNotContain(
            await context.PostService.GetVisiblePostsAsync(),
            post => post.PostId == createdPost.PostId);
        Assert.DoesNotContain(
            await context.PostService.GetPostsByUserAsync(context.User.UserId),
            post => post.PostId == createdPost.PostId);
        Assert.Equal(0, await context.Connection.Table<Comment>()
            .Where(existing => existing.PostId == createdPost.PostId)
            .CountAsync());
        Assert.Equal(0, await context.Connection.Table<Reaction>()
            .Where(existing => existing.PostId == createdPost.PostId)
            .CountAsync());
        Assert.Equal(0, await context.Connection.Table<Report>()
            .Where(existing =>
                (existing.TargetType == Report.PostTargetType &&
                 existing.TargetId == createdPost.PostId) ||
                (existing.TargetType == Report.CommentTargetType &&
                 existing.TargetId == comment.CommentId))
            .CountAsync());
    }

    [Fact]
    public async Task CreateAndReadComment_ShouldStoreCommentAndReturnItsAuthor()
    {
        await using var context = await CrudTestContext.CreateAsync();
        var post = await context.CreatePostAsync();

        var created = await context.PostService.AddCommentAsync(
            post.PostId,
            context.User.UserId,
            "  A new test comment.  ");
        var comments = await context.PostService.GetCommentsAsync(post.PostId);
        var interactions = await context.PostService.GetInteractionSummariesAsync(
            [post.PostId],
            context.User.UserId);

        Assert.NotNull(created.Comment);
        Assert.Equal(string.Empty, created.ErrorMessage);
        Assert.Equal("A new test comment.", created.Comment.Comment.Content);
        Assert.Equal(context.User.DisplayName, created.Comment.AuthorDisplayName);
        var storedComment = Assert.Single(comments);
        Assert.Equal(created.Comment.Comment.CommentId, storedComment.Comment.CommentId);
        Assert.Equal(context.User.DisplayName, storedComment.AuthorDisplayName);
        Assert.Equal(1, interactions[post.PostId].CommentCount);
    }

    [Fact]
    public async Task UserActivityCounts_ShouldTrackAuthoredCommentsAndActiveLikes()
    {
        await using var context = await CrudTestContext.CreateAsync();
        var post = await context.CreatePostAsync();
        await context.PostService.AddCommentAsync(
            post.PostId,
            context.User.UserId,
            "Activity count comment.");
        await context.PostService.ToggleLikeAsync(post.PostId, context.User.UserId);

        var countsAfterActivity = await context.PostService.GetUserActivityCountsAsync(
            context.User.UserId);

        Assert.Equal(1, countsAfterActivity.CommentCount);
        Assert.Equal(1, countsAfterActivity.LikeCount);

        await context.PostService.ToggleLikeAsync(post.PostId, context.User.UserId);
        var countsAfterUnlike = await context.PostService.GetUserActivityCountsAsync(
            context.User.UserId);

        Assert.Equal(1, countsAfterUnlike.CommentCount);
        Assert.Equal(0, countsAfterUnlike.LikeCount);
    }

    [Fact]
    public async Task UpdateComment_ShouldPersistChangesToOwnedComment()
    {
        await using var context = await CrudTestContext.CreateAsync();
        var post = await context.CreatePostAsync();
        var created = await context.PostService.AddCommentAsync(
            post.PostId,
            context.User.UserId,
            "Original comment.");
        var commentId = Assert.IsType<Comment>(created.Comment?.Comment).CommentId;

        var updated = await context.PostService.UpdateOwnedCommentAsync(
            commentId,
            context.User.UserId,
            "  Updated comment.  ");
        var storedComment = await context.Connection.FindAsync<Comment>(commentId);

        Assert.NotNull(updated.Comment);
        Assert.Equal(string.Empty, updated.ErrorMessage);
        Assert.Equal("Updated comment.", updated.Comment.Content);
        Assert.NotNull(storedComment);
        Assert.Equal("Updated comment.", storedComment.Content);
    }

    [Fact]
    public async Task DeleteComment_ShouldRemoveOwnedCommentAndItsReports()
    {
        await using var context = await CrudTestContext.CreateAsync();
        var post = await context.CreatePostAsync();
        var created = await context.PostService.AddCommentAsync(
            post.PostId,
            context.User.UserId,
            "Comment to delete.");
        var commentId = Assert.IsType<Comment>(created.Comment?.Comment).CommentId;
        await context.Connection.InsertAsync(new Report
        {
            ReportedByUserId = context.User.UserId,
            TargetType = Report.CommentTargetType,
            TargetId = commentId,
            Reason = "Comment deletion test"
        });

        var deleted = await context.PostService.DeleteOwnedCommentAsync(
            commentId,
            context.User.UserId);
        var comments = await context.PostService.GetCommentsAsync(post.PostId);
        var interactions = await context.PostService.GetInteractionSummariesAsync(
            [post.PostId],
            context.User.UserId);

        Assert.True(deleted.Success);
        Assert.Equal(string.Empty, deleted.ErrorMessage);
        Assert.Null(await context.Connection.FindAsync<Comment>(commentId));
        Assert.DoesNotContain(comments, item => item.Comment.CommentId == commentId);
        Assert.Equal(0, interactions[post.PostId].CommentCount);
        Assert.Equal(0, await context.Connection.Table<Report>()
            .Where(report =>
                report.TargetType == Report.CommentTargetType &&
                report.TargetId == commentId)
            .CountAsync());
    }

    private sealed class CrudTestContext : IAsyncDisposable
    {
        public SQLiteAsyncConnection Connection { get; }

        public PostService PostService { get; }

        public User User { get; }

        public Category Category { get; }

        private CrudTestContext(
            SQLiteAsyncConnection connection,
            PostService postService,
            User user,
            Category category)
        {
            Connection = connection;
            PostService = postService;
            User = user;
            Category = category;
        }

        public static async Task<CrudTestContext> CreateAsync()
        {
            var database = new AppDatabase();
            var connection = await database.GetConnectionAsync();
            var postService = new PostService(database);
            var token = Guid.NewGuid().ToString("N");
            var user = new User
            {
                DisplayName = $"CRUD User {token[..8]}",
                Email = $"crud-{token}@campus.ac.nz",
                PasswordHash = "test-only-password-hash",
                Role = "Student",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            await connection.InsertAsync(user);

            var category = await connection.Table<Category>()
                .FirstAsync(existing => existing.Name == "General");

            return new CrudTestContext(connection, postService, user, category);
        }

        public async Task<Post> CreatePostAsync()
        {
            var token = Guid.NewGuid().ToString("N");
            var title = $"CRUD post {token}";
            var wasCreated = await PostService.CreatePostAsync(
                User.UserId,
                title,
                "Original CRUD post content.",
                Category.CategoryId);

            if (!wasCreated)
                throw new InvalidOperationException("The CRUD test post could not be created.");

            return await Connection.Table<Post>()
                .FirstAsync(post => post.Title == title && post.UserId == User.UserId);
        }

        public async ValueTask DisposeAsync()
        {
            var ownedPosts = await Connection.Table<Post>()
                .Where(post => post.UserId == User.UserId)
                .ToListAsync();

            foreach (var post in ownedPosts)
                await PostService.DeletePostAsync(post.PostId, User.UserId, true);

            await Connection.ExecuteAsync(
                "DELETE FROM \"Report\" WHERE \"ReportedByUserId\" = ?",
                User.UserId);
            await Connection.DeleteAsync(User);
        }
    }
}
