using SQLite;

namespace CampusPulse.Models;

public class Reaction
{
    [PrimaryKey, AutoIncrement]
    public int ReactionId { get; set; }

    public int PostId { get; set; }

    public int UserId { get; set; }

    public string ReactionType { get; set; } = "Like"; // e.g. "Like", "Heart", "Insightful"

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}