using CampusPulse.Views;

namespace CampusPulse;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Register navigation routes for view models
        Routing.RegisterRoute("//LoginPage", typeof(LoginPage));
        Routing.RegisterRoute("//RegisterPage", typeof(RegisterPage));
        Routing.RegisterRoute(nameof(PostDetailPage), typeof(PostDetailPage));
        Routing.RegisterRoute(nameof(EditPostPage), typeof(EditPostPage));
        Routing.RegisterRoute(nameof(CreatePostPage), typeof(CreatePostPage));
        Routing.RegisterRoute(nameof(ReportPostPage), typeof(ReportPostPage));
    }
}
