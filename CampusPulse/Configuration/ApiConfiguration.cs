namespace CampusPulse.Configuration;

internal static class ApiConfiguration
{
#if ANDROID
    // Physical Android devices cannot use the laptop's localhost address.
    // Update this one value if the laptop receives a different Wi-Fi IPv4 address.
    public const string BaseUrl = "http://10.78.224.224:5007/";
#else
    // Desktop development can continue to reach the API through loopback.
    public const string BaseUrl = "http://localhost:5007/";
#endif
}
