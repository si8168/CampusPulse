/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj --verbosity quiet
*/

using Xunit;
using CampusPulse.Services;
using CampusPulse.Models;

namespace CampusPulse.Tests
{
    public class EventServiceTests
    {
        [Fact]
        public async Task CreateEventAsync_WithValidDetails_ShouldStoreEvent()
        {
            // Arrange
            var database = new AppDatabase();
            var eventService = new EventService(database);

            string title = "Tech Expo 2026";
            string description = "Annual student developer showcase";
            string location = "Student Union Building";
            DateTime eventDate = DateTime.UtcNow.AddDays(7);

            // Act
            var result = await eventService.CreateEventAsync(title, description, location, eventDate);

            // Assert
            Assert.True(result.Success);

            var db = await database.GetConnectionAsync();
            var createdEvent = await db.Table<Event>().FirstOrDefaultAsync(e => e.Title == title);

            Assert.NotNull(createdEvent);
            Assert.Equal(location, createdEvent.Location);

            // Cleanup
            await db.DeleteAsync(createdEvent);
        }
    }
}