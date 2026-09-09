using SQLite;

namespace CampusPulse.Models;

[Table("UserInterests")]
public class UserInterest
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed(Name = "UX_User_Category", Order = 1, Unique = true)]
    public int UserId { get; set; }

    [Indexed(Name = "UX_User_Category", Order = 2, Unique = true)]
    public int CategoryId { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}