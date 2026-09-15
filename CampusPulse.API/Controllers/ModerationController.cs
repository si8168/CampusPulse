using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CampusPulse.API;
using CampusPulse.API.Models; // Added to ensure the Report model is found

namespace CampusPulse.API.Controllers;

// ADDED: The DTO to bypass strict model validation from the frontend
public class ReportSubmissionDto
{
    public int ReportedByUserId { get; set; }
    public string TargetType { get; set; } = string.Empty;
    public int TargetId { get; set; }
    public string Reason { get; set; } = string.Empty;
}

[ApiController]
[Route("api/[controller]")]
public class ModerationController : ControllerBase
{
    private readonly CampusPulseDbContext _context;

    public ModerationController(CampusPulseDbContext context)
    {
        _context = context;
    }

    // GET: api/moderation/reports
    [HttpGet("reports")]
    public async Task<IActionResult> GetReports()
    {
        var reports = await _context.Reports.OrderByDescending(r => r.CreatedDate).ToListAsync();
        return Ok(reports);
    }

    // ADDED: The POST endpoint to receive new reports from students
    [HttpPost("reports")]
    public async Task<IActionResult> SubmitReport([FromBody] ReportSubmissionDto dto)
    {
        if (dto == null) return BadRequest("Report data is missing.");

        // Map the simplified DTO back into the actual database model
        var report = new Report
        {
            ReportedByUserId = dto.ReportedByUserId,
            TargetType = dto.TargetType,
            TargetId = dto.TargetId,
            Reason = dto.Reason,
            Status = "Pending",
            CreatedDate = DateTime.UtcNow
        };

        _context.Reports.Add(report);
        await _context.SaveChangesAsync();

        return Ok(report);
    }

    // PUT: api/moderation/reports/5/resolve
    [HttpPut("reports/{id}/resolve")]
    public async Task<IActionResult> ResolveReport(int id)
    {
        var report = await _context.Reports.FindAsync(id);
        if (report == null) return NotFound();

        report.Status = "Resolved";
        await _context.SaveChangesAsync();
        return Ok();
    }

    // PUT: api/moderation/reports/5/dismiss
    [HttpPut("reports/{id}/dismiss")]
    public async Task<IActionResult> DismissReport(int id)
    {
        var report = await _context.Reports.FindAsync(id);
        if (report == null) return NotFound();

        report.Status = "Dismissed";
        await _context.SaveChangesAsync();
        return Ok();
    }

    // DELETE: api/moderation/content/Post/5
    [HttpDelete("content/{targetType}/{targetId}")]
    public async Task<IActionResult> RemoveContent(string targetType, int targetId)
    {
        if (targetType == "Post")
        {
            var post = await _context.Posts.FindAsync(targetId);
            if (post != null) post.IsHidden = true;
        }
        else if (targetType == "Comment")
        {
            var comment = await _context.Comments.FindAsync(targetId);
            if (comment != null) _context.Comments.Remove(comment);
        }

        // Auto-resolve any pending reports for this removed content
        var reports = await _context.Reports
            .Where(r => r.TargetType == targetType && r.TargetId == targetId && r.Status == "Pending")
            .ToListAsync();

        foreach (var report in reports)
        {
            report.Status = "Resolved";
        }

        await _context.SaveChangesAsync();
        return Ok();
    }
}