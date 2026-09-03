using Xunit;
using CampusPulse.Services;
using CampusPulse.Models;

namespace CampusPulse.Tests
{
    public class PostServiceTests
    {
        [Fact]
        public async Task CreatePostAsync_WithValidInputs_ShouldInsertPost()
        {
            // Arrange
            var database = new AppDatabase();
            var postService = new PostService(database);

            var testAuthor = new User
            {
                UserId = 101,
                DisplayName = "Test Author",
                Email = "author@campus.ac.nz"
            };

            string title = "Campus Hackathon 2026";
            string content = "Join us this weekend for coding and pizza!";
            string category = "Events";

            // Act
            var result = await postService.CreatePostAsync(title, content, category, testAuthor);

            // Assert
            Assert.True(result.Success);
            Assert.Equal("Post created successfully.", result.Message);

            // Verification & Cleanup
            var db = await database.GetConnectionAsync();
            var createdPost = await db.Table<Post>()
                                       .FirstOrDefaultAsync(p => p.Title == title && p.AuthorId == testAuthor.UserId);

            Assert.NotNull(createdPost);
            Assert.Equal(content, createdPost.Content);
            Assert.Equal(category, createdPost.Category);

            await db.DeleteAsync(createdPost);
        }

        [Fact]
        public async Task CreatePostAsync_WithMissingFields_ShouldFailValidation()
        {
            // Arrange
            var database = new AppDatabase();
            var postService = new PostService(database);
            var testAuthor = new User { UserId = 1, DisplayName = "User" };

            // Act & Assert - Empty Title
            var result1 = await postService.CreatePostAsync("", "Valid content", "General", testAuthor);
            Assert.False(result1.Success);

            // Act & Assert - Null Author
            var result2 = await postService.CreatePostAsync("Valid Title", "Valid content", "General", null!);
            Assert.False(result2.Success);
        }
    }
}