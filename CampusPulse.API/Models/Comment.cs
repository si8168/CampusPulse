namespace CampusPulse.API.Models;

public class Comment
{
    public const int MaximumContentLength = 500;
    public const int StudentLimitPerPost = 5;

    public int CommentId { get; set; }

    public int PostId { get; set; }

    public int UserId { get; set; }

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}