using CampusPulse.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PostsController : ControllerBase
{
    private readonly CampusPulseDbContext _db;

    public PostsController(CampusPulseDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<Post>>> GetPosts([FromQuery] bool includeFlagged = false)
    {
        var query = _db.Posts.Where(p => !p.IsHidden);
        if (!includeFlagged)
        {
            query = query.Where(p => !p.IsFlagged);
        }

        var posts = await query
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedDate)
            .ToListAsync();

        await PopulateDisplayFieldsAsync(posts);
        return posts;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Post>> GetPost(int id)
    {
        var post = await _db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.PostId == id);
        if (post == null) return NotFound();

        await PopulateDisplayFieldsAsync([post]);
        return Ok(post);
    }

    [HttpGet("user/{userId}")]
    public async Task<ActionResult<List<Post>>> GetPostsByUser(int userId)
    {
        var posts = await _db.Posts
            .AsNoTracking()
            .Where(p => p.UserId == userId && !p.IsHidden)
            .OrderByDescending(p => p.CreatedDate)
            .ToListAsync();

        await PopulateDisplayFieldsAsync(posts);
        return posts;
    }

    [HttpGet("{id}/owned")]
    public async Task<ActionResult<Post>> GetOwnedPost(int id, [FromQuery] int userId)
    {
        var post = await _db.Posts
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.PostId == id && p.UserId == userId);
        if (post == null) return NotFound();

        await PopulateDisplayFieldsAsync([post]);
        return Ok(post);
    }

    [HttpPost]
    public async Task<ActionResult<Post>> CreatePost([FromBody] Post post)
    {
        var authorUserId = post.UserId > 0 ? post.UserId : post.AuthorId;
        var author = await _db.Users.FindAsync(authorUserId);
        if (author == null)
            return BadRequest("A valid post author is required.");

        Category? category = null;
        if (post.CategoryId > 0)
            category = await _db.Categories.FindAsync(post.CategoryId);
        else if (!string.IsNullOrWhiteSpace(post.Category))
            category = await _db.Categories.FirstOrDefaultAsync(candidate => candidate.Name == post.Category);

        if (category == null)
            return BadRequest("A valid post category is required.");

        post.UserId = author.UserId;
        post.AuthorId = author.UserId;
        post.AuthorName = author.DisplayName;
        post.CategoryId = category.CategoryId;
        post.Category = category.Name;
        post.CreatedDate = DateTime.UtcNow;
        post.UpdatedDate = DateTime.UtcNow;
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetPost), new { id = post.PostId }, post);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdatePost(int id, [FromQuery] int userId, [FromBody] Post updatedPost)
    {
        var post = await _db.Posts.FirstOrDefaultAsync(p => p.PostId == id && p.UserId == userId);
        if (post == null) return NotFound();

        post.Title = updatedPost.Title;
        post.Content = updatedPost.Content;
        post.UpdatedDate = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeletePost(int id, [FromQuery] int? requesterUserId, [FromQuery] bool isAdmin = false)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post == null) return NotFound();

        _db.Posts.Remove(post);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id}/like")]
    public async Task<ActionResult<object>> ToggleLike(int id, [FromQuery] int userId)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post == null) return NotFound("Post not found.");

        var existingReaction = await _db.Reactions
            .FirstOrDefaultAsync(r => r.PostId == id && r.UserId == userId && r.ReactionType == "Like");

        if (existingReaction != null)
        {
            _db.Reactions.Remove(existingReaction);
        }
        else
        {
            _db.Reactions.Add(new Reaction
            {
                PostId = id,
                UserId = userId,
                ReactionType = "Like",
                CreatedDate = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();

        var likeCount = await _db.Reactions.CountAsync(r => r.PostId == id && r.ReactionType == "Like");
        var commentCount = await _db.Comments.CountAsync(c => c.PostId == id);
        var isLiked = await _db.Reactions.AnyAsync(r => r.PostId == id && r.UserId == userId && r.ReactionType == "Like");

        return Ok(new { PostId = id, LikeCount = likeCount, CommentCount = commentCount, IsLikedByCurrentUser = isLiked });
    }

    [HttpGet("{id}/comments")]
    public async Task<ActionResult<List<object>>> GetComments(int id)
    {
        var comments = await _db.Comments
            .Where(c => c.PostId == id)
            .OrderBy(c => c.CreatedDate)
            .ToListAsync();

        var result = new List<object>();
        foreach (var c in comments)
        {
            var user = await _db.Users.FindAsync(c.UserId);
            result.Add(new
            {
                Comment = c,
                AuthorDisplayName = user?.DisplayName ?? "Unknown user"
            });
        }

        return Ok(result);
    }

    [HttpPost("{id}/comments")]
    public async Task<ActionResult<object>> AddComment(int id, [FromQuery] int userId, [FromBody] string content)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post == null) return NotFound("Post not found.");

        var comment = new Comment
        {
            PostId = id,
            UserId = userId,
            Content = content,
            CreatedDate = DateTime.UtcNow
        };

        _db.Comments.Add(comment);
        await _db.SaveChangesAsync();

        var user = await _db.Users.FindAsync(userId);
        return Ok(new
        {
            Comment = comment,
            AuthorDisplayName = user?.DisplayName ?? "Unknown user"
        });
    }

    [HttpPost("summaries")]
    public async Task<ActionResult<Dictionary<int, object>>> GetSummaries([FromQuery] int currentUserId, [FromBody] List<int> postIds)
    {
        var summaries = new Dictionary<int, object>();

        foreach (var id in postIds)
        {
            var likeCount = await _db.Reactions.CountAsync(r => r.PostId == id && r.ReactionType == "Like");
            var commentCount = await _db.Comments.CountAsync(c => c.PostId == id);
            var isLiked = currentUserId > 0 && await _db.Reactions.AnyAsync(r => r.PostId == id && r.UserId == currentUserId && r.ReactionType == "Like");

            summaries[id] = new
            {
                PostId = id,
                LikeCount = likeCount,
                CommentCount = commentCount,
                IsLikedByCurrentUser = isLiked
            };
        }

        return Ok(summaries);
    }

    [HttpGet("activity-counts/{userId}")]
    public async Task<ActionResult<object>> GetUserActivityCounts(int userId)
    {
        var commentCount = await _db.Comments.CountAsync(c => c.UserId == userId);
        var likeCount = await _db.Reactions.CountAsync(r => r.UserId == userId && r.ReactionType == "Like");
        return Ok(new { CommentCount = commentCount, LikeCount = likeCount });
    }

    private async Task PopulateDisplayFieldsAsync(IReadOnlyCollection<Post> posts)
    {
        if (posts.Count == 0)
            return;

        var categoryIds = posts
            .Select(post => post.CategoryId)
            .Where(categoryId => categoryId > 0)
            .Distinct()
            .ToList();
        var userIds = posts
            .Select(post => post.UserId > 0 ? post.UserId : post.AuthorId)
            .Where(userId => userId > 0)
            .Distinct()
            .ToList();

        var categoryNames = await _db.Categories
            .AsNoTracking()
            .Where(category => categoryIds.Contains(category.CategoryId))
            .ToDictionaryAsync(category => category.CategoryId, category => category.Name);
        var authorNames = await _db.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.UserId))
            .ToDictionaryAsync(user => user.UserId, user => user.DisplayName);

        foreach (var post in posts)
        {
            if (categoryNames.TryGetValue(post.CategoryId, out var categoryName))
                post.Category = categoryName;

            var authorUserId = post.UserId > 0 ? post.UserId : post.AuthorId;
            if (authorNames.TryGetValue(authorUserId, out var authorName))
            {
                post.UserId = authorUserId;
                post.AuthorId = authorUserId;
                post.AuthorName = authorName;
            }
        }
    }
}
