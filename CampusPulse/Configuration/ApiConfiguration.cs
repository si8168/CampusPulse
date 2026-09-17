namespace CampusPulse.Configuration;

internal static class ApiConfiguration
{
#if DEBUG && ANDROID
    // Physical Android devices cannot use the laptop's localhost address.
    // Update this one value if the laptop receives a different Wi-Fi IPv4 address.
    public const string BaseUrl = "https://campuspulse-api.chargednet11.workers.dev/";
#elif DEBUG
    // Desktop development can continue to reach the API through loopback.
    public const string BaseUrl = "http://localhost:5007/";
#else
    // Replace this after the first Cloudflare deployment. Keep the trailing slash.
    public const string BaseUrl = "https://campuspulse-api.chargednet11.workers.dev/";
#endif
}
