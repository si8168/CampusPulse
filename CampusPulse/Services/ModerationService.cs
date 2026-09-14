using System.Net;
using System.Net.Http.Json;
using CampusPulse.Models;
using CampusPulse.Shared.Contracts;

namespace CampusPulse.Services;

public class ModerationService
{
    private readonly HttpClient _httpClient;
    private readonly PostService _postService;

    public ModerationService(HttpClient httpClient, PostService postService)
    {
        _httpClient = httpClient;
        _postService = postService;
    }

    public async Task<(bool Success, string Message)> FlagPostAsync(int postId, string reason)
    {
        if (postId <= 0)
            return (false, "Post not found.");

        if (string.IsNullOrWhiteSpace(reason))
            return (false, "Enter a reason for flagging this post.");

        var response = await _httpClient.PutAsync($"api/reports/posts/{postId}/flag", null);
        return response.IsSuccessStatusCode
            ? (true, "Post flagged successfully.")
            : (false, await ReadErrorAsync(response, "The post could not be flagged."));
    }

    public async Task<PostReportContext?> GetPostReportContextAsync(int postId, int reportedByUserId)
    {
        if (postId <= 0 || reportedByUserId <= 0)
            return null;

        var post = await _postService.GetPostAsync(postId);
        if (post is null || post.IsHidden || post.UserId == reportedByUserId)
            return null;

        var displayNames = await _postService.GetAuthorDisplayNamesAsync(
            [post.UserId, reportedByUserId]);

        return new PostReportContext(
            post,
            GetDisplayName(displayNames, post.UserId, post.AuthorName),
            GetDisplayName(displayNames, reportedByUserId));
    }

    public Task<(bool Success, string Message)> SubmitPostReportAsync(
        int postId,
        int reportedByUserId,
        string reason) =>
        SubmitReportAsync(reportedByUserId, Report.PostTargetType, postId, reason, "post");

    public async Task<CommentReportContext?> GetCommentReportContextAsync(
        int commentId,
        int reportedByUserId,
        int postId = 0)
    {
        if (commentId <= 0 || reportedByUserId <= 0)
            return null;

        Comment? comment;
        Post? post;
        string? authorDisplayName = null;

        if (postId > 0)
        {
            post = await _postService.GetPostAsync(postId);
            if (post is null || post.IsHidden)
                return null;

            var commentDetails = (await _postService.GetCommentsAsync(postId))
                .FirstOrDefault(candidate =>
                    candidate.Comment.CommentId == commentId &&
                    candidate.Comment.PostId == postId);
            if (commentDetails is null)
                return null;

            comment = commentDetails.Comment;
            authorDisplayName = commentDetails.AuthorDisplayName;
        }
        else
        {
            comment = await _httpClient.GetFromJsonAsync<Comment>($"api/comments/{commentId}");
            if (comment is null)
                return null;

            post = await _postService.GetPostAsync(comment.PostId);
            if (post is null || post.IsHidden)
                return null;
        }

        if (comment.UserId == reportedByUserId)
            return null;

        var displayNames = await _postService.GetAuthorDisplayNamesAsync(
            [comment.UserId, reportedByUserId]);

        return new CommentReportContext(
            comment,
            post,
            string.IsNullOrWhiteSpace(authorDisplayName)
                ? GetDisplayName(displayNames, comment.UserId)
                : authorDisplayName,
            GetDisplayName(displayNames, reportedByUserId));
    }

    public Task<(bool Success, string Message)> SubmitCommentReportAsync(
        int commentId,
        int reportedByUserId,
        string reason,
        int postId = 0) =>
        SubmitReportAsync(reportedByUserId, Report.CommentTargetType, commentId, reason, "comment");

    public async Task<int> CreateReportAsync(
        int reportedByUserId,
        string targetType,
        int targetId,
        string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Report reason cannot be empty.", nameof(reason));

        if (!IsValidTargetType(targetType))
            throw new ArgumentException($"Invalid target type: {targetType}", nameof(targetType));

        var response = await SendCreateReportRequestAsync(
            reportedByUserId,
            targetType,
            targetId,
            reason.Trim());

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            var existingReport = (await GetReportsForContentAsync(targetType, targetId))
                .FirstOrDefault(report =>
                    report.ReportedByUserId == reportedByUserId &&
                    report.Status == Report.PendingStatus);
            if (existingReport is not null)
                return existingReport.ReportId;
        }

        response.EnsureSuccessStatusCode();
        var createdReport = await response.Content.ReadFromJsonAsync<Report>();
        return createdReport?.ReportId
            ?? throw new InvalidOperationException("The API returned an invalid report response.");
    }

    public async Task<List<Report>> GetReportsAsync(string? status = null)
    {
        var path = string.IsNullOrWhiteSpace(status)
            ? "api/reports"
            : $"api/reports?status={Uri.EscapeDataString(status)}";
        return await _httpClient.GetFromJsonAsync<List<Report>>(path) ?? [];
    }

    public Task<List<Report>> GetReportsByStatusAsync(string status) => GetReportsAsync(status);

    public async Task<List<Report>> GetReportsForContentAsync(string targetType, int targetId)
    {
        var path = $"api/reports?targetType={Uri.EscapeDataString(targetType)}&targetId={targetId}";
        return await _httpClient.GetFromJsonAsync<List<Report>>(path) ?? [];
    }

    public async Task<Report?> GetReportByIdAsync(int reportId)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<Report>($"api/reports/{reportId}");
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<bool> UpdateReportStatusAsync(int reportId, string newStatus)
    {
        if (!IsValidStatus(newStatus))
            throw new ArgumentException($"Invalid status: {newStatus}", nameof(newStatus));

        var response = await _httpClient.PutAsJsonAsync(
            $"api/reports/{reportId}/status",
            new UpdateReportStatusRequest { Status = newStatus });
        return response.IsSuccessStatusCode;
    }

    public Task<bool> ResolveReportAsync(int reportId) => UpdateReportStatusAsync(reportId, "Resolved");

    public Task<bool> DismissReportAsync(int reportId) => UpdateReportStatusAsync(reportId, "Dismissed");

    public async Task<bool> HideContentAsync(string targetType, int targetId)
    {
        if (!IsValidTargetType(targetType) || targetType == Report.UserTargetType || targetId <= 0)
            return false;

        var response = await _httpClient.PutAsync(
            $"api/reports/content/{Uri.EscapeDataString(targetType)}/{targetId}/hide",
            null);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> UnhideContentAsync(string targetType, int targetId)
    {
        if (targetType != Report.PostTargetType || targetId <= 0)
            return false;

        var response = await _httpClient.PutAsync(
            $"api/reports/content/{Uri.EscapeDataString(targetType)}/{targetId}/restore",
            null);
        return response.IsSuccessStatusCode;
    }

    public async Task<Dictionary<string, int>> GetReportCountsByStatusAsync()
    {
        var reports = await GetReportsAsync();
        return reports
            .GroupBy(report => report.Status)
            .ToDictionary(group => group.Key, group => group.Count());
    }

    public async Task<int> GetPendingReportCountAsync() =>
        (await GetReportsAsync(Report.PendingStatus)).Count;

    public async Task<int> GetResolvedReportCountAsync() =>
        (await GetReportsAsync("Resolved")).Count;

    public async Task<Dictionary<string, int>> GetReportsByContentTypeAsync()
    {
        var reports = await GetReportsAsync();
        return reports
            .GroupBy(report => report.TargetType)
            .ToDictionary(group => group.Key, group => group.Count());
    }

    public async Task<List<KeyValuePair<string, int>>> GetTopReportReasonsAsync(int topCount = 5)
    {
        var reports = await GetReportsAsync();
        return reports
            .GroupBy(report => report.Reason)
            .OrderByDescending(group => group.Count())
            .Take(topCount)
            .Select(group => new KeyValuePair<string, int>(group.Key, group.Count()))
            .ToList();
    }

    public async Task<List<Report>> GetReportsInDateRangeAsync(DateTime startDate, DateTime endDate)
    {
        var path = $"api/reports?startDate={Uri.EscapeDataString(startDate.ToString("O"))}" +
                   $"&endDate={Uri.EscapeDataString(endDate.ToString("O"))}";
        return await _httpClient.GetFromJsonAsync<List<Report>>(path) ?? [];
    }

    public async Task<List<KeyValuePair<int, int>>> GetMostReportedUsersAsync(int topCount = 10)
    {
        var reports = await GetReportsAsync();
        return reports
            .GroupBy(report => report.ReportedByUserId)
            .OrderByDescending(group => group.Count())
            .Take(topCount)
            .Select(group => new KeyValuePair<int, int>(group.Key, group.Count()))
            .ToList();
    }

    public async Task<ModerationDashboardMetrics> GetDashboardMetricsAsync()
    {
        var allReports = await GetReportsAsync();
        var countsByStatus = allReports
            .GroupBy(report => report.Status)
            .ToDictionary(group => group.Key, group => group.Count());

        return new ModerationDashboardMetrics
        {
            TotalReports = allReports.Count,
            PendingReports = countsByStatus.GetValueOrDefault(Report.PendingStatus),
            ResolvedReports = countsByStatus.GetValueOrDefault("Resolved"),
            DismissedReports = countsByStatus.GetValueOrDefault("Dismissed"),
            ReportsByStatus = countsByStatus,
            ReportsByContentType = allReports
                .GroupBy(report => report.TargetType)
                .ToDictionary(group => group.Key, group => group.Count()),
            TopReportReasons = allReports
                .GroupBy(report => report.Reason)
                .OrderByDescending(group => group.Count())
                .Take(5)
                .Select(group => new KeyValuePair<string, int>(group.Key, group.Count()))
                .ToList(),
            RecentReports = allReports.Take(10).ToList()
        };
    }

    private async Task<(bool Success, string Message)> SubmitReportAsync(
        int reportedByUserId,
        string targetType,
        int targetId,
        string reason,
        string targetDescription)
    {
        var trimmedReason = (reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
            return (false, $"Enter a reason for reporting this {targetDescription}.");

        if (trimmedReason.Length > Report.MaximumReasonLength)
            return (false, $"The reason must be {Report.MaximumReasonLength} characters or fewer.");

        var response = await SendCreateReportRequestAsync(
            reportedByUserId,
            targetType,
            targetId,
            trimmedReason);

        return response.IsSuccessStatusCode
            ? (true, "Your report has been submitted for review.")
            : (false, await ReadErrorAsync(response, "The report could not be submitted. Please try again."));
    }

    private Task<HttpResponseMessage> SendCreateReportRequestAsync(
        int reportedByUserId,
        string targetType,
        int targetId,
        string reason) =>
        _httpClient.PostAsJsonAsync("api/reports", new CreateReportRequest
        {
            ReportedByUserId = reportedByUserId,
            TargetType = targetType,
            TargetId = targetId,
            Reason = reason
        });

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, string fallback)
    {
        var message = (await response.Content.ReadAsStringAsync()).Trim().Trim('"');
        return string.IsNullOrWhiteSpace(message) ? fallback : message;
    }

    private static string GetDisplayName(
        IReadOnlyDictionary<int, string> displayNames,
        int userId,
        string? fallback = null)
    {
        if (displayNames.TryGetValue(userId, out var displayName) && !string.IsNullOrWhiteSpace(displayName))
            return displayName;

        return string.IsNullOrWhiteSpace(fallback) ? "Unknown user" : fallback;
    }

    private static bool IsValidTargetType(string targetType) => targetType is
        Report.PostTargetType or Report.CommentTargetType or Report.UserTargetType;

    private static bool IsValidStatus(string status) => status is
        Report.PendingStatus or "Resolved" or "Dismissed";
}

public record PostReportContext(
    Post Post,
    string AuthorDisplayName,
    string ReporterDisplayName);

public record CommentReportContext(
    Comment Comment,
    Post Post,
    string AuthorDisplayName,
    string ReporterDisplayName);

public class ModerationDashboardMetrics
{
    public int TotalReports { get; set; }
    public int PendingReports { get; set; }
    public int ResolvedReports { get; set; }
    public int DismissedReports { get; set; }
    public Dictionary<string, int> ReportsByStatus { get; set; } = new();
    public Dictionary<string, int> ReportsByContentType { get; set; } = new();
    public List<KeyValuePair<string, int>> TopReportReasons { get; set; } = new();
    public List<Report> RecentReports { get; set; } = new();
}
