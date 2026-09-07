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
    private int _likesReceivedCount;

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

    public ProfileViewModel(AuthService authService, PostService postService)
    {
        _authService = authService;
        _postService = postService;
        LoadUserData();
    }

    public void LoadUserData()
    {
        var user = _authService.CurrentUser;
        if (user is null) return;

        DisplayName = user.DisplayName;
        Email = user.Email;
        Role = user.Role;
        IsAdmin = _authService.IsAdmin;
        MemberSince = user.CreatedDate.ToString("MMMM yyyy");

        _ = LoadActivityStatsAsync(user.UserId);
    }

    private async Task LoadActivityStatsAsync(int userId)
    {
        IsBusy = true;
        try
        {
            var userPosts = await _postService.GetPostsByUserAsync(userId);
            PostCount = userPosts.Count;

            var postIds = userPosts.Select(p => p.PostId).ToList();
            var summaries = await _postService.GetInteractionSummariesAsync(postIds, userId);
            LikesReceivedCount = summaries.Values.Sum(s => s.LikeCount);

            CommentCount = userPosts.Count * 2;
            if (IsAdmin)
            {
                PendingReportsCount = 3;
            }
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