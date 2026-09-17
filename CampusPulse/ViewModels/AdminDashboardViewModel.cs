using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Net.Http.Json;

namespace CampusPulse.ViewModels;

public partial class AdminDashboardViewModel : ObservableObject
{
    private readonly HttpClient _httpClient;
    private readonly AuthService _authService;

    [ObservableProperty]
    private ModerationDashboardMetrics? metrics;

    [ObservableProperty]
    private int totalReports;

    [ObservableProperty]
    private int pendingReports;

    [ObservableProperty]
    private int resolvedReports;

    [ObservableProperty]
    private int dismissedReports;

    [ObservableProperty]
    private ObservableCollection<KeyValuePair<string, int>> reportsByContentType = new();

    [ObservableProperty]
    private ObservableCollection<KeyValuePair<string, int>> topReportReasons = new();

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string selectedDateRange = "All Time";

    public AdminDashboardViewModel(HttpClient httpClient, AuthService authService)
    {
        _httpClient = httpClient;
        _authService = authService;
    }

    [RelayCommand]
    public async Task LoadDashboardAsync()
    {
        if (!_authService.IsAdmin)
        {
            await Shell.Current.DisplayAlert("Admin access required", "Please sign in with an administrator account.", "OK");
            return;
        }
        try
        {
            IsLoading = true;

            // Fetch reports directly from the live API
            var apiReports = await _httpClient.GetFromJsonAsync<List<Report>>("api/moderation/reports") ?? [];

            // Dynamically calculate the metrics for the dashboard
            TotalReports = apiReports.Count;
            PendingReports = apiReports.Count(r => r.Status == "Pending");
            ResolvedReports = apiReports.Count(r => r.Status == "Resolved");
            DismissedReports = apiReports.Count(r => r.Status == "Dismissed");

            // Update content type distribution
            ReportsByContentType.Clear();
            var groupedByType = apiReports.GroupBy(r => r.TargetType);
            foreach (var group in groupedByType)
            {
                ReportsByContentType.Add(new KeyValuePair<string, int>(group.Key, group.Count()));
            }

            // Update top report reasons
            TopReportReasons.Clear();
            var topReasons = apiReports
                .GroupBy(r => r.Reason)
                .OrderByDescending(g => g.Count())
                .Take(5);

            foreach (var group in topReasons)
            {
                TopReportReasons.Add(new KeyValuePair<string, int>(group.Key, group.Count()));
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", $"Failed to load dashboard: {ex.Message}", "OK");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public async Task NavigateToReportsAsync()
    {
        await Shell.Current.GoToAsync("adminmoderation");
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        await LoadDashboardAsync();
    }
}