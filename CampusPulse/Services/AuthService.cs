using System.Net.Http.Json;
using CampusPulse.Helpers;
using CampusPulse.Models;

namespace CampusPulse.Services;

public class AuthService
{
    private readonly HttpClient _httpClient;

    public User? CurrentUser { get; private set; }
    public bool IsLoggedIn => CurrentUser != null;
    public bool IsAdmin => CurrentUser?.Role?.Equals("Admin", StringComparison.OrdinalIgnoreCase) ?? false;

    public AuthService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<(bool Success, string Message)> RegisterAsync(string displayName, string email, string password)
    {
        if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return (false, "All fields are required.");

        if (password.Length < 6)
            return (false, "Password must be at least 6 characters long.");

        var newUser = new User
        {
            DisplayName = displayName.Trim(),
            Email = email.Trim().ToLower(),
            PasswordHash = PasswordHasher.HashPassword(password),
            Role = "Student",
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };

        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/users/register", newUser);
            if (response.IsSuccessStatusCode)
            {
                var createdUser = await response.Content.ReadFromJsonAsync<User>();
                CurrentUser = createdUser ?? newUser;
                return (true, "Registration successful.");
            }

            var error = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(error) ? "Registration failed." : error);
        }
        catch (Exception ex)
        {
            return (false, $"Connection error: {ex.Message}");
        }
    }

    public async Task<(bool Success, string Message)> LoginAsync(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return (false, "Please provide both email and password.");

        try
        {
            var loginRequest = new { Email = email.Trim().ToLower(), Password = password };
            var response = await _httpClient.PostAsJsonAsync("api/users/login", loginRequest);

            if (response.IsSuccessStatusCode)
            {
                var user = await response.Content.ReadFromJsonAsync<User>();
                CurrentUser = user;
                return (true, "Login successful.");
            }

            var error = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(error) ? "Invalid credentials." : error);
        }
        catch (Exception ex)
        {
            return (false, $"Connection error: {ex.Message}");
        }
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