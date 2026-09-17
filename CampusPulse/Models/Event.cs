using System.Text.Json.Serialization;
using SQLite;

namespace CampusPulse.Models;

public class Event
{
    [PrimaryKey, AutoIncrement]
    [JsonPropertyName("eventId")]
    public int EventId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("location")]
    public string Location { get; set; } = string.Empty;

    [JsonPropertyName("eventDate")]
    public DateTime EventDate { get; set; } = DateTime.UtcNow;

    [JsonPropertyName("createdByUserId")]
    public int CreatedByUserId { get; set; }

    [JsonPropertyName("createdDate")]
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}