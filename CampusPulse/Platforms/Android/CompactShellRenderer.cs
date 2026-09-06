#if ANDROID
using Android.Content;
using Android.Util;
using Google.Android.Material.BottomNavigation;
using Microsoft.Maui.Controls.Handlers.Compatibility;
using Microsoft.Maui.Controls.Platform.Compatibility;

namespace CampusPulse.Platforms.Android;

internal sealed class CompactShellRenderer : ShellRenderer
{
    public CompactShellRenderer(Context context)
        : base(context)
    {
    }

    protected override IShellBottomNavViewAppearanceTracker CreateBottomNavViewAppearanceTracker(
        ShellItem shellItem)
    {
        return new CompactBottomNavViewAppearanceTracker(this, shellItem);
    }
}

internal sealed class CompactBottomNavViewAppearanceTracker : ShellBottomNavViewAppearanceTracker
{
    private const float TabBarHeight = 48;
    private const float IconSize = 18;

    public CompactBottomNavViewAppearanceTracker(IShellContext shellContext, ShellItem shellItem)
        : base(shellContext, shellItem)
    {
    }

    public override void SetAppearance(
        BottomNavigationView bottomView,
        IShellAppearanceElement appearance)
    {
        base.SetAppearance(bottomView, appearance);

        var displayMetrics = bottomView.Resources?.DisplayMetrics;
        if (displayMetrics is null)
        {
            return;
        }

        var height = (int)TypedValue.ApplyDimension(
            ComplexUnitType.Dip,
            TabBarHeight,
            displayMetrics);
        var iconSize = (int)TypedValue.ApplyDimension(
            ComplexUnitType.Dip,
            IconSize,
            displayMetrics);

        if (bottomView.LayoutParameters is not null)
        {
            bottomView.LayoutParameters.Height = height;
        }

        bottomView.SetMinimumHeight(height);
        bottomView.ItemIconSize = iconSize;
        bottomView.SetPadding(
            bottomView.PaddingLeft,
            0,
            bottomView.PaddingRight,
            0);
        bottomView.RequestLayout();
    }
}
#endif
