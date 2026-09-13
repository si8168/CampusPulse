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

        return await query.OrderByDescending(p => p.CreatedDate).ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Post>> GetPost(int id)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post == null) return NotFound();
        return Ok(post);
    }

    [HttpGet("user/{userId}")]
    public async Task<ActionResult<List<Post>>> GetPostsByUser(int userId)
    {
        return await _db.Posts
            .Where(p => p.UserId == userId && !p.IsHidden)
            .OrderByDescending(p => p.CreatedDate)
            .ToListAsync();
    }

    [HttpGet("{id}/owned")]
    public async Task<ActionResult<Post>> GetOwnedPost(int id, [FromQuery] int userId)
    {
        var post = await _db.Posts.FirstOrDefaultAsync(p => p.PostId == id && p.UserId == userId);
        if (post == null) return NotFound();
        return Ok(post);
    }

    [HttpPost]
    public async Task<ActionResult<Post>> CreatePost([FromBody] Post post)
    {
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
}