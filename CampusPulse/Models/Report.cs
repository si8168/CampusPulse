using SQLite;

namespace CampusPulse.Models;

public class Report
{
    public const string PostTargetType = "Post";
    public const string CommentTargetType = "Comment";
    public const string UserTargetType = "User";
    public const string PendingStatus = "Pending";
    public const int MaximumReasonLength = 1000;

    [PrimaryKey, AutoIncrement]
    public int ReportId { get; set; }

    public int ReportedByUserId { get; set; }

    public string TargetType { get; set; } = string.Empty; // e.g., "Post" or "Comment"

    public int TargetId { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string Status { get; set; } = PendingStatus; // e.g., "Pending", "Resolved", "Dismissed"

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
