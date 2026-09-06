using CampusPulse.Models;

namespace CampusPulse.Services
{
    public class EventService
    {
        private readonly AppDatabase _database;

        public EventService(AppDatabase database)
        {
            _database = database;
        }

        public async Task<(bool Success, string Message)> CreateEventAsync(string title, string description, string location, DateTime eventDate)
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(location))
                return (false, "Title and location are required.");

            var db = await _database.GetConnectionAsync();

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
    }
}