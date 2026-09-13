using System.ComponentModel.DataAnnotations;

namespace CampusPulse.API.Models;

public class EventRegistration
{
    [Key]
    public int RegistrationId { get; set; }

    public int EventId { get; set; }

    public int UserId { get; set; }

    public DateTime RegistrationDate { get; set; } = DateTime.UtcNow;
}