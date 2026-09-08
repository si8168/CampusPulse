using CampusPulse.Models;
using CampusPulse.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CampusPulse.ViewModels;

public partial class EventDetailViewModel : ObservableObject, IQueryAttributable
{
	private readonly EventService _eventService;
	private int _currentUserId; // You'll need to get this from auth service

	[ObservableProperty]
	private Event? eventDetail;

	[ObservableProperty]
	private int attendance;

	[ObservableProperty]
	private int remainingCapacity;

	[ObservableProperty]
	private bool isUserRegistered;

	[ObservableProperty]
	private bool isLoading;

	[ObservableProperty]
	private string joinButtonText = "Join Event";

	[ObservableProperty]
	private Color joinButtonColor = Colors.Green;

	public EventDetailViewModel(EventService eventService)
	{
		_eventService = eventService;
	}

	public async void ApplyQueryAttributes(IDictionary<string, object> query)
	{
		if (query.ContainsKey("eventId") && int.TryParse(query["eventId"].ToString(), out int eventId))
		{
			await LoadEventDetailsAsync(eventId);
		}
	}

	private async Task LoadEventDetailsAsync(int eventId)
	{
		try
		{
			IsLoading = true;

			EventDetail = await _eventService.GetEventByIdAsync(eventId);
			if (EventDetail != null)
			{
				Attendance = await _eventService.GetEventAttendanceAsync(eventId);
				RemainingCapacity = await _eventService.GetEventRemainingCapacityAsync(eventId);
				IsUserRegistered = await _eventService.IsUserRegisteredAsync(eventId, _currentUserId);

				UpdateJoinButtonState();
			}
		}
		catch (Exception ex)
		{
			await Shell.Current.DisplayAlert("Error", $"Failed to load event details: {ex.Message}", "OK");
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	public async Task ToggleRegistrationAsync()
	{
		if (EventDetail == null) return;

		try
		{
			IsLoading = true;

			if (IsUserRegistered)
			{
				var success = await _eventService.LeaveEventAsync(EventDetail.EventId, _currentUserId);
				if (success)
				{
					IsUserRegistered = false;
					Attendance--;
					RemainingCapacity++;
					await Shell.Current.DisplayAlert("Success", "You've left the event", "OK");
				}
			}
			else
			{
				var success = await _eventService.JoinEventAsync(EventDetail.EventId, _currentUserId);
				if (success)
				{
					IsUserRegistered = true;
					Attendance++;
					RemainingCapacity--;
					await Shell.Current.DisplayAlert("Success", "You've joined the event", "OK");
				}
				else
				{
					if (RemainingCapacity <= 0)
						await Shell.Current.DisplayAlert("Full", "This event is at capacity", "OK");
					else
						await Shell.Current.DisplayAlert("Error", "Failed to join event", "OK");
				}
			}

			UpdateJoinButtonState();
		}
		catch (Exception ex)
		{
			await Shell.Current.DisplayAlert("Error", $"Failed to update registration: {ex.Message}", "OK");
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	public async Task GoBackAsync()
	{
		await Shell.Current.GoToAsync("..");
	}

	private void UpdateJoinButtonState()
	{
		if (IsUserRegistered)
		{
			JoinButtonText = "Leave Event";
			JoinButtonColor = Colors.Red;
		}
		else if (RemainingCapacity <= 0)
		{
			JoinButtonText = "Event Full";
			JoinButtonColor = Colors.Gray;
		}
		else
		{
			JoinButtonText = "Join Event";
			JoinButtonColor = Colors.Green;
		}
	}
}