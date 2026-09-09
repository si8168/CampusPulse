using CampusPulse.Services;

namespace CampusPulse;

public partial class App : Application
{
    public App(AppDatabase database)
    {
        InitializeComponent();

        // Non-blocking database initialization on launch
        Task.Run(async () =>
        {
            await database.GetConnectionAsync();
        });
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell());
    }
}