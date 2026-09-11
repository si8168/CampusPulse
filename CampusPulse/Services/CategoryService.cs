using System.Net.Http.Json;
using CampusPulse.Models;

namespace CampusPulse.Services;

public class CategoryService
{
    private readonly HttpClient _httpClient;

    public CategoryService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<int>> GetFollowedCategoryIdsAsync(int userId)
    {
        if (userId <= 0) return new List<int>();

        try
        {
            var result = await _httpClient.GetFromJsonAsync<List<int>>($"api/categories/followed/{userId}");
            return result ?? new List<int>();
        }
        catch
        {
            return new List<int>();
        }
    }

    public async Task<bool> FollowCategoryAsync(int userId, int categoryId)
    {
        if (userId <= 0 || categoryId <= 0) return false;

        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/categories/follow", new { UserId = userId, CategoryId = categoryId });
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> UnfollowCategoryAsync(int userId, int categoryId)
    {
        if (userId <= 0 || categoryId <= 0) return false;

        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/categories/unfollow", new { UserId = userId, CategoryId = categoryId });
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}