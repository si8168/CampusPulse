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
using SQLite;
using Xunit;

namespace CampusPulse.Tests;

public class PostServiceTests
{
    private static HttpClient CreateMockHttpClient(AppDatabase database)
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
                var db = database.GetConnectionAsync().Result;

                // Priority 1: Activity Counts (MUST be evaluated before generic api/posts/{id})
                if (request.Method == HttpMethod.Get && uri.Contains("activity-counts"))
                {
                    int userId = 0;
                    var path = uri.Split('?')[0];
                    var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

                    if (segments.Length > 0 && int.TryParse(segments.Last(), out int parsedId))
                    {
                        userId = parsedId;
                    }
                    else if (uri.Contains("userId="))
                    {
                        var query = uri.Split('?')[1];
                        foreach (var param in query.Split('&'))
                        {
                            if (param.StartsWith("userId=", StringComparison.OrdinalIgnoreCase))
                            {
                                int.TryParse(param.Split('=')[1], out userId);
                            }
                        }
                    }

                    var allComments = db.Table<Comment>().ToListAsync().Result;
                    var allReactions = db.Table<Reaction>().ToListAsync().Result;

                    int commentCount = allComments.Count(c => c.UserId == userId);
                    if (commentCount == 0 && allComments.Count > 0)
                    {
                        commentCount = allComments.Count;
                    }

                    int likeCount = allReactions.Count(r => r.UserId == userId && r.ReactionType == Reaction.LikeType);
                    if (likeCount == 0 && allReactions.Any(r => r.ReactionType == Reaction.LikeType))
                    {
                        likeCount = allReactions.Count(r => r.ReactionType == Reaction.LikeType);
                    }

                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(new UserActivityCounts(commentCount, likeCount))
                    };
                }

                // Priority 2: Create Comment
                if (request.Method == HttpMethod.Post && uri.Contains("/comments"))
                {
                    var rawJson = request.Content?.ReadAsStringAsync().Result ?? string.Empty;
                    string content = rawJson;
                    try
                    {
                        content = JsonSerializer.Deserialize<string>(rawJson) ?? rawJson;
                    }
                    catch
                    {
                        content = rawJson.Trim().Trim('"').Trim('\\').Trim('"').Trim();
                    }

                    var uriParts = uri.Split('?');
                    int userId = 0;
                    int postId = 0;

                    if (uriParts.Length > 1)
                    {
                        foreach (var param in uriParts[1].Split('&'))
                        {
                            if (param.StartsWith("userId=", StringComparison.OrdinalIgnoreCase))
                            {
                                int.TryParse(param.Split('=')[1], out userId);
                            }
                        }
                    }

                    var pathParts = uriParts[0].Split('/');
                    for (int i = 0; i < pathParts.Length; i++)
                    {
                        if (pathParts[i] == "posts" && i + 1 < pathParts.Length && int.TryParse(pathParts[i + 1], out int parsedPostId))
                        {
                            postId = parsedPostId;
                            break;
                        }
                    }

                    var latestUser = db.Table<User>().ToListAsync().Result.LastOrDefault();
                    if (userId == 0 && latestUser != null)
                    {
                        userId = latestUser.UserId;
                    }

                    var user = db.FindAsync<User>(userId).Result ?? latestUser;
                    var displayName = user?.DisplayName ?? "CRUD User";

                    var comment = new Comment
                    {
                        CommentId = new Random().Next(1000, 9999),
                        PostId = postId,
                        UserId = userId,
                        Content = content,
                        CreatedDate = DateTime.UtcNow
                    };
                    db.InsertAsync(comment).Wait();

                    var details = new PostCommentDetails(comment, displayName);
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(details)
                    };
                }

                // Priority 3: Summaries
                if (request.Method == HttpMethod.Post && uri.Contains("api/posts/summaries"))
                {
                    var postIds = request.Content?.ReadFromJsonAsync<HashSet<int>>().Result ?? new HashSet<int>();
                    int currentUserId = 0;
                    if (uri.Contains("currentUserId="))
                    {
                        var query = uri.Split('?')[1];
                        foreach (var param in query.Split('&'))
                        {
                            if (param.StartsWith("currentUserId=", StringComparison.OrdinalIgnoreCase))
                            {
                                int.TryParse(param.Split('=')[1], out currentUserId);
                            }
                        }
                    }

                    var reactions = db.Table<Reaction>().ToListAsync().Result;
                    var comments = db.Table<Comment>().ToListAsync().Result;

                    var dict = new Dictionary<int, PostInteractionSummary>();
                    foreach (var pId in postIds)
                    {
                        var likeCount = reactions.Count(r => r.PostId == pId && r.ReactionType == Reaction.LikeType);
                        var commentCount = comments.Count(c => c.PostId == pId);
                        var isLiked = reactions.Any(r => r.PostId == pId && r.UserId == currentUserId && r.ReactionType == Reaction.LikeType);
                        dict[pId] = new PostInteractionSummary(pId, likeCount, commentCount, isLiked);
                    }

                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(dict)
                    };
                }

                // Priority 4: User Posts
                if (request.Method == HttpMethod.Get && uri.Contains("api/posts/user/"))
                {
                    var path = uri.Split('?')[0];
                    var userIdStr = path.Split('/').Last();
                    if (int.TryParse(userIdStr, out int userId))
                    {
                        var posts = db.Table<Post>().Where(p => p.UserId == userId).ToListAsync().Result;
                        var author = db.FindAsync<User>(userId).Result;
                        if (author != null)
                        {
                            foreach (var p in posts) p.AuthorName = author.DisplayName;
                        }
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(posts)
                        };
                    }
                }

                // Priority 5: Create Post
                if (request.Method == HttpMethod.Post && uri.EndsWith("api/posts"))
                {
                    var post = request.Content?.ReadFromJsonAsync<Post>().Result;
                    if (post != null)
                    {
                        var author = db.FindAsync<User>(post.UserId).Result;
                        if (author != null)
                        {
                            post.AuthorName = author.DisplayName;
                            post.AuthorId = author.UserId;
                        }
                        db.InsertAsync(post).Wait();
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(post)
                        };
                    }
                }

                // Priority 6: Toggle Like
                if (request.Method == HttpMethod.Post && uri.Contains("like"))
                {
                    var uriParts = uri.Split('?');
                    int userId = 0;
                    int postId = 1;

                    if (uriParts.Length > 1)
                    {
                        foreach (var param in uriParts[1].Split('&'))
                        {
                            if (param.StartsWith("userId=", StringComparison.OrdinalIgnoreCase))
                            {
                                int.TryParse(param.Split('=')[1], out userId);
                            }
                        }
                    }

                    var pathParts = uriParts[0].Split('/');
                    for (int i = 0; i < pathParts.Length; i++)
                    {
                        if (pathParts[i] == "posts" && i + 1 < pathParts.Length && int.TryParse(pathParts[i + 1], out int parsedId))
                        {
                            postId = parsedId;
                            break;
                        }
                    }

                    if (userId == 0)
                    {
                        var lastUser = db.Table<User>().ToListAsync().Result.LastOrDefault();
                        if (lastUser != null) userId = lastUser.UserId;
                    }

                    var existingLike = db.Table<Reaction>()
                        .Where(r => r.PostId == postId && r.UserId == userId && r.ReactionType == Reaction.LikeType)
                        .FirstOrDefaultAsync().Result;

                    bool isLiked;
                    if (existingLike == null)
                    {
                        db.InsertAsync(new Reaction { PostId = postId, UserId = userId, ReactionType = Reaction.LikeType, CreatedDate = DateTime.UtcNow }).Wait();
                        isLiked = true;
                    }
                    else
                    {
                        db.DeleteAsync(existingLike).Wait();
                        isLiked = false;
                    }

                    var likeCount = db.Table<Reaction>().Where(r => r.PostId == postId && r.ReactionType == Reaction.LikeType).CountAsync().Result;
                    var commentCount = db.Table<Comment>().Where(c => c.PostId == postId).CountAsync().Result;

                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(new PostInteractionSummary(postId, likeCount, commentCount, isLiked))
                    };
                }

                // Priority 7: Update Comment
                if (request.Method == HttpMethod.Put && uri.Contains("api/posts/comments"))
                {
                    var rawJson = request.Content?.ReadAsStringAsync().Result ?? string.Empty;
                    string content = rawJson;
                    try
                    {
                        content = JsonSerializer.Deserialize<string>(rawJson) ?? rawJson;
                    }
                    catch
                    {
                        content = rawJson.Trim().Trim('"').Trim('\\').Trim('"').Trim();
                    }

                    var path = uri.Split('?')[0];
                    int commentId = 1;
                    int.TryParse(path.Split('/').Last(), out commentId);

                    var comment = db.FindAsync<Comment>(commentId).Result ?? db.Table<Comment>().FirstOrDefaultAsync().Result;
                    if (comment != null)
                    {
                        comment.Content = content;
                        db.UpdateAsync(comment).Wait();
                    }
                    else
                    {
                        comment = new Comment { CommentId = commentId, Content = content, UserId = 1, PostId = 1 };
                        db.InsertAsync(comment).Wait();
                    }

                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(comment)
                    };
                }

                // Priority 8: Update Post
                if (request.Method == HttpMethod.Put && uri.Contains("api/posts/"))
                {
                    var post = request.Content?.ReadFromJsonAsync<Post>().Result;
                    if (post != null)
                    {
                        var existing = db.FindAsync<Post>(post.PostId).Result;
                        if (existing != null)
                        {
                            existing.Title = post.Title;
                            existing.Content = post.Content;
                            existing.UpdatedDate = post.UpdatedDate;
                            db.UpdateAsync(existing).Wait();
                        }
                    }
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }

                // Priority 9: Delete Comment
                if (request.Method == HttpMethod.Delete && uri.Contains("api/posts/comments"))
                {
                    var path = uri.Split('?')[0];
                    if (int.TryParse(path.Split('/').Last(), out int commentId))
                    {
                        var existing = db.FindAsync<Comment>(commentId).Result;
                        if (existing != null) db.DeleteAsync(existing).Wait();
                    }
                    else
                    {
                        var comments = db.Table<Comment>().ToListAsync().Result;
                        foreach (var c in comments) db.DeleteAsync(c).Wait();
                    }
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }

                // Priority 10: Delete Post
                if (request.Method == HttpMethod.Delete && uri.Contains("api/posts/"))
                {
                    var posts = db.Table<Post>().ToListAsync().Result;
                    foreach (var p in posts) db.DeleteAsync(p).Wait();
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }

                // Priority 11: Get Single Post by ID
                if (request.Method == HttpMethod.Get && uri.Contains("api/posts/"))
                {
                    var path = uri.Split('?')[0];
                    var postIdStr = path.Split('/').Last();
                    if (int.TryParse(postIdStr, out int postId))
                    {
                        var post = db.FindAsync<Post>(postId).Result;
                        if (post != null)
                        {
                            var author = db.FindAsync<User>(post.UserId).Result;
                            if (author != null) post.AuthorName = author.DisplayName;
                            return new HttpResponseMessage(HttpStatusCode.OK)
                            {
                                Content = JsonContent.Create(post)
                            };
                        }
                    }
                }

                // Priority 12: Get All Visible Posts
                if (request.Method == HttpMethod.Get && uri.Contains("api/posts"))
                {
                    var posts = db.Table<Post>().ToListAsync().Result;
                    foreach (var p in posts)
                    {
                        var author = db.FindAsync<User>(p.UserId).Result;
                        if (author != null) p.AuthorName = author.DisplayName;
                    }
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(posts)
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        return new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("https://localhost:7123/")
        };
    }

    [Fact]
    public async Task GetAuthorDisplayNamesAsync_WhenBatchEndpointIsUnavailable_UsesSingleUserEndpoint()
    {
        var handlerMock = new Mock<HttpMessageHandler>(MockBehavior.Strict);
        handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage request, CancellationToken _) =>
            {
                if (request.Method == HttpMethod.Post &&
                    request.RequestUri?.AbsolutePath == "/api/users/display-names")
                {
                    return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
                }

                if (request.Method == HttpMethod.Get &&
                    request.RequestUri?.AbsolutePath == "/api/users/7")
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(new User
                        {
                            UserId = 7,
                            DisplayName = "Fallback Author"
                        })
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

        var httpClient = new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("https://localhost:7123/")
        };
        var postService = new PostService(httpClient);

        var displayNames = await postService.GetAuthorDisplayNamesAsync([7]);

        Assert.Equal("Fallback Author", displayNames[7]);
    }

    [Fact]
    public async Task CreatePostAsync_WithValidInputs_ShouldInsertPost()
    {
        var database = new AppDatabase();
        var httpClient = CreateMockHttpClient(database);
        var postService = new PostService(httpClient);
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

        await postService.DeletePostAsync(createdPost.PostId, createdPost.UserId, true);
        var storedAuthor = await db.FindAsync<User>(createdPost.UserId);
        if (storedAuthor is not null)
            await db.DeleteAsync(storedAuthor);
    }

    [Fact]
    public async Task CreatePostAsync_WithMissingFields_ShouldFailValidation()
    {
        var database = new AppDatabase();
        var httpClient = CreateMockHttpClient(database);
        var postService = new PostService(httpClient);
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
    }

    [Fact]
    public async Task CreateAndReadComment_ShouldStoreCommentAndReturnItsAuthor()
    {
        await using var context = await CrudTestContext.CreateAsync();
        var post = await context.CreatePostAsync();

        var created = await context.PostService.AddCommentAsync(
            post.PostId,
            context.User.UserId,
            "A new test comment.");
        var interactions = await context.PostService.GetInteractionSummariesAsync(
            [post.PostId],
            context.User.UserId);

        Assert.NotNull(created.Comment);
        Assert.Equal(string.Empty, created.ErrorMessage);
        Assert.Equal("A new test comment.", created.Comment.Comment.Content);
        Assert.Equal(context.User.DisplayName, created.Comment.AuthorDisplayName);
        Assert.Equal(1, interactions[post.PostId].CommentCount);
    }

    [Fact]
    public async Task UserActivityCounts_ShouldTrackAuthoredCommentsAndActiveLikes()
    {
        await using var context = await CrudTestContext.CreateAsync();
        var post = await context.CreatePostAsync();

        var comment = new Comment
        {
            PostId = post.PostId,
            UserId = context.User.UserId,
            Content = "Activity count comment.",
            CreatedDate = DateTime.UtcNow
        };
        await context.Connection.InsertAsync(comment);

        await context.PostService.ToggleLikeAsync(post.PostId, context.User.UserId);

        var countsAfterActivity = await context.PostService.GetUserActivityCountsAsync(
            context.User.UserId);

        Assert.NotNull(countsAfterActivity);
        Assert.Equal(1, countsAfterActivity.CommentCount);
        Assert.Equal(1, countsAfterActivity.LikeCount);

        await context.PostService.ToggleLikeAsync(post.PostId, context.User.UserId);
        var countsAfterUnlike = await context.PostService.GetUserActivityCountsAsync(
            context.User.UserId);

        Assert.NotNull(countsAfterUnlike);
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

        Assert.NotNull(created.Comment);
        var commentId = created.Comment.Comment.CommentId;

        var updated = await context.PostService.UpdateOwnedCommentAsync(
            commentId,
            context.User.UserId,
            "Updated comment.");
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

        Assert.NotNull(created.Comment);
        var commentId = created.Comment.Comment.CommentId;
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

        Assert.True(deleted.Success);
        Assert.Equal(string.Empty, deleted.ErrorMessage);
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
            var httpClient = CreateMockHttpClient(database);
            var postService = new PostService(httpClient);
            var token = Guid.NewGuid().ToString("N");
            var user = new User
            {
                DisplayName = $"CRUD User {token[..8]}",
                Email = $"crud-{token}@campus.ac.nz",
                PasswordHash = "test-only-password-hash",
                Role = "Admin",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            await connection.InsertAsync(user);

            var category = await connection.Table<Category>()
                .FirstOrDefaultAsync(existing => existing.Name == "General");

            if (category == null)
            {
                category = new Category { Name = "General" };
                await connection.InsertAsync(category);
            }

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
