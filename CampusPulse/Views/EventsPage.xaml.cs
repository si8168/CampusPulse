using CampusPulse.ViewModels;

namespace CampusPulse.Views;

public partial class EventsPage : ContentPage
{
	public EventsPage(EventsViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
	}

	protected override async void OnNavigatedTo(NavigatedToEventArgs args)
	{
		base.OnNavigatedTo(args);
		
		if (BindingContext is EventsViewModel viewModel)
		{
			await viewModel.LoadEventsCommand.ExecuteAsync(null);
		}
	}
}