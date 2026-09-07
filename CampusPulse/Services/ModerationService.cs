using CampusPulse.Models;
using SQLite;

namespace CampusPulse.Services;

/// Manages content moderation, reporting, and review workflows.
public class ModerationService
{
	private readonly AppDatabase _appDatabase;

	public ModerationService(AppDatabase appDatabase)
	{
		_appDatabase = appDatabase;
	}

	private Task<SQLiteAsyncConnection> GetDatabaseAsync() => _appDatabase.GetConnectionAsync();

	#region Reporting

	/// Creates a new report for flagged content.
	public async Task<int> CreateReportAsync(int reportedByUserId, string targetType, int targetId, string reason)
	{
		var database = await GetDatabaseAsync();
		if (string.IsNullOrWhiteSpace(reason))
			throw new ArgumentException("Report reason cannot be empty.", nameof(reason));

		if (!IsValidTargetType(targetType))
			throw new ArgumentException($"Invalid target type: {targetType}", nameof(targetType));

		// Check for duplicate reports from same user on same content
		var existingReport = await database.Table<Report>()
			.FirstOrDefaultAsync(r =>
				r.ReportedByUserId == reportedByUserId &&
				r.TargetType == targetType &&
				r.TargetId == targetId &&
				r.Status == "Pending");

		if (existingReport != null)
			return existingReport.ReportId; // Return existing report ID

		var report = new Report
		{
			ReportedByUserId = reportedByUserId,
			TargetType = targetType,
			TargetId = targetId,
			Reason = reason,
			Status = "Pending",
			CreatedDate = DateTime.UtcNow
		};

		await database.InsertAsync(report);
		return report.ReportId;
	}

	/// Retrieves all reports with optional filtering.
	public async Task<List<Report>> GetReportsAsync(string? status = null)
	{
		var database = await GetDatabaseAsync();
		var query = database.Table<Report>();

		if (!string.IsNullOrEmpty(status))
			query = query.Where(r => r.Status == status);

		return await query
			.OrderByDescending(r => r.CreatedDate)
			.ToListAsync();
	}

	/// Retrieves reports by status.
	public async Task<List<Report>> GetReportsByStatusAsync(string status)
	{
		var database = await GetDatabaseAsync();
		return await database.Table<Report>()
			.Where(r => r.Status == status)
			.OrderByDescending(r => r.CreatedDate)
			.ToListAsync();
	}

	/// Retrieves reports for a specific content item.
	public async Task<List<Report>> GetReportsForContentAsync(string targetType, int targetId)
	{
		var database = await GetDatabaseAsync();
		return await database.Table<Report>()
			.Where(r => r.TargetType == targetType && r.TargetId == targetId)
			.OrderByDescending(r => r.CreatedDate)
			.ToListAsync();
	}

	/// Gets a specific report by ID.
	public async Task<Report?> GetReportByIdAsync(int reportId)
	{
		var database = await GetDatabaseAsync();
		return await database.Table<Report>()
			.FirstOrDefaultAsync(r => r.ReportId == reportId);
	}

	#endregion

	#region Report Management

	/// Updates the status of a report (Pending, Resolved, Dismissed).
	public async Task<bool> UpdateReportStatusAsync(int reportId, string newStatus)
	{
		if (!IsValidStatus(newStatus))
			throw new ArgumentException($"Invalid status: {newStatus}", nameof(newStatus));

		var report = await GetReportByIdAsync(reportId);
		if (report == null)
			return false;

		report.Status = newStatus;
		var database = await GetDatabaseAsync();
		await database.UpdateAsync(report);
		return true;
	}

	/// Marks a report as resolved after taking action.
	public async Task<bool> ResolveReportAsync(int reportId)
	{
		return await UpdateReportStatusAsync(reportId, "Resolved");
	}

	/// Dismisses a report if no action is needed.
	public async Task<bool> DismissReportAsync(int reportId)
	{
		return await UpdateReportStatusAsync(reportId, "Dismissed");
	}

	/// Hides a post due to violations.
	public async Task<bool> HideContentAsync(string targetType, int targetId)
	{
		var database = await GetDatabaseAsync();
		if (targetType == "Post")
		{
			var post = await database.Table<Post>()
				.FirstOrDefaultAsync(p => p.PostId == targetId);

			if (post == null)
				return false;

			post.IsHidden = true;
			await database.UpdateAsync(post);

			// Resolve all reports for this content
			var reports = await GetReportsForContentAsync("Post", targetId);
			foreach (var report in reports.Where(r => r.Status == "Pending"))
			{
				await ResolveReportAsync(report.ReportId);
			}

			return true;
		}

		if (targetType == "Comment")
		{
			var comment = await database.Table<Comment>()
				.FirstOrDefaultAsync(c => c.CommentId == targetId);
			if (comment == null) return false;

			await database.DeleteAsync(comment);
			foreach (var report in (await GetReportsForContentAsync("Comment", targetId)).Where(r => r.Status == "Pending"))
				await ResolveReportAsync(report.ReportId);
			return true;
		}

		return false;
	}

	/// Unhides previously hidden content.
	public async Task<bool> UnhideContentAsync(string targetType, int targetId)
	{
		var database = await GetDatabaseAsync();
		if (targetType == "Post")
		{
			var post = await database.Table<Post>()
				.FirstOrDefaultAsync(p => p.PostId == targetId);

			if (post == null)
				return false;

			post.IsHidden = false;
			await database.UpdateAsync(post);
			return true;
		}

		return false;
	}

	#endregion

	#region Metrics & Dashboard

	/// Gets total count of reports by status.
	public async Task<Dictionary<string, int>> GetReportCountsByStatusAsync()
	{
		var reports = await GetReportsAsync();
		return reports
			.GroupBy(r => r.Status)
			.ToDictionary(g => g.Key, g => g.Count());
	}

	/// Gets the count of pending reports.
	public async Task<int> GetPendingReportCountAsync()
	{
		var database = await GetDatabaseAsync();
		return await database.Table<Report>()
			.CountAsync(r => r.Status == "Pending");
	}

	/// Gets the count of resolved reports.
	public async Task<int> GetResolvedReportCountAsync()
	{
		var database = await GetDatabaseAsync();
		return await database.Table<Report>()
			.CountAsync(r => r.Status == "Resolved");
	}

	/// Gets reports grouped by content type.
	public async Task<Dictionary<string, int>> GetReportsByContentTypeAsync()
	{
		var reports = await GetReportsAsync();
		return reports
			.GroupBy(r => r.TargetType)
			.ToDictionary(g => g.Key, g => g.Count());
	}

	/// Gets the most common report reasons.
	public async Task<List<KeyValuePair<string, int>>> GetTopReportReasonsAsync(int topCount = 5)
	{
		var reports = await GetReportsAsync();
		return reports
			.GroupBy(r => r.Reason)
			.OrderByDescending(g => g.Count())
			.Take(topCount)
			.Select(g => new KeyValuePair<string, int>(g.Key, g.Count()))
			.ToList();
	}

	/// Gets reports created within a specific date range.
	public async Task<List<Report>> GetReportsInDateRangeAsync(DateTime startDate, DateTime endDate)
	{
		var database = await GetDatabaseAsync();
		return await database.Table<Report>()
			.Where(r => r.CreatedDate >= startDate && r.CreatedDate <= endDate)
			.OrderByDescending(r => r.CreatedDate)
			.ToListAsync();
	}

	/// Gets users with the most reports filed against them.
	public async Task<List<KeyValuePair<int, int>>> GetMostReportedUsersAsync(int topCount = 10)
	{
		var reports = await GetReportsAsync();
		return reports
			.GroupBy(r => r.ReportedByUserId)
			.OrderByDescending(g => g.Count())
			.Take(topCount)
			.Select(g => new KeyValuePair<int, int>(g.Key, g.Count()))
			.ToList();
	}

	/// Gets dashboard metrics for admin overview.
	public async Task<ModerationDashboardMetrics> GetDashboardMetricsAsync()
	{
		var allReports = await GetReportsAsync();
		var pendingCount = await GetPendingReportCountAsync();
		var resolvedCount = await GetResolvedReportCountAsync();
		var countsByStatus = await GetReportCountsByStatusAsync();
		var countsByType = await GetReportsByContentTypeAsync();
		var topReasons = await GetTopReportReasonsAsync(5);

		return new ModerationDashboardMetrics
		{
			TotalReports = allReports.Count,
			PendingReports = pendingCount,
			ResolvedReports = resolvedCount,
			DismissedReports = countsByStatus.ContainsKey("Dismissed") ? countsByStatus["Dismissed"] : 0,
			ReportsByStatus = countsByStatus,
			ReportsByContentType = countsByType,
			TopReportReasons = topReasons,
			RecentReports = allReports.Take(10).ToList()
		};
	}

	#endregion

	#region Validation Helpers

	/// Validates if the target type is supported.
	private static bool IsValidTargetType(string targetType)
	{
		return targetType switch
		{
			"Post" or "Comment" or "User" => true,
			_ => false
		};
	}

	/// <summary>
	/// Validates if the status is valid.
	/// </summary>
	private static bool IsValidStatus(string status)
	{
		return status switch
		{
			"Pending" or "Resolved" or "Dismissed" => true,
			_ => false
		};
	}

	#endregion
}

/// Data transfer object for dashboard metrics.
public class ModerationDashboardMetrics
{
	public int TotalReports { get; set; }
	public int PendingReports { get; set; }
	public int ResolvedReports { get; set; }
	public int DismissedReports { get; set; }
	public Dictionary<string, int> ReportsByStatus { get; set; } = new();
	public Dictionary<string, int> ReportsByContentType { get; set; } = new();
	public List<KeyValuePair<string, int>> TopReportReasons { get; set; } = new();
	public List<Report> RecentReports { get; set; } = new();
}
