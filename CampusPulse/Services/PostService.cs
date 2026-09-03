using CampusPulse.Models;

namespace CampusPulse.Services
{
    public class PostService
    {
        private readonly AppDatabase _database;

        public PostService(AppDatabase database)
        {
            _database = database;
        }

        public async Task<(bool Success, string Message)> CreatePostAsync(string title, string content, string category, User author)
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content) || author == null)
                return (false, "Title, content, and author are required.");

            var db = await _database.GetConnectionAsync();

            var newPost = new Post
            {
                Title = title,
                Content = content,
                Category = category,
                AuthorId = author.UserId,
                AuthorName = author.DisplayName,
                CreatedDate = DateTime.UtcNow,
                IsFlagged = false
            };

            await db.InsertAsync(newPost);
            return (true, "Post created successfully.");
        }

        public async Task<List<Post>> GetVisiblePostsAsync(bool includeFlagged = false)
        {
            var db = await _database.GetConnectionAsync();

            if (includeFlagged)
            {
                return await db.Table<Post>().ToListAsync();
            }

            return await db.Table<Post>()
                           .Where(p => !p.IsFlagged)
                           .ToListAsync();
        }
    }
}