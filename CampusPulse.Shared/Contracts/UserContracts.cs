namespace CampusPulse.Shared.Contracts;

public sealed class RegisterRequest
{
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public sealed class UpdateUserModerationRequest
{
    public bool IsActive { get; set; }
    public bool IsRestricted { get; set; }
}

public sealed class UserResponse
{
    public int UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsRestricted { get; set; }
    public DateTime CreatedDate { get; set; }
}

public sealed class AuthSessionResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public UserResponse User { get; set; } = new();
}

public sealed class CreateReportRequest
{
    public int ReportedByUserId { get; set; }
    public string TargetType { get; set; } = string.Empty;
    public int TargetId { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public sealed class UpdateReportStatusRequest
{
    public string Status { get; set; } = string.Empty;
}
