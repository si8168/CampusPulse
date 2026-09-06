using CampusPulse.Models;

namespace CampusPulse.Services;

public class ModerationService
{
    private readonly AppDatabase _database;

    public ModerationService(AppDatabase database)
    {
        _database = database;
    }

    public async Task<(bool Success, string Message)> FlagPostAsync(int postId, string reason)
    {
        if (postId <= 0)
            return (false, "Post not found.");

        if (string.IsNullOrWhiteSpace(reason))
            return (false, "Enter a reason for flagging this post.");

        var connection = await _database.GetConnectionAsync();
        var post = await connection.FindAsync<Post>(postId);
        if (post is null)
            return (false, "Post not found.");

        post.IsFlagged = true;
        return await connection.UpdateAsync(post) == 1
            ? (true, "Post flagged successfully.")
            : (false, "The post could not be flagged.");
    }

    public async Task<PostReportContext?> GetPostReportContextAsync(
        int postId,
        int reportedByUserId)
    {
        if (postId <= 0 || reportedByUserId <= 0)
            return null;

        var connection = await _database.GetConnectionAsync();
        var post = await connection.Table<Post>()
            .FirstOrDefaultAsync(candidate =>
                candidate.PostId == postId && candidate.IsHidden == false);

        if (post is null || post.UserId == reportedByUserId)
            return null;

        var reporter = await connection.Table<User>()
            .FirstOrDefaultAsync(user =>
                user.UserId == reportedByUserId && user.IsActive);

        if (reporter is null)
            return null;

        var author = await connection.FindAsync<User>(post.UserId);

        return new PostReportContext(
            post,
            author?.DisplayName ?? "Unknown user",
            reporter.DisplayName);
    }

    public async Task<(bool Success, string Message)> SubmitPostReportAsync(
        int postId,
        int reportedByUserId,
        string reason)
    {
        var trimmedReason = (reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
            return (false, "Enter a reason for reporting this post.");

        if (trimmedReason.Length > Report.MaximumReasonLength)
            return (false, $"The reason must be {Report.MaximumReasonLength} characters or fewer.");

        var context = await GetPostReportContextAsync(postId, reportedByUserId);
        if (context is null)
            return (false, "This post is no longer available to report.");

        var connection = await _database.GetConnectionAsync();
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
        int reportedByUserId)
    {
        if (commentId <= 0 || reportedByUserId <= 0)
            return null;

        var connection = await _database.GetConnectionAsync();
        var comment = await connection.FindAsync<Comment>(commentId);
        if (comment is null || comment.UserId == reportedByUserId)
            return null;

        var post = await connection.Table<Post>()
            .FirstOrDefaultAsync(candidate =>
                candidate.PostId == comment.PostId && candidate.IsHidden == false);
        if (post is null)
            return null;

        var reporter = await connection.Table<User>()
            .FirstOrDefaultAsync(user =>
                user.UserId == reportedByUserId && user.IsActive);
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
        string reason)
    {
        var trimmedReason = (reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
            return (false, "Enter a reason for reporting this comment.");

        if (trimmedReason.Length > Report.MaximumReasonLength)
            return (false, $"The reason must be {Report.MaximumReasonLength} characters or fewer.");

        var context = await GetCommentReportContextAsync(commentId, reportedByUserId);
        if (context is null)
            return (false, "This comment is no longer available to report or belongs to your account.");

        var connection = await _database.GetConnectionAsync();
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
