using CampusPulse.Services;
using CampusPulse.Views;
using CampusPulse.ViewModels;

namespace CampusPulse;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // Register Database Singleton
        builder.Services.AddSingleton<AppDatabase>();

        // Register Services
        builder.Services.AddSingleton<AuthService>();
        builder.Services.AddSingleton<PostService>();
        builder.Services.AddSingleton<EventService>();
        builder.Services.AddSingleton<ModerationService>();

        // App Shell setup with DI
        builder.Services.AddSingleton<AppShell>();

        // Register Views & ViewModels
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<FeedPage>();
        builder.Services.AddTransient<FeedViewModel>();
        builder.Services.AddTransient<MyPostsPage>();
        builder.Services.AddTransient<CreatePostPage>();
        builder.Services.AddTransient<CreatePostViewModel>();
        builder.Services.AddTransient<EventsPage>();
        builder.Services.AddTransient<EventsViewModel>();
        builder.Services.AddTransient<RegisterViewModel>();
        builder.Services.AddTransient<RegisterPage>();
        builder.Services.AddTransient<ProfileViewModel>();
        builder.Services.AddTransient<ProfilePage>();
        builder.Services.AddTransient<AdminDashboardViewModel>();
        builder.Services.AddTransient<AdminDashboardPage>();
        builder.Services.AddTransient<AdminModerationViewModel>();
        builder.Services.AddTransient<AdminModerationPage>();

        return builder.Build();
    }
}
