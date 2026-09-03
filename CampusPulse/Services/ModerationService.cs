using CampusPulse.Models;

namespace CampusPulse.Services
{
    public class ModerationService
    {
        private readonly AppDatabase _database;

        public ModerationService(AppDatabase database)
        {
            _database = database;
        }

        public async Task<(bool Success, string Message)> FlagPostAsync(int postId, string reason)
        {
            var db = await _database.GetConnectionAsync();
            var post = await db.Table<Post>().FirstOrDefaultAsync(p => p.PostId == postId);

            if (post == null)
                return (false, "Post not found.");

            post.IsFlagged = true;
            await db.UpdateAsync(post);

            return (true, "Post flagged successfully.");
        }
    }
}