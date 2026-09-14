using System.Net;
using System.Net.Http.Json;
using CampusPulse.Models;
using CampusPulse.Services;
using CampusPulse.ViewModels;
using Moq;
using Moq.Protected;
using Xunit;

namespace CampusPulse.Tests;

public class AdminModerationViewModelTests
{
    private static HttpClient CreateMockHttpClient(
        IReadOnlyList<User>? users = null,
        TimeSpan? userResponseDelay = null)
    {
        return new HttpClient(new AdminApiHandler(users ?? [], userResponseDelay ?? TimeSpan.Zero))
        {
            BaseAddress = new Uri("https://localhost:7123/")
        };
    }

    [Fact]
    public async Task ReportStatusFilter_ShowsOnlyTheSelectedStatus()
    {
        var database = new AppDatabase();
        var httpClient = CreateMockHttpClient();
        var connection = await database.GetConnectionAsync();
        var moderationService = new ModerationService(database);
        var authService = new AuthService(httpClient);
        var admin = new User
        {
            DisplayName = "Report Filter Admin",
            Email = $"report-filter-{Guid.NewGuid():N}@campus.ac.nz",
            PasswordHash = "test-only-password-hash",
            Role = "Admin",
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };
        await connection.InsertAsync(admin);

        var reports = new[]
        {
            CreateReport(admin.UserId, Report.PendingStatus),
            CreateReport(admin.UserId, "Resolved"),
            CreateReport(admin.UserId, "Dismissed")
        };

        foreach (var report in reports)
            await connection.InsertAsync(report);

        try
        {
            authService.SetCurrentUserForTesting(admin);
            var viewModel = new AdminModerationViewModel(
                moderationService,
                httpClient,
                authService);

            await viewModel.LoadAsync();

            Assert.All(reports, expected =>
                Assert.Contains(viewModel.Reports, report => report.ReportId == expected.ReportId));

            AssertFilter(viewModel, Report.PendingStatus, reports[0].ReportId);
            AssertFilter(viewModel, "Resolved", reports[1].ReportId);
            AssertFilter(viewModel, "Dismissed", reports[2].ReportId);

            viewModel.SelectedReportStatus = "All";
            Assert.All(reports, expected =>
                Assert.Contains(viewModel.Reports, report => report.ReportId == expected.ReportId));
        }
        finally
        {
            foreach (var report in reports)
                await connection.DeleteAsync(report);

            await connection.DeleteAsync(admin);
        }
    }

    [Fact]
    public async Task ConcurrentLoads_DoNotDuplicateUsers()
    {
        var database = new AppDatabase();
        var connection = await database.GetConnectionAsync();
        var admin = new User
        {
            DisplayName = "Concurrent Load Admin",
            Email = $"concurrent-load-{Guid.NewGuid():N}@campus.ac.nz",
            PasswordHash = "test-only-password-hash",
            Role = "Admin",
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };
        await connection.InsertAsync(admin);

        var apiUsers = new[]
        {
            new User { UserId = 10, DisplayName = "Alex", Email = "alex@campus.ac.nz", Role = "Student" },
            new User { UserId = 11, DisplayName = "Bailey", Email = "bailey@campus.ac.nz", Role = "Student" },
            new User { UserId = 10, DisplayName = "Alex duplicate", Email = "alex@campus.ac.nz", Role = "Student" }
        };
        var httpClient = CreateMockHttpClient(apiUsers, TimeSpan.FromMilliseconds(30));
        var authService = new AuthService(httpClient);
        authService.SetCurrentUserForTesting(admin);
        var viewModel = new AdminModerationViewModel(
            new ModerationService(database),
            httpClient,
            authService);

        try
        {
            await Task.WhenAll(viewModel.LoadAsync(), viewModel.LoadAsync());

            Assert.Equal(2, viewModel.Users.Count);
            Assert.Equal(2, viewModel.Users.Select(user => user.UserId).Distinct().Count());
        }
        finally
        {
            await connection.DeleteAsync(admin);
        }
    }

    private static Report CreateReport(int userId, string status) => new()
    {
        ReportedByUserId = userId,
        TargetType = Report.PostTargetType,
        TargetId = 1,
        Reason = $"{status} report filter test {Guid.NewGuid():N}",
        Status = status,
        CreatedDate = DateTime.UtcNow
    };

    private static void AssertFilter(
        AdminModerationViewModel viewModel,
        string status,
        int expectedReportId)
    {
        viewModel.SelectedReportStatus = status;

        Assert.Contains(viewModel.Reports, report => report.ReportId == expectedReportId);
        Assert.All(viewModel.Reports, report =>
            Assert.Equal(status, report.Status, ignoreCase: true));
    }

    private sealed class AdminApiHandler : HttpMessageHandler
    {
        private readonly IReadOnlyList<User> _users;
        private readonly TimeSpan _userResponseDelay;

        public AdminApiHandler(IReadOnlyList<User> users, TimeSpan userResponseDelay)
        {
            _users = users;
            _userResponseDelay = userResponseDelay;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath;
            if (path == "/api/users")
            {
                if (_userResponseDelay > TimeSpan.Zero)
                    await Task.Delay(_userResponseDelay, cancellationToken);

                return JsonResponse(_users);
            }

            return path switch
            {
                "/api/posts" => JsonResponse(Array.Empty<Post>()),
                "/api/comments" => JsonResponse(Array.Empty<Comment>()),
                "/api/categories" => JsonResponse(Array.Empty<Category>()),
                "/api/events" => JsonResponse(Array.Empty<CampusPulse.Models.Event>()),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound)
            };
        }

        private static HttpResponseMessage JsonResponse<T>(T value) => new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(value)
        };
    }
}
