using System.Collections.ObjectModel;
using CampusPulse.Models;
using CampusPulse.Services;
using CampusPulse.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

/// <summary>Admin-only operations for reports, community content, and campus publishing.</summary>
public partial class AdminModerationViewModel : ObservableObject
{
    private readonly AppDatabase _appDatabase;
    private readonly ModerationService _moderationService;
    private readonly AuthService _authService;
    private readonly List<Report> _allReports = [];
    private readonly List<User> _allUsers = [];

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

    public AdminModerationViewModel(AppDatabase appDatabase, ModerationService moderationService, AuthService authService)
    {
        _appDatabase = appDatabase;
        _moderationService = moderationService;
        _authService = authService;
    }

    public async Task LoadAsync()
    {
        HasAccess = _authService.IsAdmin;
        OnPropertyChanged(nameof(IsAccessDenied));
        if (!HasAccess) return;

        var selectedReportId = SelectedReport?.ReportId;
        var selectedUserId = SelectedUser?.UserId;

        try
        {
            IsLoading = true;
            var database = await _appDatabase.GetConnectionAsync();
            _allReports.Clear();
            _allReports.AddRange(await _moderationService.GetReportsAsync());
            ApplyReportFilter();
            SelectedReport = Reports.FirstOrDefault(report => report.ReportId == selectedReportId);
            await ReplaceAsync(Posts, await database.Table<Post>().OrderByDescending(post => post.CreatedDate).ToListAsync());
            await ReplaceAsync(Comments, await database.Table<Comment>().OrderByDescending(comment => comment.CreatedDate).ToListAsync());
            _allUsers.Clear();
            _allUsers.AddRange(await database.Table<User>().OrderBy(user => user.DisplayName).ToListAsync());
            ApplyUserFilter();
            SelectedUser = Users.FirstOrDefault(user => user.UserId == selectedUserId);
            await ReplaceAsync(Categories, await database.Table<Category>().OrderBy(category => category.Name).ToListAsync());
            await ReplaceAsync(Events, await database.Table<Event>().OrderBy(eventItem => eventItem.EventDate).ToListAsync());
        }
        catch (Exception exception)
        {
            await Shell.Current.DisplayAlert("Admin moderation", $"Unable to load administration data: {exception.Message}", "OK");
        }
        finally { IsLoading = false; }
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
        var database = await _appDatabase.GetConnectionAsync();
        var postId = report.TargetId;
        int? commentId = null;

        if (report.TargetType == Report.CommentTargetType)
        {
            var comment = await database.FindAsync<Comment>(report.TargetId);
            if (comment is null)
            {
                await Shell.Current.DisplayAlert(
                    "Reported content unavailable",
                    "The reported comment no longer exists.",
                    "OK");
                return;
            }

            postId = comment.PostId;
            commentId = comment.CommentId;
        }
        else if (report.TargetType != Report.PostTargetType)
        {
            await Shell.Current.DisplayAlert(
                "Reported content unavailable",
                "This report does not point to a post or comment.",
                "OK");
            return;
        }

        if (await database.FindAsync<Post>(postId) is null)
        {
            await Shell.Current.DisplayAlert(
                "Reported content unavailable",
                "The post containing the reported content no longer exists.",
                "OK");
            return;
        }

        var route = $"{nameof(PostDetailPage)}?postId={postId}";
        if (commentId.HasValue)
            route += $"&commentId={commentId.Value}";

        await Shell.Current.GoToAsync(route);
    }

    [RelayCommand] private async Task ResolveReportAsync()
    {
        if (!CanManage() || SelectedReport is null) return;
        await _moderationService.ResolveReportAsync(SelectedReport.ReportId);
        await LoadAsync();
    }

    [RelayCommand] private async Task DismissReportAsync()
    {
        if (!CanManage() || SelectedReport is null) return;
        await _moderationService.DismissReportAsync(SelectedReport.ReportId);
        await LoadAsync();
    }

    [RelayCommand] private async Task RemoveReportedContentAsync()
    {
        if (!CanManage() || SelectedReport is null) return;
        if (await _moderationService.HideContentAsync(SelectedReport.TargetType, SelectedReport.TargetId))
            await LoadAsync();
    }

    [RelayCommand] private async Task RemovePostAsync()
    {
        if (!CanManage() || SelectedPost is null) return;
        await _moderationService.HideContentAsync("Post", SelectedPost.PostId);
        await LoadAsync();
    }

    [RelayCommand] private async Task RemoveCommentAsync()
    {
        if (!CanManage() || SelectedComment is null) return;
        await _moderationService.HideContentAsync("Comment", SelectedComment.CommentId);
        await LoadAsync();
    }

    [RelayCommand] private async Task DeactivateUserAsync()
    {
        if (!CanManage() || SelectedUser is null || SelectedUser.UserId == _authService.CurrentUser?.UserId) return;
        var database = await _appDatabase.GetConnectionAsync();
        SelectedUser.IsActive = false;
        await database.UpdateAsync(SelectedUser);
        await LoadAsync();
    }

    [RelayCommand] private async Task ToggleRestrictionAsync()
    {
        if (!CanManage() || SelectedUser is null || SelectedUser.UserId == _authService.CurrentUser?.UserId) return;
        var database = await _appDatabase.GetConnectionAsync();
        SelectedUser.IsRestricted = !SelectedUser.IsRestricted;
        await database.UpdateAsync(SelectedUser);
        await LoadAsync();
    }

    [RelayCommand] private async Task AddCategoryAsync()
    {
        if (!CanManage() || string.IsNullOrWhiteSpace(NewCategoryName)) return;
        var database = await _appDatabase.GetConnectionAsync();
        var name = NewCategoryName.Trim();
        if (await database.Table<Category>().CountAsync(category => category.Name == name) != 0) return;
        await database.InsertAsync(new Category { Name = name });
        NewCategoryName = string.Empty;
        await LoadAsync();
    }

    [RelayCommand] private async Task DeleteCategoryAsync()
    {
        if (!CanManage() || SelectedCategory is null) return;
        var database = await _appDatabase.GetConnectionAsync();
        if (await database.Table<Post>().CountAsync(post => post.CategoryId == SelectedCategory.CategoryId) != 0)
        {
            await Shell.Current.DisplayAlert("Category in use", "Move or remove its posts before deleting this category.", "OK");
            return;
        }
        await database.DeleteAsync(SelectedCategory);
        await LoadAsync();
    }

    [RelayCommand] private async Task AddEventAsync()
    {
        if (!CanManage() || string.IsNullOrWhiteSpace(NewEventTitle)) return;
        var database = await _appDatabase.GetConnectionAsync();
        await database.InsertAsync(new Event
        {
            Title = NewEventTitle.Trim(), Location = NewEventLocation.Trim(), Description = NewEventDescription.Trim(),
            EventDate = DateTime.UtcNow, CreatedDate = DateTime.UtcNow, CreatedByUserId = _authService.CurrentUser!.UserId
        });
        NewEventTitle = NewEventLocation = NewEventDescription = string.Empty;
        await LoadAsync();
    }

    [RelayCommand] private async Task DeleteEventAsync()
    {
        if (!CanManage() || SelectedEvent is null) return;
        var database = await _appDatabase.GetConnectionAsync();
        await database.DeleteAsync(SelectedEvent);
        await LoadAsync();
    }

    [RelayCommand] private async Task PublishAnnouncementAsync()
    {
        if (!CanManage() || string.IsNullOrWhiteSpace(AnnouncementTitle) || string.IsNullOrWhiteSpace(AnnouncementContent)) return;
        var database = await _appDatabase.GetConnectionAsync();
        var category = await database.Table<Category>().FirstOrDefaultAsync(item => item.Name == "Campus Announcements");
        if (category is null)
        {
            category = new Category { Name = "Campus Announcements" };
            await database.InsertAsync(category);
        }
        var now = DateTime.UtcNow;
        await database.InsertAsync(new Post { UserId = _authService.CurrentUser!.UserId, CategoryId = category.CategoryId, Title = AnnouncementTitle.Trim(), Content = AnnouncementContent.Trim(), CreatedDate = now, UpdatedDate = now });
        AnnouncementTitle = AnnouncementContent = string.Empty;
        await LoadAsync();
    }

    private bool CanManage() => HasAccess && _authService.IsAdmin;

    private void ApplyReportFilter()
    {
        var filteredReports = SelectedReportStatus == "All"
            ? _allReports
            : _allReports.Where(report =>
                string.Equals(
                    report.Status,
                    SelectedReportStatus,
                    StringComparison.OrdinalIgnoreCase));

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
