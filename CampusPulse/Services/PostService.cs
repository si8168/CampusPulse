using CampusPulse.Helpers;
using CampusPulse.Models;

namespace CampusPulse.Services;

public class PostService
    {
        private readonly AppDatabase _database;

        public PostService(AppDatabase database)
        {
            _database = database;
        }

        public async Task<(bool Success, string Message)> CreatePostAsync(string title, string content, string category, User author)
        {
            if (string.IsNullOrWhiteSpace(title) ||
                string.IsNullOrWhiteSpace(content) ||
                string.IsNullOrWhiteSpace(category) ||
                author is null)
            {
                return (false, "Title, content, category, and author are required.");
            }

            var db = await _database.GetConnectionAsync();

            var storedAuthor = author.UserId > 0
                ? await db.FindAsync<User>(author.UserId)
                : null;

            if (storedAuthor is null && !string.IsNullOrWhiteSpace(author.Email))
            {
                var normalizedEmail = author.Email.Trim().ToLowerInvariant();
                storedAuthor = await db.Table<User>()
                    .FirstOrDefaultAsync(user => user.Email == normalizedEmail);
            }

            if (storedAuthor is null)
            {
                storedAuthor = new User
                {
                    UserId = author.UserId,
                    DisplayName = author.DisplayName.Trim(),
                    Email = string.IsNullOrWhiteSpace(author.Email)
                        ? $"user-{Guid.NewGuid():N}@campuspulse.local"
                        : author.Email.Trim().ToLowerInvariant(),
                    PasswordHash = PasswordHasher.HashPassword(Guid.NewGuid().ToString("N")),
                    Role = author.Role,
                    IsActive = author.IsActive,
                    CreatedDate = author.CreatedDate
                };

                await db.InsertAsync(storedAuthor);
            }

            var categoryName = category.Trim();
            var storedCategory = (await db.Table<Category>().ToListAsync())
                .FirstOrDefault(existing =>
                    string.Equals(existing.Name, categoryName, StringComparison.OrdinalIgnoreCase));

            if (storedCategory is null)
            {
                storedCategory = new Category { Name = categoryName };
                await db.InsertAsync(storedCategory);
            }

            var now = DateTime.UtcNow;

            var newPost = new Post
            {
                UserId = storedAuthor.UserId,
                Title = title.Trim(),
                Content = content.Trim(),
                CategoryId = storedCategory.CategoryId,
                Category = storedCategory.Name,
                AuthorId = author.UserId > 0 ? author.UserId : storedAuthor.UserId,
                AuthorName = author.DisplayName.Trim(),
                CreatedDate = now,
                UpdatedDate = now,
                IsHidden = false,
                IsFlagged = false
            };

            return await db.InsertAsync(newPost) == 1
                ? (true, "Post created successfully.")
                : (false, "The post could not be created.");
        }

        public async Task<List<Post>> GetVisiblePostsAsync(bool includeFlagged = false)
        {
            var db = await _database.GetConnectionAsync();

            if (includeFlagged)
            {
                return await db.Table<Post>()
                    .Where(post => post.IsHidden == false)
                    .OrderByDescending(post => post.CreatedDate)
                    .ToListAsync();
            }

            return await db.Table<Post>()
                .Where(post => post.IsHidden == false && post.IsFlagged == false)
                .OrderByDescending(post => post.CreatedDate)
                .ToListAsync();
        }

    public async Task<List<Post>> GetPostsByUserAsync(int userId)
    {
        var connection = await _database.GetConnectionAsync();

        return await connection.Table<Post>()
            .Where(post => post.UserId == userId)
            .OrderByDescending(post => post.CreatedDate)
            .ToListAsync();
    }

    public async Task<UserActivityCounts> GetUserActivityCountsAsync(int userId)
    {
        if (userId <= 0)
            return new UserActivityCounts(0, 0);

        var connection = await _database.GetConnectionAsync();
        var commentCount = await connection.Table<Comment>()
            .Where(comment => comment.UserId == userId)
            .CountAsync();
        var likeCount = await connection.Table<Reaction>()
            .Where(reaction =>
                reaction.UserId == userId &&
                reaction.ReactionType == Reaction.LikeType)
            .CountAsync();

        return new UserActivityCounts(commentCount, likeCount);
    }

    public async Task<Post?> GetPostAsync(int postId)
    {
        var connection = await _database.GetConnectionAsync();
        return await connection.FindAsync<Post>(postId);
    }

    public async Task<IReadOnlyDictionary<int, string>> GetAuthorDisplayNamesAsync(
        IEnumerable<int> userIds)
    {
        var requestedUserIds = userIds.ToHashSet();
        if (requestedUserIds.Count == 0)
            return new Dictionary<int, string>();

        var connection = await _database.GetConnectionAsync();
        var users = await connection.Table<User>()
            .Where(user => requestedUserIds.Contains(user.UserId))
            .ToListAsync();

        return users
            .Where(user => requestedUserIds.Contains(user.UserId))
            .ToDictionary(user => user.UserId, user => user.DisplayName);
    }

    public async Task<IReadOnlyDictionary<int, PostInteractionSummary>> GetInteractionSummariesAsync(
        IEnumerable<int> postIds,
        int currentUserId)
    {
        var requestedPostIds = postIds.ToHashSet();
        if (requestedPostIds.Count == 0)
            return new Dictionary<int, PostInteractionSummary>();

        var connection = await _database.GetConnectionAsync();
        var reactions = await connection.Table<Reaction>()
            .Where(reaction => reaction.ReactionType == Reaction.LikeType)
            .ToListAsync();
        var comments = await connection.Table<Comment>().ToListAsync();

        var likesByPost = reactions
            .Where(reaction => requestedPostIds.Contains(reaction.PostId))
            .GroupBy(reaction => reaction.PostId)
            .ToDictionary(group => group.Key, group => group.Count());
        var commentsByPost = comments
            .Where(comment => requestedPostIds.Contains(comment.PostId))
            .GroupBy(comment => comment.PostId)
            .ToDictionary(group => group.Key, group => group.Count());
        var likedPostIds = reactions
            .Where(reaction => reaction.UserId == currentUserId &&
                               requestedPostIds.Contains(reaction.PostId))
            .Select(reaction => reaction.PostId)
            .ToHashSet();

        return requestedPostIds.ToDictionary(
            postId => postId,
            postId => new PostInteractionSummary(
                postId,
                likesByPost.GetValueOrDefault(postId),
                commentsByPost.GetValueOrDefault(postId),
                likedPostIds.Contains(postId)));
    }

    public async Task<PostInteractionSummary?> ToggleLikeAsync(int postId, int userId)
    {
        var connection = await _database.GetConnectionAsync();
        var post = await connection.FindAsync<Post>(postId);
        var user = await connection.FindAsync<User>(userId);

        if (post is null || post.IsHidden || user is null || !user.IsActive)
            return null;

        var existingLike = await connection.Table<Reaction>()
            .FirstOrDefaultAsync(reaction =>
                reaction.PostId == postId &&
                reaction.UserId == userId &&
                reaction.ReactionType == Reaction.LikeType);

        var isLiked = existingLike is null;
        if (existingLike is null)
        {
            await connection.InsertAsync(new Reaction
            {
                PostId = postId,
                UserId = userId,
                ReactionType = Reaction.LikeType,
                CreatedDate = DateTime.UtcNow
            });
        }
        else
        {
            await connection.DeleteAsync(existingLike);
        }

        var likeCount = await connection.Table<Reaction>()
            .Where(reaction =>
                reaction.PostId == postId &&
                reaction.ReactionType == Reaction.LikeType)
            .CountAsync();
        var commentCount = await connection.Table<Comment>()
            .Where(comment => comment.PostId == postId)
            .CountAsync();

        return new PostInteractionSummary(postId, likeCount, commentCount, isLiked);
    }

    public async Task<List<PostCommentDetails>> GetCommentsAsync(int postId)
    {
        var connection = await _database.GetConnectionAsync();
        var comments = await connection.Table<Comment>()
            .Where(comment => comment.PostId == postId)
            .OrderBy(comment => comment.CreatedDate)
            .ToListAsync();
        var authorNames = await GetAuthorDisplayNamesAsync(
            comments.Select(comment => comment.UserId));

        return comments
            .Select(comment => new PostCommentDetails(
                comment,
                authorNames.GetValueOrDefault(comment.UserId, "Unknown user")))
            .ToList();
    }

    public async Task<(PostCommentDetails? Comment, string ErrorMessage)> AddCommentAsync(
        int postId,
        int userId,
        string content)
    {
        var cleanedContent = (content ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanedContent))
            return (null, "Enter a comment before posting.");

        if (cleanedContent.Length > Comment.MaximumContentLength)
            return (null, $"Comments can be up to {Comment.MaximumContentLength} characters.");

        if (ContentModeration.ContainsFilteredLanguage(cleanedContent))
            return (null, ContentModeration.CommentRejectedMessage);

        var connection = await _database.GetConnectionAsync();
        var post = await connection.FindAsync<Post>(postId);
        var user = await connection.FindAsync<User>(userId);

        if (post is null || post.IsHidden)
            return (null, "This post is no longer available.");

        if (user is null || !user.IsActive)
            return (null, "Sign in with an active account to comment.");

        var isAdmin = string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase);
        if (!isAdmin)
        {
            var existingCommentCount = await connection.Table<Comment>()
                .Where(comment =>
                    comment.PostId == postId && comment.UserId == userId)
                .CountAsync();

            if (existingCommentCount >= Comment.StudentLimitPerPost)
            {
                return (
                    null,
                    $"Students can add up to {Comment.StudentLimitPerPost} comments to each post.");
            }
        }

        var comment = new Comment
        {
            PostId = postId,
            UserId = userId,
            Content = cleanedContent,
            CreatedDate = DateTime.UtcNow
        };

        if (await connection.InsertAsync(comment) != 1)
            return (null, "The comment could not be posted.");

        return (new PostCommentDetails(comment, user.DisplayName), string.Empty);
    }

    public async Task<(Comment? Comment, string ErrorMessage)> UpdateOwnedCommentAsync(
        int commentId,
        int userId,
        string content)
    {
        var cleanedContent = (content ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanedContent))
            return (null, "A comment cannot be empty.");

        if (cleanedContent.Length > Comment.MaximumContentLength)
            return (null, $"Comments can be up to {Comment.MaximumContentLength} characters.");

        if (ContentModeration.ContainsFilteredLanguage(cleanedContent))
            return (null, ContentModeration.CommentRejectedMessage);

        var connection = await _database.GetConnectionAsync();
        var user = await connection.FindAsync<User>(userId);
        if (user is null || !user.IsActive)
            return (null, "Sign in with an active account to edit comments.");

        var comment = await connection.Table<Comment>()
            .FirstOrDefaultAsync(existing =>
                existing.CommentId == commentId && existing.UserId == userId);

        if (comment is null)
            return (null, "You can only edit comments that you wrote.");

        var post = await connection.FindAsync<Post>(comment.PostId);
        if (post is null)
            return (null, "This post is no longer available.");

        comment.Content = cleanedContent;
        return await connection.UpdateAsync(comment) == 1
            ? (comment, string.Empty)
            : (null, "The comment could not be updated.");
    }

    public async Task<(bool Success, string ErrorMessage)> DeleteOwnedCommentAsync(
        int commentId,
        int userId)
    {
        var connection = await _database.GetConnectionAsync();
        var user = await connection.FindAsync<User>(userId);
        if (user is null || !user.IsActive)
            return (false, "Sign in with an active account to delete comments.");

        var comment = await connection.Table<Comment>()
            .FirstOrDefaultAsync(existing =>
                existing.CommentId == commentId && existing.UserId == userId);

        if (comment is null)
            return (false, "You can only delete comments that you wrote.");

        var deletedRows = 0;
        await connection.RunInTransactionAsync(database =>
        {
            database.Execute(
                "DELETE FROM \"Report\" WHERE \"TargetType\" = ? AND \"TargetId\" = ?",
                Report.CommentTargetType,
                comment.CommentId);
            deletedRows = database.Delete(comment);
        });

        return deletedRows == 1
            ? (true, string.Empty)
            : (false, "The comment could not be deleted.");
    }

    public async Task<List<Category>> GetCategoriesAsync()
    {
        var connection = await _database.GetConnectionAsync();

        return await connection.Table<Category>()
            .OrderBy(category => category.Name)
            .ToListAsync();
    }

    public async Task<bool> CreatePostAsync(
        int userId,
        string title,
        string content,
        int categoryId)
    {
        if (ContentModeration.ContainsFilteredLanguage(title, content))
            return false;

        var connection = await _database.GetConnectionAsync();
        var author = await connection.FindAsync<User>(userId);
        var category = await connection.FindAsync<Category>(categoryId);
        if (author is null || !author.IsActive || category is null)
            return false;

        var now = DateTime.UtcNow;
        var post = new Post
        {
            UserId = userId,
            Title = title.Trim(),
            Content = content.Trim(),
            CategoryId = categoryId,
            Category = category.Name,
            CreatedDate = now,
            UpdatedDate = now,
            IsHidden = false,
            AuthorId = author.UserId,
            AuthorName = author.DisplayName,
            IsFlagged = false
        };

        return await connection.InsertAsync(post) == 1;
    }

    public async Task<Post?> GetOwnedPostAsync(int postId, int userId)
    {
        var connection = await _database.GetConnectionAsync();

        return await connection.Table<Post>()
            .FirstOrDefaultAsync(post => post.PostId == postId && post.UserId == userId);
    }

    public async Task<bool> UpdateOwnedPostAsync(
        int postId,
        int userId,
        string title,
        string content,
        DateTime updatedDate)
    {
        if (ContentModeration.ContainsFilteredLanguage(title, content))
            return false;

        var connection = await _database.GetConnectionAsync();
        var post = await connection.Table<Post>()
            .FirstOrDefaultAsync(existing =>
                existing.PostId == postId && existing.UserId == userId);

        if (post is null)
            return false;

        post.Title = title;
        post.Content = content;
        post.UpdatedDate = updatedDate;

        return await connection.UpdateAsync(post) == 1;
    }

    public async Task<bool> DeleteOwnedPostAsync(int postId, int userId)
    {
        var connection = await _database.GetConnectionAsync();
        var post = await connection.Table<Post>()
            .FirstOrDefaultAsync(existing =>
                existing.PostId == postId && existing.UserId == userId);

        return post is not null && await DeletePostAndRelatedDataAsync(post);
    }

    public async Task<bool> DeletePostAsync(int postId, int requesterUserId, bool isAdmin)
    {
        var connection = await _database.GetConnectionAsync();
        var post = await connection.FindAsync<Post>(postId);

        if (post is null || (!isAdmin && post.UserId != requesterUserId))
            return false;

        return await DeletePostAndRelatedDataAsync(post);
    }

    private async Task<bool> DeletePostAndRelatedDataAsync(Post post)
    {
        var connection = await _database.GetConnectionAsync();
        var deletedRows = 0;

        await connection.RunInTransactionAsync(database =>
        {
            database.Execute(
                """
                DELETE FROM "Report"
                WHERE "TargetType" = ?
                  AND "TargetId" IN
                  (
                      SELECT "CommentId"
                      FROM "Comment"
                      WHERE "PostId" = ?
                  )
                """,
                Report.CommentTargetType,
                post.PostId);
            database.Execute("DELETE FROM \"Comment\" WHERE \"PostId\" = ?", post.PostId);
            database.Execute("DELETE FROM \"Reaction\" WHERE \"PostId\" = ?", post.PostId);
            database.Execute(
                "DELETE FROM \"Report\" WHERE \"TargetType\" = ? AND \"TargetId\" = ?",
                Report.PostTargetType,
                post.PostId);
            deletedRows = database.Delete(post);
        });

        return deletedRows == 1;
    }
}

public sealed record PostInteractionSummary(
    int PostId,
    int LikeCount,
    int CommentCount,
    bool IsLikedByCurrentUser);

public sealed record UserActivityCounts(int CommentCount, int LikeCount);

public sealed record PostCommentDetails(Comment Comment, string AuthorDisplayName);
