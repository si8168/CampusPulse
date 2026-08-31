using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class EventDetailPage : ContentView
{
	public EventDetailPage(EventDetailViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}
}