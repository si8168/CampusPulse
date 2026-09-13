using CampusPulse.Views;

namespace CampusPulse;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Register detail and modal page routes
        Routing.RegisterRoute(nameof(PostDetailPage), typeof(PostDetailPage));
        Routing.RegisterRoute(nameof(EditPostPage), typeof(EditPostPage));
        Routing.RegisterRoute(nameof(CreatePostPage), typeof(CreatePostPage));
        Routing.RegisterRoute(nameof(ReportPostPage), typeof(ReportPostPage));
        Routing.RegisterRoute("adminmoderation", typeof(Views.AdminModerationPage));

        // ADD THIS LINE TO FIX EVENT NAVIGATION:
        Routing.RegisterRoute("eventdetail", typeof(EventDetailPage));

        // Default Admin tab to hidden on initial startup
        UpdateAdminTabVisibility(false);
    }

    public void UpdateAdminTabVisibility(bool isAdmin)
    {
        if (AdminTab != null)
        {
            AdminTab.IsVisible = isAdmin;
        }
    }
}