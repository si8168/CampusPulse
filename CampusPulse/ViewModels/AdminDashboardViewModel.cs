using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace CampusPulse.ViewModels;

public partial class AdminDashboardViewModel : ObservableObject
{
	private readonly ModerationService _moderationService;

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

	public AdminDashboardViewModel(ModerationService moderationService)
	{
		_moderationService = moderationService;
	}

	[RelayCommand]
	public async Task LoadDashboardAsync()
	{
		try
		{
			IsLoading = true;

			Metrics = await _moderationService.GetDashboardMetricsAsync();

			if (Metrics != null)
			{
				TotalReports = Metrics.TotalReports;
				PendingReports = Metrics.PendingReports;
				ResolvedReports = Metrics.ResolvedReports;
				DismissedReports = Metrics.DismissedReports;

				// Update content type distribution
				ReportsByContentType.Clear();
				foreach (var item in Metrics.ReportsByContentType)
				{
					ReportsByContentType.Add(item);
				}

				// Update top report reasons
				TopReportReasons.Clear();
				foreach (var item in Metrics.TopReportReasons)
				{
					TopReportReasons.Add(item);
				}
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
	public async Task NavigateToPendingReportsAsync()
	{
		await Shell.Current.GoToAsync("adminmoderation?status=Pending");
	}

	[RelayCommand]
	public async Task NavigateToAllReportsAsync()
	{
		await Shell.Current.GoToAsync("adminmoderation");
	}

	[RelayCommand]
	public async Task RefreshAsync()
	{
		await LoadDashboardAsync();
	}
}