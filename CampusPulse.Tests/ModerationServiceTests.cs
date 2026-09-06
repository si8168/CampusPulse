/* 
Run this in console to test:
dotnet test .\CampusPulse.Tests\CampusPulse.Tests.csproj --verbosity quiet
*/

using Xunit;
using CampusPulse.Services;
using CampusPulse.Models;

namespace CampusPulse.Tests
{
    public class ModerationServiceTests
    {
        [Fact]
        public async Task FlagPostAsync_ShouldSetIsFlaggedToTrue()
        {
            // Arrange
            var database = new AppDatabase();
            var moderationService = new ModerationService(database);
            var db = await database.GetConnectionAsync();

            var samplePost = new Post
            {
                Title = "Flag Test Post",
                Content = "Content needing review",
                Category = "General",
                AuthorId = 1,
                AuthorName = "Student1",
                CreatedDate = DateTime.UtcNow,
                IsFlagged = false
            };

            await db.InsertAsync(samplePost);

            // Act
            var result = await moderationService.FlagPostAsync(samplePost.PostId, "Inappropriate content");

            // Assert
            Assert.True(result.Success);

            var updatedPost = await db.Table<Post>().FirstOrDefaultAsync(p => p.PostId == samplePost.PostId);
            Assert.NotNull(updatedPost);
            Assert.True(updatedPost.IsFlagged);

            // Cleanup
            await db.DeleteAsync(updatedPost);
        }
    }
}