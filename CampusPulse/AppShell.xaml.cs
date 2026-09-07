namespace CampusPulse;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute("adminmoderation", typeof(Views.AdminModerationPage));
    }
}
