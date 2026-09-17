using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CampusPulse.Services;

namespace CampusPulse.ViewModels
{
    public partial class LoginViewModel : ObservableObject
    {
        private readonly AuthService _authService;

        [ObservableProperty]
        private string _email = string.Empty;

        [ObservableProperty]
        private string _password = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasError))]
        private string _errorMessage = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNotBusy))]
        private bool _isBusy;

        public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

        public bool IsNotBusy => !IsBusy;

        public LoginViewModel(AuthService authService)
        {
            _authService = authService;
        }

        [RelayCommand]
        public async Task LoginAsync()
        {
            if (IsBusy)
            {
                return;
            }

            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
                ErrorMessage = "Email and password are required.";
                return;
            }

            IsBusy = true;

            try
            {
                var (success, message) = await _authService.LoginAsync(Email.Trim(), Password);

                if (!success)
                {
                    ErrorMessage = message;
                    return;
                }

                Password = string.Empty;

                if (Shell.Current is AppShell appShell)
                {
                    appShell.UpdateAdminTabVisibility(_authService.IsAdmin);
                    await Shell.Current.GoToAsync(_authService.IsAdmin ? "//AdminDashboardPage" : "//FeedPage");
                }
            }
            catch (Exception)
            {
                ErrorMessage = "Sign in failed. Please try again.";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task NavigateToRegisterAsync()
        {
            if (Shell.Current is not null)
            {
                await Shell.Current.GoToAsync("//RegisterPage");
            }
        }
    }
}