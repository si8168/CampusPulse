using CampusPulse.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly CampusPulseDbContext _db;

    public UsersController(CampusPulseDbContext db)
    {
        _db = db;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<User>> GetUser(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();
        return Ok(user);
    }

    [HttpPost("register")]
    public async Task<ActionResult<User>> Register([FromBody] User user)
    {
        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Email == user.Email.ToLower());
        if (existing != null) return BadRequest("Email is already registered.");

        user.CreatedDate = DateTime.UtcNow;
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return Ok(user);
    }
}