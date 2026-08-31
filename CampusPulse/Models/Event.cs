using SQLite;

namespace CampusPulse.Models;

public class Event
{
    [PrimaryKey, AutoIncrement]
    public int EventId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public DateTime EventDate { get; set; } = DateTime.UtcNow;

    public int CreatedByUserId { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}