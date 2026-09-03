using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

public partial class RegisterViewModel : ObservableObject
{
    private readonly AuthService _authService;

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _confirmPassword = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public RegisterViewModel(AuthService authService)
    {
        _authService = authService;
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (IsBusy) return;

        if (Password != ConfirmPassword)
        {
            await Shell.Current.DisplayAlert("Validation Error", "Passwords do not match.", "OK");
            return;
        }

        IsBusy = true;
        (bool success, string message) = await _authService.RegisterAsync(DisplayName, Email, Password);
        IsBusy = false;

        if (success)
        {
            await Shell.Current.DisplayAlert("Success", message, "OK");
            await Shell.Current.GoToAsync("//FeedPage");
        }
        else
        {
            await Shell.Current.DisplayAlert("Registration Failed", message, "OK");
        }
    }

    [RelayCommand]
    private async Task NavigateToLoginAsync()
    {
        await Shell.Current.GoToAsync("//LoginPage");
    }
}