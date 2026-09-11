using CampusPulse.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly CampusPulseDbContext _db;

    public CategoriesController(CampusPulseDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<Category>>> GetCategories()
    {
        return await _db.Categories.OrderBy(c => c.Name).ToListAsync();
    }

    [HttpGet("followed/{userId}")]
    public async Task<ActionResult<List<int>>> GetFollowedCategoryIds(int userId)
    {
        var categoryIds = await _db.UserInterests
            .Where(ui => ui.UserId == userId)
            .Select(ui => ui.CategoryId)
            .ToListAsync();

        return Ok(categoryIds);
    }

    [HttpPost("follow")]
    public async Task<IActionResult> FollowCategory([FromBody] UserInterest dto)
    {
        var existing = await _db.UserInterests
            .FirstOrDefaultAsync(ui => ui.UserId == dto.UserId && ui.CategoryId == dto.CategoryId);

        if (existing == null)
        {
            _db.UserInterests.Add(new UserInterest
            {
                UserId = dto.UserId,
                CategoryId = dto.CategoryId,
                CreatedDate = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        return Ok();
    }

    [HttpPost("unfollow")]
    public async Task<IActionResult> UnfollowCategory([FromBody] UserInterest dto)
    {
        var existing = await _db.UserInterests
            .FirstOrDefaultAsync(ui => ui.UserId == dto.UserId && ui.CategoryId == dto.CategoryId);

        if (existing != null)
        {
            _db.UserInterests.Remove(existing);
            await _db.SaveChangesAsync();
        }

        return Ok();
    }
}