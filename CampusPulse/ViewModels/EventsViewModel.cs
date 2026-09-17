using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace CampusPulse.ViewModels;

public partial class EventsViewModel : ObservableObject
{
	private readonly EventService _eventService;

	[ObservableProperty]
	private ObservableCollection<Event> events = new();

	[ObservableProperty]
	private bool isLoading;

	[ObservableProperty]
	private string searchQuery = string.Empty;

	[ObservableProperty]
	private Event? selectedEvent;

	public EventsViewModel(EventService eventService)
	{
		_eventService = eventService;
	}

	[RelayCommand]
	public async Task LoadEventsAsync()
	{
		try
		{
			IsLoading = true;
			var eventList = await _eventService.GetAllEventsAsync();
			Events.Clear();

			foreach (var evt in eventList)
			{
				Events.Add(evt);
			}
		}
		catch (Exception ex)
		{
			await Shell.Current.DisplayAlert("Error", $"Failed to load events: {ex.Message}", "OK");
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	public async Task SearchEventsAsync()
	{
		try
		{
			IsLoading = true;
			var allEvents = await _eventService.GetAllEventsAsync();

			Events.Clear();

			var filtered = allEvents.Where(e =>
				e.Title.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
				e.Description.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
				e.Location.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)
			).ToList();

			foreach (var evt in filtered)
			{
				Events.Add(evt);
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
	public async Task SelectEventAsync(Event evt)
	{
		if (evt == null) return;

		SelectedEvent = evt;
		await Shell.Current.GoToAsync($"eventdetail?eventId={evt.EventId}");
	}

	[RelayCommand]
	public async Task RefreshAsync()
	{
		await LoadEventsAsync();
	}
}