using SQLite;

namespace CampusPulse.Models;

public class User
{
    [PrimaryKey, AutoIncrement]
    public int UserId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = "Student";

    public bool IsActive { get; set; } = true;

    public bool IsRestricted { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
