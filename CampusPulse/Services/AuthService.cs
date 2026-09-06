using CampusPulse.Models;
using CampusPulse.Helpers;

namespace CampusPulse.Services;

public class AuthService
{
    private readonly AppDatabase _database;

    public User CurrentUser { get; private set; }
    public bool IsLoggedIn => CurrentUser != null;
    public bool IsAdmin => CurrentUser?.Role?.Equals("Admin", StringComparison.OrdinalIgnoreCase) ?? false;

    public AuthService(AppDatabase database)
    {
        _database = database;
    }

    public async Task<(bool Success, string Message)> RegisterAsync(string displayName, string email, string password)
    {
        if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return (false, "All fields are required.");

        if (password.Length < 6)
            return (false, "Password must be at least 6 characters long.");

        var db = await _database.GetConnectionAsync();
        var existingUser = await db.Table<User>().FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());

        if (existingUser != null)
            return (false, "An account with this email already exists.");

        var newUser = new User
        {
            DisplayName = displayName.Trim(),
            Email = email.Trim().ToLower(),
            PasswordHash = PasswordHasher.HashPassword(password),
            Role = "Student",
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };

        await db.InsertAsync(newUser);
        CurrentUser = newUser;
        return (true, "Registration successful.");
    }

    public async Task<(bool Success, string Message)> LoginAsync(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return (false, "Please provide both email and password.");

        var db = await _database.GetConnectionAsync();
        var user = await db.Table<User>().FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());

        if (user == null)
            return (false, "Invalid credentials.");

        if (!user.IsActive)
            return (false, "This account has been deactivated.");

        if (!PasswordHasher.VerifyPassword(password, user.PasswordHash))
            return (false, "Invalid credentials.");

        if (PasswordHasher.NeedsRehash(user.PasswordHash))
        {
            user.PasswordHash = PasswordHasher.HashPassword(password);
            await db.UpdateAsync(user);
        }

        CurrentUser = user;
        return (true, "Login successful.");
    }

    public void Logout()
    {
        CurrentUser = null;
    }

    public void SetCurrentUserForTesting(User user)
    {
        CurrentUser = user;
    }
}
