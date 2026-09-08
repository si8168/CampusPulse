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
    }
}