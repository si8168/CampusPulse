using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CampusPulse.Services;

namespace CampusPulse.ViewModels
{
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
        [NotifyPropertyChangedFor(nameof(HasError))]
        private string _errorMessage = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNotBusy))]
        private bool _isBusy;

        public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

        public bool IsNotBusy => !IsBusy;

        public RegisterViewModel(AuthService authService)
        {
            _authService = authService;
        }

        [RelayCommand]
        public async Task RegisterAsync()
        {
            if (IsBusy)
            {
                return;
            }

            ErrorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(DisplayName))
            {
                ErrorMessage = "Display name is required.";
                return;
            }

            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
                ErrorMessage = "Email and password are required.";
                return;
            }

            if (Password != ConfirmPassword)
            {
                ErrorMessage = "Passwords do not match.";
                return;
            }

            IsBusy = true;

            try
            {
                var (success, message) = await _authService.RegisterAsync(
                    DisplayName.Trim(),
                    Email.Trim(),
                    Password);

                if (!success)
                {
                    ErrorMessage = message;
                    return;
                }

                Password = string.Empty;
                ConfirmPassword = string.Empty;

                if (Shell.Current is AppShell appShell)
                {
                    appShell.UpdateAdminTabVisibility(_authService.IsAdmin);
                    await Shell.Current.GoToAsync("//FeedPage");
                }
            }
            catch (Exception)
            {
                ErrorMessage = "Registration failed. Please try again.";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task NavigateToLoginAsync()
        {
            if (Shell.Current is not null)
            {
                await Shell.Current.GoToAsync("//LoginPage");
            }
        }
    }
}
