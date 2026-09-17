using CampusPulse.API.Models;
using CampusPulse.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly CampusPulseDbContext _db;

    public ReportsController(CampusPulseDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<Report>>> GetReports(
        [FromQuery] string? status = null,
        [FromQuery] string? targetType = null,
        [FromQuery] int? targetId = null,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null)
    {
        var query = _db.Reports.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = NormalizeStatus(status);
            if (normalizedStatus is null)
                return BadRequest("Invalid report status.");

            query = query.Where(report => report.Status == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(targetType))
        {
            var normalizedTargetType = NormalizeTargetType(targetType);
            if (normalizedTargetType is null || targetId is null or <= 0)
                return BadRequest("A valid report target is required.");

            query = query.Where(report =>
                report.TargetType == normalizedTargetType && report.TargetId == targetId.Value);
        }

        if (startDate.HasValue)
            query = query.Where(report => report.CreatedDate >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(report => report.CreatedDate <= endDate.Value);

        return await query
            .OrderByDescending(report => report.CreatedDate)
            .ToListAsync();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Report>> GetReport(int id)
    {
        var report = await _db.Reports.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.ReportId == id);
        return report is null ? NotFound() : Ok(report);
    }

    [HttpPost]
    public async Task<ActionResult<Report>> CreateReport([FromBody] CreateReportRequest request)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        var targetType = NormalizeTargetType(request.TargetType);

        if (request.ReportedByUserId <= 0 || request.TargetId <= 0 || targetType is null)
            return BadRequest("A valid reporter and report target are required.");

        if (string.IsNullOrWhiteSpace(reason))
            return BadRequest("A report reason is required.");

        if (reason.Length > Report.MaximumReasonLength)
            return BadRequest($"The reason must be {Report.MaximumReasonLength} characters or fewer.");

        var reporterExists = await _db.Users.AnyAsync(user =>
            user.UserId == request.ReportedByUserId && user.IsActive);
        if (!reporterExists)
            return BadRequest("The reporting account is not available.");

        var targetValidationError = await ValidateTargetAsync(
            targetType,
            request.TargetId,
            request.ReportedByUserId);
        if (targetValidationError is not null)
            return BadRequest(targetValidationError);

        var existingReport = await _db.Reports.AsNoTracking().FirstOrDefaultAsync(report =>
            report.ReportedByUserId == request.ReportedByUserId &&
            report.TargetType == targetType &&
            report.TargetId == request.TargetId &&
            report.Status == Report.PendingStatus);

        if (existingReport is not null)
            return Conflict("You have already submitted a pending report for this item.");

        var report = new Report
        {
            ReportedByUserId = request.ReportedByUserId,
            TargetType = targetType,
            TargetId = request.TargetId,
            Reason = reason,
            Status = Report.PendingStatus,
            CreatedDate = DateTime.UtcNow
        };

        _db.Reports.Add(report);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetReport), new { id = report.ReportId }, report);
    }

    [HttpPut("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateReportStatusRequest request)
    {
        var status = NormalizeStatus(request.Status);
        if (status is null)
            return BadRequest("Invalid report status.");

        var report = await _db.Reports.FindAsync(id);
        if (report is null)
            return NotFound();

        report.Status = status;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("content/{targetType}/{targetId:int}/hide")]
    public async Task<IActionResult> HideContent(string targetType, int targetId)
    {
        var normalizedTargetType = NormalizeTargetType(targetType);
        if (normalizedTargetType == Report.PostTargetType)
        {
            var post = await _db.Posts.FindAsync(targetId);
            if (post is null)
                return NotFound();

            post.IsHidden = true;
        }
        else if (normalizedTargetType == Report.CommentTargetType)
        {
            var comment = await _db.Comments.FindAsync(targetId);
            if (comment is null)
                return NotFound();

            _db.Comments.Remove(comment);
        }
        else
        {
            return BadRequest("Only post and comment content can be removed.");
        }

        var pendingReports = await _db.Reports.Where(report =>
            report.TargetType == normalizedTargetType &&
            report.TargetId == targetId &&
            report.Status == Report.PendingStatus)
            .ToListAsync();

        foreach (var report in pendingReports)
            report.Status = "Resolved";

        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("content/{targetType}/{targetId:int}/restore")]
    public async Task<IActionResult> RestoreContent(string targetType, int targetId)
    {
        if (NormalizeTargetType(targetType) != Report.PostTargetType)
            return BadRequest("Only posts can be restored.");

        var post = await _db.Posts.FindAsync(targetId);
        if (post is null)
            return NotFound();

        post.IsHidden = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("posts/{postId:int}/flag")]
    public async Task<IActionResult> FlagPost(int postId)
    {
        var post = await _db.Posts.FindAsync(postId);
        if (post is null)
            return NotFound();

        post.IsFlagged = true;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<string?> ValidateTargetAsync(string targetType, int targetId, int reporterUserId)
    {
        if (targetType == Report.PostTargetType)
        {
            var post = await _db.Posts.AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.PostId == targetId && !candidate.IsHidden);
            if (post is null)
                return "This post is no longer available to report.";

            return post.UserId == reporterUserId ? "You cannot report your own post." : null;
        }

        if (targetType == Report.CommentTargetType)
        {
            var comment = await _db.Comments.AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.CommentId == targetId);
            if (comment is null)
                return "This comment is no longer available to report.";

            var postIsAvailable = await _db.Posts.AnyAsync(post =>
                post.PostId == comment.PostId && !post.IsHidden);
            if (!postIsAvailable)
                return "The post containing this comment is no longer available.";

            return comment.UserId == reporterUserId ? "You cannot report your own comment." : null;
        }

        var targetUserExists = await _db.Users.AnyAsync(user => user.UserId == targetId);
        if (!targetUserExists)
            return "This user is no longer available to report.";

        return targetId == reporterUserId ? "You cannot report your own account." : null;
    }

    private static string? NormalizeTargetType(string? targetType) => targetType?.Trim().ToLowerInvariant() switch
    {
        "post" => Report.PostTargetType,
        "comment" => Report.CommentTargetType,
        "user" => Report.UserTargetType,
        _ => null
    };

    private static string? NormalizeStatus(string? status) => status?.Trim().ToLowerInvariant() switch
    {
        "pending" => Report.PendingStatus,
        "resolved" => "Resolved",
        "dismissed" => "Dismissed",
        _ => null
    };
}
