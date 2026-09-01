using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CampusPulse.Services;

namespace CampusPulse.ViewModels;

public partial class ProfileViewModel : ObservableObject
{
    private readonly AuthService _authService;
    private readonly AppDatabase _database;

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _role = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public ProfileViewModel(AuthService authService, AppDatabase database)
    {
        _authService = authService;
        _database = database;
        LoadUserData();
    }

    private void LoadUserData()
    {
        var user = _authService.CurrentUser;
        if (user != null)
        {
            DisplayName = user.DisplayName;
            Email = user.Email;
            Role = user.Role;
        }
    }

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (string.IsNullOrWhiteSpace(DisplayName))
        {
            StatusMessage = "Display name cannot be empty.";
            return;
        }

        IsBusy = true;
        StatusMessage = string.Empty;

        var user = _authService.CurrentUser;
        if (user != null)
        {
            user.DisplayName = DisplayName.Trim();

            // Save updated user name into SQLite
            var connection = await _database.GetConnectionAsync();
            await connection.UpdateAsync(user);

            StatusMessage = "Profile updated successfully!";
        }

        IsBusy = false;
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        _authService.Logout();
        await Shell.Current.GoToAsync("//LoginPage");
    }
}