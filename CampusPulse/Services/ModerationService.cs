using CampusPulse.Models;
using SQLite;

namespace CampusPulse.Services;

public class ModerationService
{
    private readonly AppDatabase _appDatabase;
    private readonly PostService? _postService;

    public ModerationService(AppDatabase appDatabase)
    {
        _appDatabase = appDatabase;
    }

    public ModerationService(AppDatabase appDatabase, PostService postService)
    {
        _appDatabase = appDatabase;
        _postService = postService;
    }

    private Task<SQLiteAsyncConnection> GetDatabaseAsync() => _appDatabase.GetConnectionAsync();

    public async Task<(bool Success, string Message)> FlagPostAsync(int postId, string reason)
    {
        if (postId <= 0)
            return (false, "Post not found.");

        if (string.IsNullOrWhiteSpace(reason))
            return (false, "Enter a reason for flagging this post.");

        var connection = await GetDatabaseAsync();
        var post = await connection.FindAsync<Post>(postId);
        if (post is null)
            return (false, "Post not found.");

        post.IsFlagged = true;
        return await connection.UpdateAsync(post) == 1
            ? (true, "Post flagged successfully.")
            : (false, "The post could not be flagged.");
    }

    public async Task<PostReportContext?> GetPostReportContextAsync(int postId, int reportedByUserId)
    {
        if (postId <= 0 || reportedByUserId <= 0)
            return null;

        var connection = await GetDatabaseAsync();
        var post = await connection.Table<Post>()
            .FirstOrDefaultAsync(candidate => candidate.PostId == postId && !candidate.IsHidden);

        if (post is null || post.UserId == reportedByUserId)
            return null;

        var reporter = await connection.Table<User>()
            .FirstOrDefaultAsync(user => user.UserId == reportedByUserId && user.IsActive);

        if (reporter is null)
            return null;

        var author = await connection.FindAsync<User>(post.UserId);

        return new PostReportContext(
            post,
            author?.DisplayName ?? "Unknown user",
            reporter.DisplayName);
    }

    public async Task<(bool Success, string Message)> SubmitPostReportAsync(int postId, int reportedByUserId, string reason)
    {
        var trimmedReason = (reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
            return (false, "Enter a reason for reporting this post.");

        if (trimmedReason.Length > Report.MaximumReasonLength)
            return (false, $"The reason must be {Report.MaximumReasonLength} characters or fewer.");

        var context = await GetPostReportContextAsync(postId, reportedByUserId);
        if (context is null)
            return (false, "This post is no longer available to report.");

        var connection = await GetDatabaseAsync();
        var existingReport = await connection.Table<Report>()
            .FirstOrDefaultAsync(report =>
                report.ReportedByUserId == reportedByUserId &&
                report.TargetType == Report.PostTargetType &&
                report.TargetId == postId &&
                report.Status == Report.PendingStatus);

        if (existingReport is not null)
            return (false, "You have already submitted a report for this post.");

        var report = new Report
        {
            ReportedByUserId = reportedByUserId,
            TargetType = Report.PostTargetType,
            TargetId = postId,
            Reason = trimmedReason,
            Status = Report.PendingStatus,
            CreatedDate = DateTime.UtcNow
        };

        var wasInserted = await connection.InsertAsync(report) == 1;
        return wasInserted
            ? (true, "Your report has been submitted for review.")
            : (false, "The report could not be submitted. Please try again.");
    }

    public async Task<CommentReportContext?> GetCommentReportContextAsync(
        int commentId,
        int reportedByUserId,
        int postId = 0)
    {
        if (commentId <= 0 || reportedByUserId <= 0)
            return null;

        if (_postService is not null && postId > 0)
            return await GetApiCommentReportContextAsync(commentId, reportedByUserId, postId);

        var connection = await GetDatabaseAsync();
        var comment = await connection.FindAsync<Comment>(commentId);
        if (comment is null || comment.UserId == reportedByUserId)
            return null;

        var post = await connection.Table<Post>()
            .FirstOrDefaultAsync(candidate => candidate.PostId == comment.PostId && !candidate.IsHidden);
        if (post is null)
            return null;

        var reporter = await connection.Table<User>()
            .FirstOrDefaultAsync(user => user.UserId == reportedByUserId && user.IsActive);
        if (reporter is null)
            return null;

        var author = await connection.FindAsync<User>(comment.UserId);

        return new CommentReportContext(
            comment,
            post,
            author?.DisplayName ?? "Unknown user",
            reporter.DisplayName);
    }

    public async Task<(bool Success, string Message)> SubmitCommentReportAsync(
        int commentId,
        int reportedByUserId,
        string reason,
        int postId = 0)
    {
        var trimmedReason = (reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
            return (false, "Enter a reason for reporting this comment.");

        if (trimmedReason.Length > Report.MaximumReasonLength)
            return (false, $"The reason must be {Report.MaximumReasonLength} characters or fewer.");

        var context = await GetCommentReportContextAsync(commentId, reportedByUserId, postId);
        if (context is null)
            return (false, "This comment is no longer available to report or belongs to your account.");

        var connection = await GetDatabaseAsync();
        var existingReport = await connection.Table<Report>()
            .FirstOrDefaultAsync(report =>
                report.ReportedByUserId == reportedByUserId &&
                report.TargetType == Report.CommentTargetType &&
                report.TargetId == commentId &&
                report.Status == Report.PendingStatus);

        if (existingReport is not null)
            return (false, "You have already submitted a report for this comment.");

        var report = new Report
        {
            ReportedByUserId = reportedByUserId,
            TargetType = Report.CommentTargetType,
            TargetId = commentId,
            Reason = trimmedReason,
            Status = Report.PendingStatus,
            CreatedDate = DateTime.UtcNow
        };

        var wasInserted = await connection.InsertAsync(report) == 1;
        return wasInserted
            ? (true, "Your report has been submitted for review.")
            : (false, "The report could not be submitted. Please try again.");
    }

    private async Task<CommentReportContext?> GetApiCommentReportContextAsync(
        int commentId,
        int reportedByUserId,
        int postId)
    {
        var post = await _postService!.GetPostAsync(postId);
        if (post is null || post.IsHidden)
            return null;

        var comments = await _postService.GetCommentsAsync(postId);
        var commentDetails = comments.FirstOrDefault(candidate =>
            candidate.Comment.CommentId == commentId &&
            candidate.Comment.PostId == postId);

        if (commentDetails is null || commentDetails.Comment.UserId == reportedByUserId)
            return null;

        var reporterNames = await _postService.GetAuthorDisplayNamesAsync([reportedByUserId]);
        var reporterDisplayName = reporterNames.GetValueOrDefault(reportedByUserId, "Unknown user");

        return new CommentReportContext(
            commentDetails.Comment,
            post,
            commentDetails.AuthorDisplayName,
            reporterDisplayName);
    }

    public async Task<int> CreateReportAsync(int reportedByUserId, string targetType, int targetId, string reason)
    {
        var database = await GetDatabaseAsync();
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Report reason cannot be empty.", nameof(reason));

        if (!IsValidTargetType(targetType))
            throw new ArgumentException($"Invalid target type: {targetType}", nameof(targetType));

        var existingReport = await database.Table<Report>()
            .FirstOrDefaultAsync(r =>
                r.ReportedByUserId == reportedByUserId &&
                r.TargetType == targetType &&
                r.TargetId == targetId &&
                r.Status == "Pending");

        if (existingReport != null)
            return existingReport.ReportId;

        var report = new Report
        {
            ReportedByUserId = reportedByUserId,
            TargetType = targetType,
            TargetId = targetId,
            Reason = reason,
            Status = "Pending",
            CreatedDate = DateTime.UtcNow
        };

        await database.InsertAsync(report);
        return report.ReportId;
    }

    public async Task<List<Report>> GetReportsAsync(string? status = null)
    {
        var database = await GetDatabaseAsync();
        var query = database.Table<Report>();

        if (!string.IsNullOrEmpty(status))
            query = query.Where(r => r.Status == status);

        return await query
            .OrderByDescending(r => r.CreatedDate)
            .ToListAsync();
    }

    public async Task<List<Report>> GetReportsByStatusAsync(string status)
    {
        var database = await GetDatabaseAsync();
        return await database.Table<Report>()
            .Where(r => r.Status == status)
            .OrderByDescending(r => r.CreatedDate)
            .ToListAsync();
    }

    public async Task<List<Report>> GetReportsForContentAsync(string targetType, int targetId)
    {
        var database = await GetDatabaseAsync();
        return await database.Table<Report>()
            .Where(r => r.TargetType == targetType && r.TargetId == targetId)
            .OrderByDescending(r => r.CreatedDate)
            .ToListAsync();
    }

    public async Task<Report?> GetReportByIdAsync(int reportId)
    {
        var database = await GetDatabaseAsync();
        return await database.Table<Report>()
            .FirstOrDefaultAsync(r => r.ReportId == reportId);
    }

    public async Task<bool> UpdateReportStatusAsync(int reportId, string newStatus)
    {
        if (!IsValidStatus(newStatus))
            throw new ArgumentException($"Invalid status: {newStatus}", nameof(newStatus));

        var report = await GetReportByIdAsync(reportId);
        if (report == null)
            return false;

        report.Status = newStatus;
        var database = await GetDatabaseAsync();
        await database.UpdateAsync(report);
        return true;
    }

    public async Task<bool> ResolveReportAsync(int reportId)
    {
        return await UpdateReportStatusAsync(reportId, "Resolved");
    }

    public async Task<bool> DismissReportAsync(int reportId)
    {
        return await UpdateReportStatusAsync(reportId, "Dismissed");
    }

    public async Task<bool> HideContentAsync(string targetType, int targetId)
    {
        var database = await GetDatabaseAsync();
        if (targetType == "Post")
        {
            var post = await database.Table<Post>()
                .FirstOrDefaultAsync(p => p.PostId == targetId);

            if (post == null)
                return false;

            post.IsHidden = true;
            await database.UpdateAsync(post);

            var reports = await GetReportsForContentAsync("Post", targetId);
            foreach (var report in reports.Where(r => r.Status == "Pending"))
            {
                await ResolveReportAsync(report.ReportId);
            }

            return true;
        }

        if (targetType == "Comment")
        {
            var comment = await database.Table<Comment>()
                .FirstOrDefaultAsync(c => c.CommentId == targetId);
            if (comment == null) return false;

            await database.DeleteAsync(comment);
            foreach (var report in (await GetReportsForContentAsync("Comment", targetId)).Where(r => r.Status == "Pending"))
                await ResolveReportAsync(report.ReportId);
            return true;
        }

        return false;
    }

    public async Task<bool> UnhideContentAsync(string targetType, int targetId)
    {
        var database = await GetDatabaseAsync();
        if (targetType == "Post")
        {
            var post = await database.Table<Post>()
                .FirstOrDefaultAsync(p => p.PostId == targetId);

            if (post == null)
                return false;

            post.IsHidden = false;
            await database.UpdateAsync(post);
            return true;
        }

        return false;
    }

    public async Task<Dictionary<string, int>> GetReportCountsByStatusAsync()
    {
        var reports = await GetReportsAsync();
        return reports
            .GroupBy(r => r.Status)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<int> GetPendingReportCountAsync()
    {
        var database = await GetDatabaseAsync();
        return await database.Table<Report>()
            .CountAsync(r => r.Status == "Pending");
    }

    public async Task<int> GetResolvedReportCountAsync()
    {
        var database = await GetDatabaseAsync();
        return await database.Table<Report>()
            .CountAsync(r => r.Status == "Resolved");
    }

    public async Task<Dictionary<string, int>> GetReportsByContentTypeAsync()
    {
        var reports = await GetReportsAsync();
        return reports
            .GroupBy(r => r.TargetType)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<List<KeyValuePair<string, int>>> GetTopReportReasonsAsync(int topCount = 5)
    {
        var reports = await GetReportsAsync();
        return reports
            .GroupBy(r => r.Reason)
            .OrderByDescending(g => g.Count())
            .Take(topCount)
            .Select(g => new KeyValuePair<string, int>(g.Key, g.Count()))
            .ToList();
    }

    public async Task<List<Report>> GetReportsInDateRangeAsync(DateTime startDate, DateTime endDate)
    {
        var database = await GetDatabaseAsync();
        return await database.Table<Report>()
            .Where(r => r.CreatedDate >= startDate && r.CreatedDate <= endDate)
            .OrderByDescending(r => r.CreatedDate)
            .ToListAsync();
    }

    public async Task<List<KeyValuePair<int, int>>> GetMostReportedUsersAsync(int topCount = 10)
    {
        var reports = await GetReportsAsync();
        return reports
            .GroupBy(r => r.ReportedByUserId)
            .OrderByDescending(g => g.Count())
            .Take(topCount)
            .Select(g => new KeyValuePair<int, int>(g.Key, g.Count()))
            .ToList();
    }

    public async Task<ModerationDashboardMetrics> GetDashboardMetricsAsync()
    {
        var allReports = await GetReportsAsync();
        var pendingCount = await GetPendingReportCountAsync();
        var resolvedCount = await GetResolvedReportCountAsync();
        var countsByStatus = await GetReportCountsByStatusAsync();
        var countsByType = await GetReportsByContentTypeAsync();
        var topReasons = await GetTopReportReasonsAsync(5);

        return new ModerationDashboardMetrics
        {
            TotalReports = allReports.Count,
            PendingReports = pendingCount,
            ResolvedReports = resolvedCount,
            DismissedReports = countsByStatus.TryGetValue("Dismissed", out var dismissed) ? dismissed : 0,
            ReportsByStatus = countsByStatus,
            ReportsByContentType = countsByType,
            TopReportReasons = topReasons,
            RecentReports = allReports.Take(10).ToList()
        };
    }

    private static bool IsValidTargetType(string targetType)
    {
        return targetType switch
        {
            "Post" or "Comment" or "User" => true,
            _ => false
        };
    }

    private static bool IsValidStatus(string status)
    {
        return status switch
        {
            "Pending" or "Resolved" or "Dismissed" => true,
            _ => false
        };
    }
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
