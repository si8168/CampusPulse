using System.Collections.ObjectModel;
using System.Net.Http.Json;
using CampusPulse.Models;
using CampusPulse.Services;
using CampusPulse.Shared.Contracts;
using CampusPulse.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

/// <summary>Admin-only operations for reports, community content, and campus publishing via API.</summary>
public partial class AdminModerationViewModel : ObservableObject
{
    private readonly ModerationService _moderationService;
    private readonly HttpClient _httpClient;
    private readonly AuthService _authService;
    private readonly List<Report> _allReports = [];
    private readonly List<User> _allUsers = [];
    private readonly SemaphoreSlim _loadSemaphore = new(1, 1);

    public IReadOnlyList<string> ReportStatusFilters { get; } =
        ["All", Report.PendingStatus, "Resolved", "Dismissed"];

    public ObservableCollection<Report> Reports { get; } = [];
    public ObservableCollection<Post> Posts { get; } = [];
    public ObservableCollection<Comment> Comments { get; } = [];
    public ObservableCollection<User> Users { get; } = [];
    public ObservableCollection<Category> Categories { get; } = [];
    public ObservableCollection<Event> Events { get; } = [];

    [ObservableProperty] private bool hasAccess;
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private Report? selectedReport;
    [ObservableProperty] private string selectedReportStatus = "All";
    [ObservableProperty] private Post? selectedPost;
    [ObservableProperty] private Comment? selectedComment;
    [ObservableProperty] private User? selectedUser;
    [ObservableProperty] private string userSearchText = string.Empty;
    [ObservableProperty] private Category? selectedCategory;
    [ObservableProperty] private Event? selectedEvent;
    [ObservableProperty] private string newCategoryName = string.Empty;
    [ObservableProperty] private string newEventTitle = string.Empty;
    [ObservableProperty] private string newEventLocation = string.Empty;
    [ObservableProperty] private string newEventDescription = string.Empty;
    [ObservableProperty] private string announcementTitle = string.Empty;
    [ObservableProperty] private string announcementContent = string.Empty;

    public bool IsAccessDenied => !HasAccess;

    public string ReportsEmptyMessage => SelectedReportStatus == "All"
        ? "No reports found."
        : $"No {SelectedReportStatus.ToLowerInvariant()} reports found.";

    public AdminModerationViewModel(
        ModerationService moderationService,
        HttpClient httpClient,
        AuthService authService)
    {
        _moderationService = moderationService;
        _httpClient = httpClient;
        _authService = authService;
    }

    public async Task LoadAsync()
    {
        HasAccess = _authService.IsAdmin;
        OnPropertyChanged(nameof(IsAccessDenied));
        if (!HasAccess) return;

        await _loadSemaphore.WaitAsync();

        try
        {
            IsLoading = true;
            var selectedReportId = SelectedReport?.ReportId;
            var selectedUserId = SelectedUser?.UserId;

            var reports = await _moderationService.GetReportsAsync();
            _allReports.Clear();

            _allReports.AddRange(reports);

            // UPDATE: Fetch reports via API instead of local SQLite service
            var apiReports = await _httpClient.GetFromJsonAsync<List<Report>>("api/moderation/reports") ?? [];
            _allReports.AddRange(apiReports);

            ApplyReportFilter();
            SelectedReport = Reports.FirstOrDefault(report => report.ReportId == selectedReportId);

            var apiPosts = await _httpClient.GetFromJsonAsync<List<Post>>("api/posts") ?? [];
            await ReplaceAsync(Posts, apiPosts.OrderByDescending(post => post.CreatedDate));

            var apiComments = await _httpClient.GetFromJsonAsync<List<Comment>>("api/comments") ?? [];
            await ReplaceAsync(Comments, apiComments.OrderByDescending(comment => comment.CreatedDate));

            var apiUsers = await _httpClient.GetFromJsonAsync<List<User>>("api/users") ?? [];
            var uniqueUsers = apiUsers
                .GroupBy(user => user.UserId)
                .Select(group => group.First())
                .OrderBy(user => user.DisplayName)
                .ToList();
            _allUsers.Clear();
            _allUsers.AddRange(uniqueUsers);
            ApplyUserFilter();
            SelectedUser = Users.FirstOrDefault(user => user.UserId == selectedUserId);

            var apiCategories = await _httpClient.GetFromJsonAsync<List<Category>>("api/categories") ?? [];
            await ReplaceAsync(Categories, apiCategories.OrderBy(category => category.Name));

            var apiEvents = await _httpClient.GetFromJsonAsync<List<Event>>("api/events") ?? [];
            await ReplaceAsync(Events, apiEvents.OrderBy(eventItem => eventItem.EventDate));
        }
        catch (Exception exception)
        {
            await Shell.Current.DisplayAlert("Admin moderation", $"Unable to load administration data: {exception.Message}", "OK");
        }
        finally
        {
            IsLoading = false;
            _loadSemaphore.Release();
        }
    }

    partial void OnSelectedReportStatusChanged(string value)
    {
        ApplyReportFilter();
        OnPropertyChanged(nameof(ReportsEmptyMessage));
    }

    partial void OnUserSearchTextChanged(string value) => ApplyUserFilter();

    [RelayCommand] private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private async Task OpenReportTargetAsync(Report? report)
    {
        if (!CanManage() || report is null)
            return;

        SelectedReport = report;
        var postId = report.TargetId;
        int? commentId = null;

        if (report.TargetType == Report.CommentTargetType)
        {
            var apiComments = await _httpClient.GetFromJsonAsync<List<Comment>>("api/comments") ?? [];
            var comment = apiComments.FirstOrDefault(c => c.CommentId == report.TargetId);
            if (comment is null)
            {
                await Shell.Current.DisplayAlert("Reported content unavailable", "The reported comment no longer exists.", "OK");
                return;
            }

            postId = comment.PostId;
            commentId = comment.CommentId;
        }
        else if (report.TargetType != Report.PostTargetType)
        {
            await Shell.Current.DisplayAlert("Reported content unavailable", "This report does not point to a post or comment.", "OK");
            return;
        }

        var apiPosts = await _httpClient.GetFromJsonAsync<List<Post>>("api/posts") ?? [];
        if (!apiPosts.Any(p => p.PostId == postId))
        {
            await Shell.Current.DisplayAlert("Reported content unavailable", "The post containing the reported content no longer exists.", "OK");
            return;
        }

        var route = $"{nameof(PostDetailPage)}?postId={postId}";
        if (commentId.HasValue)
            route += $"&commentId={commentId.Value}";

        await Shell.Current.GoToAsync(route);
    }

    // UPDATE: All commands below now use HttpClient to talk to the backend
    [RelayCommand]
    private async Task ResolveReportAsync()
    {
        if (!CanManage() || SelectedReport is null) return;
        await _httpClient.PutAsync($"api/moderation/reports/{SelectedReport.ReportId}/resolve", null);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DismissReportAsync()
    {
        if (!CanManage() || SelectedReport is null) return;
        await _httpClient.PutAsync($"api/moderation/reports/{SelectedReport.ReportId}/dismiss", null);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task RemoveReportedContentAsync()
    {
        if (!CanManage() || SelectedReport is null) return;
        await _httpClient.DeleteAsync($"api/moderation/content/{SelectedReport.TargetType}/{SelectedReport.TargetId}");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task RemovePostAsync()
    {
        if (!CanManage() || SelectedPost is null) return;
        await _httpClient.DeleteAsync($"api/moderation/content/Post/{SelectedPost.PostId}");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task RemoveCommentAsync()
    {
        if (!CanManage() || SelectedComment is null) return;
        await _httpClient.DeleteAsync($"api/moderation/content/Comment/{SelectedComment.CommentId}");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeactivateUserAsync()
    {
        if (!CanManage() || SelectedUser is null || SelectedUser.UserId == _authService.CurrentUser?.UserId) return;
        SelectedUser.IsActive = false;
        await UpdateUserModerationStatusAsync(SelectedUser);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ToggleRestrictionAsync()
    {
        if (!CanManage() || SelectedUser is null || SelectedUser.UserId == _authService.CurrentUser?.UserId) return;
        SelectedUser.IsRestricted = !SelectedUser.IsRestricted;
        await UpdateUserModerationStatusAsync(SelectedUser);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task AddCategoryAsync()
    {
        if (!CanManage() || string.IsNullOrWhiteSpace(NewCategoryName)) return;
        var name = NewCategoryName.Trim();
        var apiCategories = await _httpClient.GetFromJsonAsync<List<Category>>("api/categories") ?? [];
        if (apiCategories.Any(category => string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase))) return;

        await _httpClient.PostAsJsonAsync("api/categories", new Category { Name = name });
        NewCategoryName = string.Empty;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteCategoryAsync()
    {
        if (!CanManage() || SelectedCategory is null) return;
        var apiPosts = await _httpClient.GetFromJsonAsync<List<Post>>("api/posts") ?? [];
        if (apiPosts.Any(post => post.CategoryId == SelectedCategory.CategoryId))
        {
            await Shell.Current.DisplayAlert("Category in use", "Move or remove its posts before deleting this category.", "OK");
            return;
        }
        await _httpClient.DeleteAsync($"api/categories/{SelectedCategory.CategoryId}");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task AddEventAsync()
    {
        if (!CanManage() || string.IsNullOrWhiteSpace(NewEventTitle)) return;
        var newEvent = new Event
        {
            Title = NewEventTitle.Trim(),
            Location = NewEventLocation.Trim(),
            Description = NewEventDescription.Trim(),
            EventDate = DateTime.UtcNow.AddDays(7),
            CreatedDate = DateTime.UtcNow,
            CreatedByUserId = _authService.CurrentUser!.UserId
        };
        await _httpClient.PostAsJsonAsync("api/events", newEvent);
        NewEventTitle = NewEventLocation = NewEventDescription = string.Empty;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteEventAsync()
    {
        if (!CanManage() || SelectedEvent is null) return;
        await _httpClient.DeleteAsync($"api/events/{SelectedEvent.EventId}");
        await LoadAsync();
    }

    private bool CanManage() => HasAccess && _authService.IsAdmin;

    private async Task UpdateUserModerationStatusAsync(User user)
    {
        var request = new UpdateUserModerationRequest
        {
            IsActive = user.IsActive,
            IsRestricted = user.IsRestricted
        };

        var response = await _httpClient.PutAsJsonAsync($"api/users/{user.UserId}", request);
        response.EnsureSuccessStatusCode();
    }

    private void ApplyReportFilter()
    {
        var filteredReports = SelectedReportStatus == "All"
            ? _allReports
            : _allReports.Where(report =>
                string.Equals(report.Status, SelectedReportStatus, StringComparison.OrdinalIgnoreCase));

        Reports.Clear();
        foreach (var report in filteredReports)
            Reports.Add(report);

        if (SelectedReport is not null && !Reports.Contains(SelectedReport))
            SelectedReport = null;
    }

    private void ApplyUserFilter()
    {
        var query = UserSearchText.Trim();
        var filteredUsers = string.IsNullOrEmpty(query)
            ? _allUsers
            : _allUsers.Where(user =>
                user.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                user.Email.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                user.Role.Contains(query, StringComparison.OrdinalIgnoreCase));

        Users.Clear();
        foreach (var user in filteredUsers)
            Users.Add(user);

        if (SelectedUser is not null && !Users.Contains(SelectedUser))
            SelectedUser = null;
    }

    private static Task ReplaceAsync<T>(ObservableCollection<T> destination, IEnumerable<T> values)
    {
        destination.Clear();
        foreach (var value in values) destination.Add(value);
        return Task.CompletedTask;
    }
}
