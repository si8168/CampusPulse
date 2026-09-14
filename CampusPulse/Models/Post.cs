using System.Text.Json.Serialization;
using SQLite;

namespace CampusPulse.Models;

public class Post
{
    public Post()
    {
        var now = DateTime.UtcNow;
        CreatedDate = now;
        UpdatedDate = now;
    }

    [PrimaryKey, AutoIncrement]
    [JsonPropertyName("postId")]
    public int PostId { get; set; }

    [JsonPropertyName("seedKey")]
    public string? SeedKey { get; set; }

    [JsonPropertyName("userId")]
    public int UserId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;

    [JsonPropertyName("categoryId")]
    public int CategoryId { get; set; }

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("createdDate")]
    public DateTime CreatedDate { get; set; }

    [JsonPropertyName("updatedDate")]
    public DateTime UpdatedDate { get; set; }

    [JsonPropertyName("isHidden")]
    public bool IsHidden { get; set; }

    [JsonPropertyName("authorId")]
    public int AuthorId { get; set; }

    [JsonPropertyName("authorName")]
    public string AuthorName { get; set; } = string.Empty;

    [JsonPropertyName("isFlagged")]
    public bool IsFlagged { get; set; } = false;
}