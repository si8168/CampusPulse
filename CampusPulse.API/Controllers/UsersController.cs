using CampusPulse.API.Models;
using CampusPulse.Shared.Contracts;
using CampusPulse.Shared.Security;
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
    public async Task<ActionResult<IEnumerable<UserResponse>>> GetUsers()
    {
        var users = await _db.Users
            .AsNoTracking()
            .OrderBy(user => user.DisplayName)
            .Select(user => new UserResponse
            {
                UserId = user.UserId,
                DisplayName = user.DisplayName,
                Email = user.Email,
                Role = user.Role,
                IsActive = user.IsActive,
                IsRestricted = user.IsRestricted,
                CreatedDate = user.CreatedDate
            })
            .ToListAsync();

        return Ok(users);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserResponse>> GetUser(int id)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(item => item.UserId == id);
        return user is null ? NotFound() : Ok(ToResponse(user));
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
    public async Task<ActionResult<UserResponse>> Register([FromBody] RegisterRequest request)
    {
        var displayName = request.DisplayName.Trim();
        var email = request.Email.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(displayName) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest("Display name, email, and password are required.");
        }

        if (request.Password.Length < 6)
            return BadRequest("Password must be at least 6 characters long.");

        if (await _db.Users.AnyAsync(user => user.Email.ToLower() == email))
            return BadRequest("Email is already registered.");

        var user = new User
        {
            DisplayName = displayName,
            Email = email,
            PasswordHash = PasswordHasher.HashPassword(request.Password),
            Role = "Student",
            IsActive = true,
            IsRestricted = false,
            CreatedDate = DateTime.UtcNow
        };

        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            _db.Entry(user).State = EntityState.Detached;
            if (await _db.Users.AnyAsync(existingUser => existingUser.Email.ToLower() == email))
                return BadRequest("Email is already registered.");

            throw;
        }

        return CreatedAtAction(nameof(GetUser), new { id = user.UserId }, ToResponse(user));
    }

    [HttpPost("login")]
    public async Task<ActionResult<UserResponse>> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest("Email and password are required.");

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(item => item.Email.ToLower() == email);

        if (user is null || !PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
            return Unauthorized("Invalid email or password.");

        if (!user.IsActive)
            return Unauthorized("This account has been deactivated.");

        if (PasswordHasher.NeedsRehash(user.PasswordHash))
        {
            user.PasswordHash = PasswordHasher.HashPassword(request.Password);
            await _db.SaveChangesAsync();
        }

        return Ok(ToResponse(user));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserResponse>> UpdateModerationStatus(
        int id,
        [FromBody] UpdateUserModerationRequest request)
    {
        var user = await _db.Users.FindAsync(id);
        if (user is null)
            return NotFound();

        user.IsActive = request.IsActive;
        user.IsRestricted = request.IsRestricted;
        await _db.SaveChangesAsync();

        return Ok(ToResponse(user));
    }

    [HttpPut("{id:int}/password")]
    public async Task<IActionResult> ChangePassword(int id, [FromBody] ChangePasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
            string.IsNullOrWhiteSpace(request.NewPassword))
        {
            return BadRequest("Current and new passwords are required.");
        }

        if (request.NewPassword.Length < 6)
            return BadRequest("New password must be at least 6 characters long.");

        var user = await _db.Users.FindAsync(id);
        if (user is null)
            return NotFound();

        if (!PasswordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            return Unauthorized("Current password is incorrect.");

        user.PasswordHash = PasswordHasher.HashPassword(request.NewPassword);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static UserResponse ToResponse(User user) => new()
    {
        UserId = user.UserId,
        DisplayName = user.DisplayName,
        Email = user.Email,
        Role = user.Role,
        IsActive = user.IsActive,
        IsRestricted = user.IsRestricted,
        CreatedDate = user.CreatedDate
    };
}
