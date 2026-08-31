using SQLite;

namespace CampusPulse.Models;

public class Comment
{
    [PrimaryKey, AutoIncrement]
    public int CommentId { get; set; }

    public int PostId { get; set; }

    public int UserId { get; set; }

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}