using SQLite;

namespace CampusPulse.Models;

public class Post
{
    [PrimaryKey, AutoIncrement]
    public int PostId { get; set; }

    public int UserId { get; set; }

    public int CategoryId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public bool IsPinned { get; set; } = false;
}