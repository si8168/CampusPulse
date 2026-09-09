using System.Collections.ObjectModel;
using CampusPulse.Helpers;
using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

public partial class CreatePostViewModel : ObservableObject
{
    private readonly PostService _postService;
    private readonly AuthService _authService;
    private string _title = string.Empty;
    private string _description = string.Empty;
    private Category? _selectedCategory;
    private string _errorMessage = string.Empty;
    private bool _isLoaded;
    private bool _isBusy = true;

    public ObservableCollection<Category> Categories { get; } = [];

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    public Category? SelectedCategory
    {
        get => _selectedCategory;
        set => SetProperty(ref _selectedCategory, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool IsLoaded
    {
        get => _isLoaded;
        set
        {
            if (SetProperty(ref _isLoaded, value))
                OnPropertyChanged(nameof(CanInteract));
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
                OnPropertyChanged(nameof(CanInteract));
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool CanInteract => IsLoaded && !IsBusy;

    public CreatePostViewModel(PostService postService, AuthService authService)
    {
        _postService = postService;
        _authService = authService;
    }

    public async Task LoadAsync()
    {
        if (IsLoaded)
            return;

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            if (_authService.CurrentUser is null)
            {
                await Shell.Current.DisplayAlert(
                    "Unable to Create Post",
                    "You must be signed in to create a post.",
                    "OK");
                await Shell.Current.GoToAsync("..");
                return;
            }

            var categories = await _postService.GetCategoriesAsync();

            Categories.Clear();
            foreach (var category in categories)
                Categories.Add(category);

            IsLoaded = true;
        }
        catch (Exception)
        {
            ErrorMessage = "The post form could not be loaded. Please try again.";
            IsLoaded = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SavePostAsync()
    {
        if (!CanInteract)
            return;

        var title = (Title ?? string.Empty).Trim();
        var description = (Description ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(title))
        {
            ErrorMessage = "Enter a title for the post.";
            return;
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            ErrorMessage = "Enter a description for the post.";
            return;
        }

        if (ContentModeration.ContainsFilteredLanguage(title, description))
        {
            ErrorMessage = ContentModeration.PostRejectedMessage;
            return;
        }

        if (SelectedCategory is null)
        {
            ErrorMessage = "Select a category for the post.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var currentUserId = _authService.CurrentUser?.UserId ?? 0;
            var wasCreated = currentUserId > 0 &&
                await _postService.CreatePostAsync(
                    currentUserId,
                    title,
                    description,
                    SelectedCategory.CategoryId);

            if (!wasCreated)
            {
                ErrorMessage = "The post could not be created. Please sign in and try again.";
                return;
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception)
        {
            ErrorMessage = "The post could not be created. Please try again.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!IsBusy)
            await Shell.Current.GoToAsync("..");
    }
}
