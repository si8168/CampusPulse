using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace CampusPulse.Controls;

public class DarkSearchBar : SearchBar
{
    internal static void ApplySearchIconColor(
        SearchBarHandler handler,
        DarkSearchBar searchBar)
    {
#if ANDROID
        var searchView = handler.PlatformView;
        var context = searchView.Context;
        if (context is null)
            return;

        var searchIconId = searchView.Resources?.GetIdentifier(
            "search_mag_icon",
            "id",
            context.PackageName) ?? 0;

        if (searchIconId <= 0)
            return;

        var searchIcon = searchView.FindViewById<Android.Widget.ImageView>(searchIconId);
        var drawable = searchIcon?.Drawable?.Mutate();
        drawable?.SetTint(searchBar.TextColor.ToPlatform());
        searchIcon?.SetImageDrawable(drawable);
#elif IOS || MACCATALYST
        if (handler.PlatformView.SearchTextField.LeftView is UIKit.UIImageView searchIcon)
        {
            searchIcon.Image = searchIcon.Image?.ImageWithRenderingMode(
                UIKit.UIImageRenderingMode.AlwaysTemplate);
            searchIcon.TintColor = searchBar.TextColor.ToPlatform();
        }
#elif WINDOWS
        if (handler.PlatformView.QueryIcon is Microsoft.UI.Xaml.Controls.IconElement searchIcon)
        {
            searchIcon.Foreground = searchBar.TextColor.ToPlatform();
        }
#endif
    }
}
