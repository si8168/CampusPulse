using SQLite;

namespace CampusPulse.Models;

public class EventRegistration
{
    [PrimaryKey, AutoIncrement]
    public int RegistrationId { get; set; }

    public int EventId { get; set; }

    public int UserId { get; set; }

    public DateTime RegistrationDate { get; set; } = DateTime.UtcNow;
}