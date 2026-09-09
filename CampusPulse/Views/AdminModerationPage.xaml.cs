using CampusPulse.Models;
using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class AdminModerationPage : ContentPage
{
    private readonly AdminModerationViewModel _viewModel;
    private int? _lastTappedReportId;

    public AdminModerationPage(AdminModerationViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private async void OnReportTapped(object sender, TappedEventArgs e)
    {
        var report = e.Parameter as Report
            ?? (sender as TapGestureRecognizer)?.CommandParameter as Report
            ?? (sender as BindableObject)?.BindingContext as Report;

        if (report is null)
            return;

        if (_lastTappedReportId != report.ReportId)
        {
            _lastTappedReportId = report.ReportId;
            _viewModel.SelectedReport = report;
            return;
        }

        await _viewModel.OpenReportTargetCommand.ExecuteAsync(report);
    }
}
