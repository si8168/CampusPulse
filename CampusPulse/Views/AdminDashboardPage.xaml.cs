using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class AdminDashboardPage : ContentPage
{
	public AdminDashboardPage(AdminDashboardViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		
		if (BindingContext is AdminDashboardViewModel viewModel)
		{
			await viewModel.LoadDashboardCommand.ExecuteAsync(null);
		}
	}
}