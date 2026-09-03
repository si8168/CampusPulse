using SQLite;

namespace CampusPulse.Models;

public class Post
{
    [PrimaryKey, AutoIncrement]
    public int PostId { get; set; }

    public string? SeedKey { get; set; }

    public int UserId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public int CategoryId { get; set; }
    public string Category { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

    public bool IsHidden { get; set; }

    public int AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public bool IsFlagged { get; set; } = false;
}
