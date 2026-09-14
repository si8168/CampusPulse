using System.Security.Cryptography;
using System.Text;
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

    // GET: api/users
    [HttpGet]
    public async Task<ActionResult<IEnumerable<User>>> GetUsers()
    {
        return await _db.Users
            .OrderBy(u => u.DisplayName)
            .ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<User>> GetUser(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();
        return Ok(user);
    }

    [HttpPost("display-names")]
    public async Task<ActionResult<Dictionary<int, string>>> GetDisplayNames([FromBody] List<int>? userIds)
    {
        if (userIds is null)
            return BadRequest("User IDs are required.");

        var requestedUserIds = userIds
            .Where(userId => userId > 0)
            .Distinct()
            .ToList();

        var displayNames = await _db.Users
            .AsNoTracking()
            .Where(user => requestedUserIds.Contains(user.UserId))
            .ToDictionaryAsync(user => user.UserId, user => user.DisplayName);

        return Ok(displayNames);
    }

    [HttpPost("register")]
    public async Task<ActionResult<User>> Register([FromBody] User user)
    {
        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Email == user.Email.ToLower());
        if (existing != null) return BadRequest("Email is already registered.");

        // Hash the password before saving so it can be verified during login
        user.PasswordHash = HashPassword(user.PasswordHash);
        user.CreatedDate = DateTime.UtcNow;

        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return Ok(user);
    }

    [HttpPost("login")]
    public async Task<ActionResult<User>> Login([FromBody] LoginDto loginDto)
    {
        if (string.IsNullOrWhiteSpace(loginDto?.Email) || string.IsNullOrWhiteSpace(loginDto?.Password))
            return BadRequest("Email and password are required.");

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == loginDto.Email.ToLower());

        if (user == null)
            return Unauthorized("Invalid email or password.");

        bool isPasswordValid = VerifyPassword(loginDto.Password, user.PasswordHash);
        if (!isPasswordValid)
            return Unauthorized("Invalid email or password.");

        return Ok(user);
    }

    private static bool VerifyPassword(string providedPassword, string storedHash)
    {
        if (string.IsNullOrEmpty(providedPassword) || string.IsNullOrEmpty(storedHash))
            return false;

        if (providedPassword == storedHash)
            return true;

        var hashedProvided = HashPassword(providedPassword);
        return hashedProvided == storedHash;
    }

    private static string HashPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }
}

public class LoginDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
