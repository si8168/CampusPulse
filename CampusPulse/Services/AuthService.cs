using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using CampusPulse.Models;
using CampusPulse.Shared.Contracts;

namespace CampusPulse.Services;

public class AuthService
{
    private readonly HttpClient _httpClient;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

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

        if (password.Length < 8)
            return (false, "Password must be at least 8 characters long.");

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
                var createdUser = await ReadAuthenticatedUserAsync(response);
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
                var user = await ReadAuthenticatedUserAsync(response);
                if (user is null)
                    return (false, "Login failed: the server returned an invalid response.");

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

        if (newPassword.Length < 8)
            return (false, "New password must be at least 8 characters long.");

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
        if (_httpClient is not null)
            _httpClient.DefaultRequestHeaders.Authorization = null;
    }

    public void SetCurrentUserForTesting(User user)
    {
        CurrentUser = user;
    }

    private async Task<User?> ReadAuthenticatedUserAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(payload))
            return null;

        using var document = JsonDocument.Parse(payload);
        if (document.RootElement.TryGetProperty("accessToken", out _))
        {
            var session = JsonSerializer.Deserialize<AuthSessionResponse>(payload, JsonOptions);
            if (session is null || string.IsNullOrWhiteSpace(session.AccessToken))
                return null;

            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", session.AccessToken);
            return ToUser(session.User);
        }

        // Keep debug builds compatible with the original local ASP.NET API,
        // which returns a bare user object and does not issue a token.
        return JsonSerializer.Deserialize<User>(payload, JsonOptions);
    }

    private static User ToUser(UserResponse response) => new()
    {
        UserId = response.UserId,
        DisplayName = response.DisplayName,
        Email = response.Email,
        Role = response.Role,
        IsActive = response.IsActive,
        IsRestricted = response.IsRestricted,
        CreatedDate = response.CreatedDate
    };
}
