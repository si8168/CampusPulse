namespace CampusPulse.API.Models;

public class UserInterest
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int CategoryId { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}