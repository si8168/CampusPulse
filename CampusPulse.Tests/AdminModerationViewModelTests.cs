using System.Net;
using CampusPulse.Models;
using CampusPulse.Services;
using CampusPulse.ViewModels;
using Moq;
using Moq.Protected;
using Xunit;

namespace CampusPulse.Tests;

public class AdminModerationViewModelTests
{
    private HttpClient CreateMockHttpClient()
    {
        var handlerMock = new Mock<HttpMessageHandler>(MockBehavior.Strict);

        handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));

        return new HttpClient(handlerMock.Object)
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
                new HttpClient { BaseAddress = new Uri("http://localhost/") },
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
}