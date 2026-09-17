using System.Net.Http.Json;
using CampusPulse.Helpers;
using CampusPulse.Models;

namespace CampusPulse.Services;

public class PostService
{
    private readonly HttpClient _httpClient;

    public PostService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<(bool Success, string Message)> CreatePostAsync(string title, string content, string category, User author)
    {
        if (string.IsNullOrWhiteSpace(title) ||
            string.IsNullOrWhiteSpace(content) ||
            string.IsNullOrWhiteSpace(category) ||
            author is null)
        {
            return (false, "Title, content, category, and author are required.");
        }

        var post = new Post
        {
            Title = title.Trim(),
            Content = content.Trim(),
            Category = category.Trim(),
            UserId = author.UserId,
            AuthorId = author.UserId,
            AuthorName = author.DisplayName.Trim(),
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/posts", post);
            return response.IsSuccessStatusCode
                ? (true, "Post created successfully.")
                : (false, "The post could not be created.");
        }
        catch (Exception ex)
        {
            return (false, $"Connection error: {ex.Message}");
        }
    }

    public async Task<List<Post>> GetVisiblePostsAsync(bool includeFlagged = false)
    {
        try
        {
            var posts = await _httpClient.GetFromJsonAsync<List<Post>>($"api/posts?includeFlagged={includeFlagged}");
            return posts ?? new List<Post>();
        }
        catch
        {
            return new List<Post>();
        }
    }

    public async Task<List<Post>> GetPostsByUserAsync(int userId)
    {
        try
        {
            var posts = await _httpClient.GetFromJsonAsync<List<Post>>($"api/posts/user/{userId}");
            return posts ?? new List<Post>();
        }
        catch
        {
            return new List<Post>();
        }
    }

    public async Task<UserActivityCounts> GetUserActivityCountsAsync(int userId)
    {
        if (userId <= 0)
            return new UserActivityCounts(0, 0);

        try
        {
            var result = await _httpClient.GetFromJsonAsync<UserActivityCounts>($"api/posts/activity-counts/{userId}");
            return result ?? new UserActivityCounts(0, 0);
        }
        catch
        {
            return new UserActivityCounts(0, 0);
        }
    }

    public async Task<Post?> GetPostAsync(int postId)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<Post>($"api/posts/{postId}");
        }
        catch
        {
            return null;
        }
    }

    public async Task<IReadOnlyDictionary<int, string>> GetAuthorDisplayNamesAsync(IEnumerable<int> userIds)
    {
        var requestedUserIds = userIds.Where(userId => userId > 0).ToHashSet();
        if (requestedUserIds.Count == 0)
            return new Dictionary<int, string>();

        var displayNames = new Dictionary<int, string>();

        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/users/display-names", requestedUserIds);
            if (response.IsSuccessStatusCode)
            {
                var dict = await response.Content.ReadFromJsonAsync<Dictionary<int, string>>();
                if (dict is not null)
                {
                    foreach (var (userId, displayName) in dict)
                    {
                        if (!string.IsNullOrWhiteSpace(displayName))
                            displayNames[userId] = displayName;
                    }
                }
            }
        }
        catch
        {
            // Fall back to the single-user endpoint below.
        }

        foreach (var userId in requestedUserIds.Where(userId => !displayNames.ContainsKey(userId)))
        {
            try
            {
                var user = await _httpClient.GetFromJsonAsync<User>($"api/users/{userId}");
                if (user is not null && !string.IsNullOrWhiteSpace(user.DisplayName))
                    displayNames[userId] = user.DisplayName;
            }
            catch
            {
                // A missing user should not prevent other author names from loading.
            }
        }

        return displayNames;
    }

    public async Task<IReadOnlyDictionary<int, PostInteractionSummary>> GetInteractionSummariesAsync(
        IEnumerable<int> postIds,
        int currentUserId)
    {
        var requestedPostIds = postIds.ToHashSet();
        if (requestedPostIds.Count == 0)
            return new Dictionary<int, PostInteractionSummary>();

        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/posts/summaries?currentUserId={currentUserId}", requestedPostIds);
            if (response.IsSuccessStatusCode)
            {
                var dict = await response.Content.ReadFromJsonAsync<Dictionary<int, PostInteractionSummary>>();
                return dict ?? new Dictionary<int, PostInteractionSummary>();
            }
        }
        catch
        {
            // Fallback
        }

        return new Dictionary<int, PostInteractionSummary>();
    }

    public async Task<PostInteractionSummary?> ToggleLikeAsync(int postId, int userId)
    {
        try
        {
            var response = await _httpClient.PostAsync($"api/posts/{postId}/like?userId={userId}", null);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<PostInteractionSummary>();
            }
        }
        catch
        {
            // Fallback
        }

        return null;
    }

    public async Task<List<PostCommentDetails>> GetCommentsAsync(int postId)
    {
        try
        {
            var comments = await _httpClient.GetFromJsonAsync<List<PostCommentDetails>>($"api/posts/{postId}/comments");
            return comments ?? new List<PostCommentDetails>();
        }
        catch
        {
            return new List<PostCommentDetails>();
        }
    }

    public async Task<(PostCommentDetails? Comment, string ErrorMessage)> AddCommentAsync(
        int postId,
        int userId,
        string content)
    {
        var cleanedContent = (content ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanedContent))
            return (null, "Enter a comment before posting.");

        if (cleanedContent.Length > Comment.MaximumContentLength)
            return (null, $"Comments can be up to {Comment.MaximumContentLength} characters.");

        if (ContentModeration.ContainsFilteredLanguage(cleanedContent))
            return (null, ContentModeration.CommentRejectedMessage);

        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/posts/{postId}/comments?userId={userId}", cleanedContent);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<PostCommentDetails>();
                return (result, string.Empty);
            }

            var err = await response.Content.ReadAsStringAsync();
            return (null, string.IsNullOrWhiteSpace(err) ? "The comment could not be posted." : err);
        }
        catch (Exception ex)
        {
            return (null, $"Connection error: {ex.Message}");
        }
    }

    public async Task<(Comment? Comment, string ErrorMessage)> UpdateOwnedCommentAsync(
        int commentId,
        int userId,
        string content)
    {
        var cleanedContent = (content ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanedContent))
            return (null, "A comment cannot be empty.");

        if (cleanedContent.Length > Comment.MaximumContentLength)
            return (null, $"Comments can be up to {Comment.MaximumContentLength} characters.");

        if (ContentModeration.ContainsFilteredLanguage(cleanedContent))
            return (null, ContentModeration.CommentRejectedMessage);

        try
        {
            var response = await _httpClient.PutAsJsonAsync($"api/posts/comments/{commentId}?userId={userId}", cleanedContent);
            if (response.IsSuccessStatusCode)
            {
                var updated = await response.Content.ReadFromJsonAsync<Comment>();
                return (updated, string.Empty);
            }

            var err = await response.Content.ReadAsStringAsync();
            return (null, string.IsNullOrWhiteSpace(err) ? "The comment could not be updated." : err);
        }
        catch (Exception ex)
        {
            return (null, $"Connection error: {ex.Message}");
        }
    }

    public async Task<(bool Success, string ErrorMessage)> DeleteOwnedCommentAsync(
        int commentId,
        int userId)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"api/posts/comments/{commentId}?userId={userId}");
            return response.IsSuccessStatusCode
                ? (true, string.Empty)
                : (false, "The comment could not be deleted.");
        }
        catch (Exception ex)
        {
            return (false, $"Connection error: {ex.Message}");
        }
    }

    public async Task<List<Category>> GetCategoriesAsync()
    {
        try
        {
            var categories = await _httpClient.GetFromJsonAsync<List<Category>>("api/categories");
            return categories ?? new List<Category>();
        }
        catch
        {
            return new List<Category>();
        }
    }

    public async Task<bool> CreatePostAsync(
        int userId,
        string title,
        string content,
        int categoryId)
    {
        if (ContentModeration.ContainsFilteredLanguage(title, content))
            return false;

        var now = DateTime.UtcNow;
        var post = new Post
        {
            UserId = userId,
            Title = title.Trim(),
            Content = content.Trim(),
            CategoryId = categoryId,
            CreatedDate = now,
            UpdatedDate = now,
            IsHidden = false,
            AuthorId = userId,
            IsFlagged = false
        };

        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/posts", post);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<Post?> GetOwnedPostAsync(int postId, int userId)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<Post>($"api/posts/{postId}/owned?userId={userId}");
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> UpdateOwnedPostAsync(
        int postId,
        int userId,
        string title,
        string content,
        DateTime updatedDate)
    {
        if (ContentModeration.ContainsFilteredLanguage(title, content))
            return false;

        var post = new Post
        {
            PostId = postId,
            UserId = userId,
            Title = title,
            Content = content,
            UpdatedDate = updatedDate
        };

        try
        {
            var response = await _httpClient.PutAsJsonAsync($"api/posts/{postId}?userId={userId}", post);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> DeleteOwnedPostAsync(int postId, int userId)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"api/posts/{postId}?userId={userId}");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> DeletePostAsync(int postId, int requesterUserId, bool isAdmin)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"api/posts/{postId}?requesterUserId={requesterUserId}&isAdmin={isAdmin}");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}

public sealed record PostInteractionSummary(
    int PostId,
    int LikeCount,
    int CommentCount,
    bool IsLikedByCurrentUser);

public sealed record UserActivityCounts(int CommentCount, int LikeCount);

public sealed record PostCommentDetails(Comment Comment, string AuthorDisplayName);
