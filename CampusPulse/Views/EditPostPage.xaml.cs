using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class EditPostPage : ContentPage, IQueryAttributable
{
    private readonly EditPostViewModel _viewModel;

    public EditPostPage(EditPostViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        _viewModel.ApplyQueryAttributes(query);
}
