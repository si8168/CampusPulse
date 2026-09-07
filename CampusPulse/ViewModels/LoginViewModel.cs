using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly AuthService _authService;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public LoginViewModel(AuthService authService)
    {
        _authService = authService;
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        var (success, message) = await _authService.LoginAsync(Email, Password);
        IsBusy = false;

        if (success)
        {
            await Shell.Current.GoToAsync(_authService.IsAdmin ? "//AdminDashboardPage" : "//FeedPage");
        }
        else
        {
            await Shell.Current.DisplayAlert("Login Failed", message, "OK");
        }
    }

    [RelayCommand]
    private async Task NavigateToRegisterAsync()
    {
        await Shell.Current.GoToAsync("//RegisterPage");
    }
}
