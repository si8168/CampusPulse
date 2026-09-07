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

    // Retrieves all events from the database.
	public async Task<List<Event>> GetAllEventsAsync()
	{
		var database = await _appDatabase.GetConnectionAsync();
		return await database.Table<Event>().ToListAsync();
	}

    // Retrieves a specific event by ID.
	public async Task<Event?> GetEventByIdAsync(int eventId)
	{
		var database = await _appDatabase.GetConnectionAsync();
		return await database.Table<Event>()
            .FirstOrDefaultAsync(e => e.EventId == eventId);
    }

    // Retrieves all events created by a specific user.
	public async Task<List<Event>> GetEventsByUserAsync(int userId)
	{
		var database = await _appDatabase.GetConnectionAsync();
		return await database.Table<Event>()
            .Where(e => e.CreatedByUserId == userId)
            .ToListAsync();
    }

    // Joins a user to an event if capacity allows.
	public async Task<bool> JoinEventAsync(int eventId, int userId)
	{
		var database = await _appDatabase.GetConnectionAsync();
        // Check if user is already registered
		var existingRegistration = await database.Table<EventRegistration>()
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);

        if (existingRegistration != null)
            return false; // Already registered

        // Check event capacity
        if (!await CanJoinEventAsync(eventId))
            return false; // Event is at capacity

        var registration = new EventRegistration
        {
            EventId = eventId,
            UserId = userId,
            RegistrationDate = DateTime.UtcNow
        };

		await database.InsertAsync(registration);
        return true;
    }

    // Removes a user from an event.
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

    // Checks if an event has available capacity for a new member.
	public async Task<bool> CanJoinEventAsync(int eventId)
	{
		var database = await _appDatabase.GetConnectionAsync();
		var registrationCount = await database.Table<EventRegistration>()
            .CountAsync(r => r.EventId == eventId);

        return registrationCount < DefaultEventCapacity;
    }

    // Gets the current attendance count for an event.
	public async Task<int> GetEventAttendanceAsync(int eventId)
	{
		var database = await _appDatabase.GetConnectionAsync();
		return await database.Table<EventRegistration>()
            .CountAsync(r => r.EventId == eventId);
    }

    // Gets remaining capacity for an event.
    public async Task<int> GetEventRemainingCapacityAsync(int eventId)
    {
        var attendance = await GetEventAttendanceAsync(eventId);
        return Math.Max(0, DefaultEventCapacity - attendance);
    }

    // Gets all registered users for a specific event.
	public async Task<List<EventRegistration>> GetEventRegistrationsAsync(int eventId)
	{
		var database = await _appDatabase.GetConnectionAsync();
		return await database.Table<EventRegistration>()
            .Where(r => r.EventId == eventId)
            .ToListAsync();
    }

    // Checks if a user is registered for an event.
	public async Task<bool> IsUserRegisteredAsync(int eventId, int userId)
	{
		var database = await _appDatabase.GetConnectionAsync();
		var registration = await database.Table<EventRegistration>()
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);

        return registration != null;
    }
}
