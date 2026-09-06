using SQLite;

namespace CampusPulse.Models;

public class Reaction
{
    public const string LikeType = "Like";

    [PrimaryKey, AutoIncrement]
    public int ReactionId { get; set; }

    public int PostId { get; set; }

    public int UserId { get; set; }

    public string ReactionType { get; set; } = LikeType;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
