/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj
*/

using System.Net;
using System.Net.Http.Json;
using Moq;
using Moq.Protected;
using Xunit;
using CampusPulse.Services;
using CampusPulse.Models;

namespace CampusPulse.Tests
{
    public class ModerationServiceTests
    {
        [Fact]
        public async Task FlagPostAsync_ShouldSetIsFlaggedToTrue()
        {
            // Arrange
            var database = new AppDatabase();
            var moderationService = new ModerationService(database);
            var db = await database.GetConnectionAsync();

            var samplePost = new Post
            {
                Title = "Flag Test Post",
                Content = "Content needing review",
                Category = "General",
                AuthorId = 1,
                AuthorName = "Student1",
                CreatedDate = DateTime.UtcNow,
                IsFlagged = false
            };

            await db.InsertAsync(samplePost);

            // Act
            var result = await moderationService.FlagPostAsync(samplePost.PostId, "Inappropriate content");

            // Assert
            Assert.True(result.Success);

            var updatedPost = await db.Table<Post>().FirstOrDefaultAsync(p => p.PostId == samplePost.PostId);
            Assert.NotNull(updatedPost);
            Assert.True(updatedPost.IsFlagged);

            // Cleanup
            await db.DeleteAsync(updatedPost);
        }

        [Fact]
        public async Task CommentReport_UsesApiOwnership_WhenLocalCommentIdBelongsToReporter()
        {
            var database = new AppDatabase();
            var db = await database.GetConnectionAsync();
            var reporterId = 700001;
            var otherUserId = 700002;
            var postId = 700003;
            var commentId = 700004;

            var localCollision = new Comment
            {
                CommentId = commentId,
                PostId = postId,
                UserId = reporterId,
                Content = "A different local comment",
                CreatedDate = DateTime.UtcNow
            };
            await db.InsertOrReplaceAsync(localCollision);

            var handlerMock = new Mock<HttpMessageHandler>(MockBehavior.Strict);
            handlerMock
                .Protected()
                .Setup<Task<HttpResponseMessage>>(
                    "SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync((HttpRequestMessage request, CancellationToken _) =>
                {
                    if (request.Method == HttpMethod.Get &&
                        request.RequestUri?.AbsolutePath == $"/api/posts/{postId}")
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(new Post
                            {
                                PostId = postId,
                                UserId = otherUserId,
                                Title = "API post",
                                Content = "API post content"
                            })
                        };
                    }

                    if (request.Method == HttpMethod.Get &&
                        request.RequestUri?.AbsolutePath == $"/api/posts/{postId}/comments")
                    {
                        var comment = new Comment
                        {
                            CommentId = commentId,
                            PostId = postId,
                            UserId = otherUserId,
                            Content = "Another user's API comment"
                        };
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(new[]
                            {
                                new PostCommentDetails(comment, "Other User")
                            })
                        };
                    }

                    if (request.Method == HttpMethod.Post &&
                        request.RequestUri?.AbsolutePath == "/api/users/display-names")
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(new Dictionary<int, string>
                            {
                                [reporterId] = "Reporter"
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
            var moderationService = new ModerationService(database, postService);

            try
            {
                var context = await moderationService.GetCommentReportContextAsync(
                    commentId,
                    reporterId,
                    postId);
                var result = await moderationService.SubmitCommentReportAsync(
                    commentId,
                    reporterId,
                    "Inappropriate comment",
                    postId);

                Assert.NotNull(context);
                Assert.Equal(otherUserId, context.Comment.UserId);
                Assert.Equal("Other User", context.AuthorDisplayName);
                Assert.True(result.Success);
            }
            finally
            {
                var reports = await db.Table<Report>()
                    .Where(report =>
                        report.ReportedByUserId == reporterId &&
                        report.TargetType == Report.CommentTargetType &&
                        report.TargetId == commentId)
                    .ToListAsync();
                foreach (var report in reports)
                    await db.DeleteAsync(report);

                await db.DeleteAsync(localCollision);
            }
        }
    }
}
