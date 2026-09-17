using System.Net;
using System.Net.Http.Json;
using CampusPulse.Models;
using CampusPulse.Services;
using CampusPulse.Shared.Contracts;
using Xunit;

namespace CampusPulse.Tests;

public class ModerationServiceTests
{
    [Fact]
    public async Task PostReport_UsesApiOwnershipAndSubmitsToApi()
    {
        const int reporterId = 700001;
        const int authorId = 700002;
        const int postId = 700003;
        var handler = new ReportingApiHandler(new Post
        {
            PostId = postId,
            UserId = authorId,
            AuthorId = authorId,
            AuthorName = "Other User",
            Title = "API post",
            Content = "API post content"
        }, reporterId);
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://localhost:7123/")
        };
        var moderationService = new ModerationService(httpClient, new PostService(httpClient));

        var context = await moderationService.GetPostReportContextAsync(postId, reporterId);
        var result = await moderationService.SubmitPostReportAsync(
            postId,
            reporterId,
            "Inappropriate post");

        Assert.NotNull(context);
        Assert.Equal(authorId, context.Post.UserId);
        Assert.Equal("Other User", context.AuthorDisplayName);
        Assert.Equal("Reporter", context.ReporterDisplayName);
        Assert.True(result.Success);
        Assert.NotNull(handler.ReceivedReport);
        Assert.Equal(reporterId, handler.ReceivedReport.ReportedByUserId);
        Assert.Equal(postId, handler.ReceivedReport.TargetId);
        Assert.Equal(Report.PostTargetType, handler.ReceivedReport.TargetType);
    }

    [Fact]
    public async Task PostReportContext_RejectsTheActualApiOwner()
    {
        const int reporterId = 800001;
        const int postId = 800002;
        var handler = new ReportingApiHandler(new Post
        {
            PostId = postId,
            UserId = reporterId,
            AuthorId = reporterId,
            AuthorName = "Reporter",
            Title = "Owned API post",
            Content = "Owned content"
        }, reporterId);
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://localhost:7123/")
        };
        var moderationService = new ModerationService(httpClient, new PostService(httpClient));

        var context = await moderationService.GetPostReportContextAsync(postId, reporterId);

        Assert.Null(context);
    }

    private sealed class ReportingApiHandler : HttpMessageHandler
    {
        private readonly Post _post;
        private readonly int _reporterId;

        public CreateReportRequest? ReceivedReport { get; private set; }

        public ReportingApiHandler(Post post, int reporterId)
        {
            _post = post;
            _reporterId = reporterId;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get &&
                request.RequestUri?.AbsolutePath == $"/api/posts/{_post.PostId}")
            {
                return JsonResponse(_post);
            }

            if (request.Method == HttpMethod.Post &&
                request.RequestUri?.AbsolutePath == "/api/users/display-names")
            {
                return JsonResponse(new Dictionary<int, string>
                {
                    [_reporterId] = "Reporter",
                    [_post.UserId] = _post.AuthorName
                });
            }

            if (request.Method == HttpMethod.Post &&
                request.RequestUri?.AbsolutePath == "/api/reports")
            {
                ReceivedReport = await request.Content!.ReadFromJsonAsync<CreateReportRequest>(
                    cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = JsonContent.Create(new Report
                    {
                        ReportId = 1,
                        ReportedByUserId = ReceivedReport!.ReportedByUserId,
                        TargetType = ReceivedReport.TargetType,
                        TargetId = ReceivedReport.TargetId,
                        Reason = ReceivedReport.Reason
                    })
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage JsonResponse<T>(T value) => new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(value)
        };
    }
}
