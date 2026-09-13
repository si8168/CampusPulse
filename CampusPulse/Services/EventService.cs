using System.Net.Http.Json;
using CampusPulse.Models;

namespace CampusPulse.Services;

public class EventService
{
    private readonly HttpClient _httpClient;
    private const int DefaultEventCapacity = 50;

    public EventService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<(bool Success, string Message)> CreateEventAsync(string title, string description, string location, DateTime eventDate)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(location))
            return (false, "Title and location are required.");

        var newEvent = new Event
        {
            Title = title,
            Description = description,
            Location = location,
            EventDate = eventDate,
            CreatedDate = DateTime.UtcNow
        };

        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/events", newEvent);
            return response.IsSuccessStatusCode
                ? (true, "Event created successfully.")
                : (false, "The event could not be created.");
        }
        catch (Exception ex)
        {
            return (false, $"Connection error: {ex.Message}");
        }
    }

    public async Task<List<Event>> GetAllEventsAsync()
    {
        try
        {
            var events = await _httpClient.GetFromJsonAsync<List<Event>>("api/events");
            return events ?? new List<Event>();
        }
        catch
        {
            return new List<Event>();
        }
    }

    public async Task<Event?> GetEventByIdAsync(int eventId)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<Event>($"api/events/{eventId}");
        }
        catch
        {
            return null;
        }
    }

    public async Task<List<Event>> GetEventsByUserAsync(int userId)
    {
        try
        {
            var events = await _httpClient.GetFromJsonAsync<List<Event>>($"api/events/user/{userId}");
            return events ?? new List<Event>();
        }
        catch
        {
            return new List<Event>();
        }
    }

    public async Task<bool> JoinEventAsync(int eventId, int userId)
    {
        try
        {
            var response = await _httpClient.PostAsync($"api/events/{eventId}/join?userId={userId}", null);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> LeaveEventAsync(int eventId, int userId)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"api/events/{eventId}/leave?userId={userId}");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> CanJoinEventAsync(int eventId)
    {
        try
        {
            var count = await _httpClient.GetFromJsonAsync<int>($"api/events/{eventId}/attendance");
            return count < DefaultEventCapacity;
        }
        catch
        {
            return true;
        }
    }

    public async Task<int> GetEventAttendanceAsync(int eventId)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<int>($"api/events/{eventId}/attendance");
        }
        catch
        {
            return 0;
        }
    }

    public async Task<int> GetEventRemainingCapacityAsync(int eventId)
    {
        var attendance = await GetEventAttendanceAsync(eventId);
        return Math.Max(0, DefaultEventCapacity - attendance);
    }

    public async Task<List<EventRegistration>> GetEventRegistrationsAsync(int eventId)
    {
        try
        {
            var regs = await _httpClient.GetFromJsonAsync<List<EventRegistration>>($"api/events/{eventId}/registrations");
            return regs ?? new List<EventRegistration>();
        }
        catch
        {
            return new List<EventRegistration>();
        }
    }

    public async Task<bool> IsUserRegisteredAsync(int eventId, int userId)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<bool>($"api/events/{eventId}/registered?userId={userId}");
        }
        catch
        {
            return false;
        }
    }
}