namespace CampusPulse.Models;
using SQLite;

public class Post : ContentPage
{
	[Table("Posts")]
	public class Posts
	{
		[PrimaryKey, AutoIncrement]
		public int PostId { get; set; }
		public int UserId { get; set; }
        public string ?Title { get; set; }
		public string ?Content { get; set; }
		public string ?CategoryId { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime UpdatedDate { get; set; }
		public bool IsHidden { get; set; }
    }

}