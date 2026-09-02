using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class EventDetailPage : ContentPage
{
	public EventDetailPage(EventDetailViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}
}