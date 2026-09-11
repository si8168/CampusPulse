using CampusPulse.Controls;
using CampusPulse.Services;
using CampusPulse.Views;
using CampusPulse.ViewModels;
using Microsoft.Maui.Handlers;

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
            })
            .ConfigureMauiHandlers(handlers =>
            {
#if ANDROID
                handlers.AddHandler(
                    typeof(Shell),
                    typeof(Platforms.Android.CompactShellRenderer));
#endif
            });

        SearchBarHandler.Mapper.AppendToMapping(
            nameof(DarkSearchBar),
            (handler, view) =>
            {
                if (view is DarkSearchBar && handler is SearchBarHandler searchBarHandler)
                    DarkSearchBar.ApplySearchIconColor(searchBarHandler, (DarkSearchBar)view);
            });

        // Register Database Singleton
        builder.Services.AddSingleton<AppDatabase>();

        // Register Shared REST API HttpClient
        builder.Services.AddSingleton(sp => new HttpClient
        {
            BaseAddress = new Uri(DeviceInfo.Platform == DevicePlatform.Android
                ? "https://10.0.2.2:7123/"
                : "https://localhost:7123/")
        });

        // Register Services
        builder.Services.AddSingleton<AuthService>();
        builder.Services.AddSingleton<PostService>();
        builder.Services.AddSingleton<CategoryService>();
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
        builder.Services.AddTransient<PostDetailPage>();
        builder.Services.AddTransient<PostDetailViewModel>();
        builder.Services.AddTransient<EditPostPage>();
        builder.Services.AddTransient<EditPostViewModel>();
        builder.Services.AddTransient<CreatePostPage>();
        builder.Services.AddTransient<CreatePostViewModel>();
        builder.Services.AddTransient<ReportPostPage>();
        builder.Services.AddTransient<ReportPostViewModel>();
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