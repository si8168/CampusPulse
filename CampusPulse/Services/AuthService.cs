using System.Net.Http.Json;
using CampusPulse.Models;
using CampusPulse.Shared.Contracts;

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

        var request = new RegisterRequest
        {
            DisplayName = displayName.Trim(),
            Email = email.Trim().ToLower(),
            Password = password
        };

        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/users/register", request);
            if (response.IsSuccessStatusCode)
            {
                var createdUser = await response.Content.ReadFromJsonAsync<User>();
                if (createdUser is null)
                    return (false, "Registration failed: the server returned an invalid response.");

                CurrentUser = createdUser;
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
            var loginRequest = new LoginRequest
            {
                Email = email.Trim().ToLower(),
                Password = password
            };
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

    public async Task<(bool Success, string Message)> ChangePasswordAsync(
        string currentPassword,
        string newPassword)
    {
        if (CurrentUser is null)
            return (false, "You must be signed in to change your password.");

        if (string.IsNullOrWhiteSpace(currentPassword) || string.IsNullOrWhiteSpace(newPassword))
            return (false, "Current and new passwords are required.");

        if (newPassword.Length < 6)
            return (false, "New password must be at least 6 characters long.");

        try
        {
            var request = new ChangePasswordRequest
            {
                CurrentPassword = currentPassword,
                NewPassword = newPassword
            };

            var response = await _httpClient.PutAsJsonAsync(
                $"api/users/{CurrentUser.UserId}/password",
                request);

            if (response.IsSuccessStatusCode)
                return (true, "Password changed successfully!");

            var error = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(error) ? "Password change failed." : error);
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
