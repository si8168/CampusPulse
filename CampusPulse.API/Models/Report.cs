namespace CampusPulse.API.Models;

public class Report
{
    public const string PostTargetType = "Post";
    public const string CommentTargetType = "Comment";
    public const string UserTargetType = "User";
    public const string PendingStatus = "Pending";
    public const int MaximumReasonLength = 1000;

    public int ReportId { get; set; }

    public int ReportedByUserId { get; set; }

    public string TargetType { get; set; } = string.Empty;

    public int TargetId { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string Status { get; set; } = PendingStatus;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
