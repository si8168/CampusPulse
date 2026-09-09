using CampusPulse.Helpers;
using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Data;

namespace CampusPulse.ViewModels;

public partial class ProfileViewModel : ObservableObject
{
    private readonly AuthService _authService;
    private readonly PostService _postService;
    private readonly ModerationService _moderationService;

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _role = string.Empty;

    [ObservableProperty]
    private string _memberSince = string.Empty;

    [ObservableProperty]
    private string _department = "Software Development";

    [ObservableProperty]
    private string _academicYear = "Year 2";

    [ObservableProperty]
    private int _postCount;

    [ObservableProperty]
    private int _commentCount;

    [ObservableProperty]
    private int _likeCount;

    [ObservableProperty]
    private bool _isAdmin;

    [ObservableProperty]
    private int _pendingReportsCount;

    [ObservableProperty]
    private string _currentPassword = string.Empty;

    [ObservableProperty]
    private string _newPassword = string.Empty;

    [ObservableProperty]
    private string _confirmPassword = string.Empty;
    
    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _passwordStatusMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public ProfileViewModel(
        AuthService authService,
        PostService postService,
        ModerationService moderationService)
    {
        _authService = authService;
        _postService = postService;
        _moderationService = moderationService;
    }

    public async Task LoadUserDataAsync()
    {
        var user = _authService.CurrentUser;
        if (user is null) return;

        DisplayName = user.DisplayName;
        Email = user.Email;
        Role = user.Role;
        IsAdmin = _authService.IsAdmin;
        MemberSince = user.CreatedDate.ToString("MMMM yyyy");

        await LoadActivityStatsAsync(user.UserId);
    }

    private async Task LoadActivityStatsAsync(int userId)
    {
        IsBusy = true;
        try
        {
            var userPosts = await _postService.GetPostsByUserAsync(userId);
            PostCount = userPosts.Count;

            var activityCounts = await _postService.GetUserActivityCountsAsync(userId);
            CommentCount = activityCounts.CommentCount;
            LikeCount = activityCounts.LikeCount;

            PendingReportsCount = IsAdmin
                ? await _moderationService.GetPendingReportCountAsync()
                : 0;
        }
        catch
        {
            // Fail gracefully if stats cannot load
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task SaveProfileAsync()
    {
        if (string.IsNullOrWhiteSpace(DisplayName))
        {
            StatusMessage = "Display name cannot be empty.";
            return Task.CompletedTask;
        }

        var user = _authService.CurrentUser;
        if (user is not null)
        {
            user.DisplayName = DisplayName.Trim();
            StatusMessage = "Profile updated successfully!";
        }

        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task ChangePasswordAsync()
    {
        if (string.IsNullOrWhiteSpace(CurrentPassword) || string.IsNullOrWhiteSpace(NewPassword))
        {
            PasswordStatusMessage = "Please fill in all password fields.";
            return Task.CompletedTask;
        }

        if (NewPassword.Length < 6)
        {
            PasswordStatusMessage = "New password must be at least 6 characters.";
            return Task.CompletedTask;
        }

        if (NewPassword != ConfirmPassword)
        {
            PasswordStatusMessage = "New passwords do not match.";
            return Task.CompletedTask;
        }

        var user = _authService.CurrentUser;
        if (user is null || !PasswordHasher.VerifyPassword(CurrentPassword, user.PasswordHash))
        {
            PasswordStatusMessage = "Current password is incorrect.";
            return Task.CompletedTask;
        }

        user.PasswordHash = PasswordHasher.HashPassword(NewPassword);
        CurrentPassword = string.Empty;
        NewPassword = string.Empty;
        ConfirmPassword = string.Empty;
        PasswordStatusMessage = "Password changed successfully!";

        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task NavigateToMyPostsAsync()
    {
        try
        {
            await Shell.Current.GoToAsync("//MyPostsPage");
        }
        catch
        {
            await Shell.Current.GoToAsync("//MyPosts");
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        _authService.Logout();
        await Shell.Current.GoToAsync("//LoginPage");
    }
}
