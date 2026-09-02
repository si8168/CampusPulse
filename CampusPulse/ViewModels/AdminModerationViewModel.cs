using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace CampusPulse.ViewModels;

public partial class AdminModerationViewModel : ObservableObject, IQueryAttributable
{
	private readonly ModerationService _moderationService;
	private string _filterStatus = "";

	[ObservableProperty]
	private ObservableCollection<Report> reports = new();

	[ObservableProperty]
	private Report? selectedReport;

	[ObservableProperty]
	private bool isLoading;

	[ObservableProperty]
	private string searchQuery = string.Empty;

	[ObservableProperty]
	private string filterStatus = "All";

	[ObservableProperty]
	private bool isDetailViewVisible = false;

	[ObservableProperty]
	private string? selectedReportDetail;

	[ObservableProperty]
	private string? reportedContent;

	public AdminModerationViewModel(ModerationService moderationService)
	{
		_moderationService = moderationService;
	}

	public async void ApplyQueryAttributes(IDictionary<string, object> query)
	{
		if (query.ContainsKey("status"))
		{
			FilterStatus = query["status"].ToString() ?? "All";
		}

		await LoadReportsAsync();
	}

	[RelayCommand]
	public async Task LoadReportsAsync()
	{
		try
		{
			IsLoading = true;
			Reports.Clear();

			List<Report> reportList;

			if (FilterStatus == "All")
				reportList = await _moderationService.GetReportsAsync();
			else
				reportList = await _moderationService.GetReportsByStatusAsync(FilterStatus);

			foreach (var report in reportList)
			{
				Reports.Add(report);
			}
		}
		catch (Exception ex)
		{
			await Shell.Current.DisplayAlert("Error", $"Failed to load reports: {ex.Message}", "OK");
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	public async Task SearchReportsAsync()
	{
		try
		{
			IsLoading = true;
			Reports.Clear();

			List<Report> reportList;

			if (FilterStatus == "All")
				reportList = await _moderationService.GetReportsAsync();
			else
				reportList = await _moderationService.GetReportsByStatusAsync(FilterStatus);

			var filtered = reportList.Where(r =>
				r.Reason.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
				r.ReportedByUserId.ToString().Contains(SearchQuery) ||
				r.TargetType.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)
			).ToList();

			foreach (var report in filtered)
			{
				Reports.Add(report);
			}
		}
		catch (Exception ex)
		{
			await Shell.Current.DisplayAlert("Error", $"Search failed: {ex.Message}", "OK");
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	public async Task SelectReportAsync(Report report)
	{
		if (report == null) return;

		SelectedReport = report;
		SelectedReportDetail = $"Report #{report.ReportId}\n" +
			$"Content: {report.TargetType} #{report.TargetId}\n" +
			$"Reason: {report.Reason}\n" +
			$"Reported by User #{report.ReportedByUserId}\n" +
			$"Date: {report.CreatedDate:g}\n" +
			$"Status: {report.Status}";

		IsDetailViewVisible = true;
	}

	[RelayCommand]
	public async Task ResolveReportAsync()
	{
		if (SelectedReport == null) return;

		try
		{
			IsLoading = true;
			var success = await _moderationService.ResolveReportAsync(SelectedReport.ReportId);

			if (success)
			{
				await Shell.Current.DisplayAlert("Success", "Report marked as resolved", "OK");
				IsDetailViewVisible = false;
				await LoadReportsAsync();
			}
			else
			{
				await Shell.Current.DisplayAlert("Error", "Failed to resolve report", "OK");
			}
		}
		catch (Exception ex)
		{
			await Shell.Current.DisplayAlert("Error", $"Error: {ex.Message}", "OK");
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	public async Task DismissReportAsync()
	{
		if (SelectedReport == null) return;

		try
		{
			IsLoading = true;
			var success = await _moderationService.DismissReportAsync(SelectedReport.ReportId);

			if (success)
			{
				await Shell.Current.DisplayAlert("Success", "Report dismissed", "OK");
				IsDetailViewVisible = false;
				await LoadReportsAsync();
			}
			else
			{
				await Shell.Current.DisplayAlert("Error", "Failed to dismiss report", "OK");
			}
		}
		catch (Exception ex)
		{
			await Shell.Current.DisplayAlert("Error", $"Error: {ex.Message}", "OK");
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	public async Task HideContentAsync()
	{
		if (SelectedReport == null) return;

		bool confirm = await Shell.Current.DisplayAlert(
			"Hide Content",
			"Are you sure you want to hide this content?",
			"Yes",
			"No");

		if (!confirm) return;

		try
		{
			IsLoading = true;
			var success = await _moderationService.HideContentAsync(
				SelectedReport.TargetType,
				SelectedReport.TargetId);

			if (success)
			{
				await Shell.Current.DisplayAlert("Success", "Content has been hidden", "OK");
				IsDetailViewVisible = false;
				await LoadReportsAsync();
			}
			else
			{
				await Shell.Current.DisplayAlert("Error", "Failed to hide content", "OK");
			}
		}
		catch (Exception ex)
		{
			await Shell.Current.DisplayAlert("Error", $"Error: {ex.Message}", "OK");
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	public async Task ChangeFilterAsync(string status)
	{
		FilterStatus = status;
		await LoadReportsAsync();
	}

	[RelayCommand]
	public async Task CloseDetailViewAsync()
	{
		IsDetailViewVisible = false;
		SelectedReport = null;
	}

	[RelayCommand]
	public async Task RefreshAsync()
	{
		await LoadReportsAsync();
	}
}