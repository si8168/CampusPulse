using System.Globalization;
using CampusPulse.Models;

namespace CampusPulse.Helpers;

public static class PostSearch
{
    public static bool Matches(Post post, string authorDisplayName, string? searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
            return true;

        var searchableText = string.Join(' ',
            post.Title,
            post.Content,
            authorDisplayName,
            FormatDate(post.CreatedDate),
            FormatDate(post.UpdatedDate));

        var searchTerms = searchText.Split(
            [' ', '\t', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return searchTerms.All(term =>
            searchableText.Contains(term, StringComparison.CurrentCultureIgnoreCase));
    }

    private static string FormatDate(DateTime date)
    {
        var currentCulture = CultureInfo.CurrentCulture;

        return string.Join(' ',
            date.ToString("d", currentCulture),
            date.ToString("D", currentCulture),
            date.ToString("g", currentCulture),
            date.ToString("dd MMM yyyy HH:mm", currentCulture),
            date.ToString("dd MMMM yyyy", currentCulture),
            date.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture),
            date.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture),
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            date.ToString("d/M/yyyy", CultureInfo.InvariantCulture));
    }
}
