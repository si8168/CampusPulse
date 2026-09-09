using CampusPulse.Models;
using SQLite;

namespace CampusPulse.Services;

public class EventService
{
    private readonly AppDatabase _appDatabase;
    private const int DefaultEventCapacity = 50;

    public EventService(AppDatabase appDatabase)
    {
        _appDatabase = appDatabase;
    }

    public async Task<(bool Success, string Message)> CreateEventAsync(string title, string description, string location, DateTime eventDate)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(location))
            return (false, "Title and location are required.");

        var db = await _appDatabase.GetConnectionAsync();

        var newEvent = new Event
        {
            Title = title,
            Description = description,
            Location = location,
            EventDate = eventDate,
            CreatedDate = DateTime.UtcNow
        };

        await db.InsertAsync(newEvent);
        return (true, "Event created successfully.");
    }

    public async Task<List<Event>> GetAllEventsAsync()
    {
        var database = await _appDatabase.GetConnectionAsync();
        return await database.Table<Event>().ToListAsync();
    }

    public async Task<Event?> GetEventByIdAsync(int eventId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        return await database.Table<Event>()
            .FirstOrDefaultAsync(e => e.EventId == eventId);
    }

    public async Task<List<Event>> GetEventsByUserAsync(int userId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        return await database.Table<Event>()
            .Where(e => e.CreatedByUserId == userId)
            .ToListAsync();
    }

    public async Task<bool> JoinEventAsync(int eventId, int userId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        var existingRegistration = await database.Table<EventRegistration>()
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);

        if (existingRegistration != null)
            return false;

        if (!await CanJoinEventAsync(eventId))
            return false;

        var registration = new EventRegistration
        {
            EventId = eventId,
            UserId = userId,
            RegistrationDate = DateTime.UtcNow
        };

        await database.InsertAsync(registration);
        return true;
    }

    public async Task<bool> LeaveEventAsync(int eventId, int userId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        var registration = await database.Table<EventRegistration>()
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);

        if (registration == null)
            return false;

        await database.DeleteAsync(registration);
        return true;
    }

    public async Task<bool> CanJoinEventAsync(int eventId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        var registrationCount = await database.Table<EventRegistration>()
            .CountAsync(r => r.EventId == eventId);

        return registrationCount < DefaultEventCapacity;
    }

    public async Task<int> GetEventAttendanceAsync(int eventId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        return await database.Table<EventRegistration>()
            .CountAsync(r => r.EventId == eventId);
    }

    public async Task<int> GetEventRemainingCapacityAsync(int eventId)
    {
        var attendance = await GetEventAttendanceAsync(eventId);
        return Math.Max(0, DefaultEventCapacity - attendance);
    }

    public async Task<List<EventRegistration>> GetEventRegistrationsAsync(int eventId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        return await database.Table<EventRegistration>()
            .Where(r => r.EventId == eventId)
            .ToListAsync();
    }

    public async Task<bool> IsUserRegisteredAsync(int eventId, int userId)
    {
        var database = await _appDatabase.GetConnectionAsync();
        var registration = await database.Table<EventRegistration>()
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);

        return registration != null;
    }
}