using SQLite;

namespace CampusPulse.Models;

public class Report
{
    [PrimaryKey, AutoIncrement]
    public int ReportId { get; set; }

    public int ReportedByUserId { get; set; }

    public string TargetType { get; set; } = string.Empty; // e.g., "Post" or "Comment"

    public int TargetId { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string Status { get; set; } = "Pending"; // e.g., "Pending", "Resolved", "Dismissed"

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}