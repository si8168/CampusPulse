using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class ReportPostPage : ContentPage, IQueryAttributable
{
    private readonly ReportPostViewModel _viewModel;

    public ReportPostPage(ReportPostViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        _viewModel.ApplyQueryAttributes(query);
}
