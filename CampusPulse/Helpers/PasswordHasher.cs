namespace CampusPulse.Helpers;

public static class PasswordHasher
{
    public static string HashPassword(string password) =>
        Shared.Security.PasswordHasher.HashPassword(password);

    public static bool VerifyPassword(string password, string storedHash) =>
        Shared.Security.PasswordHasher.VerifyPassword(password, storedHash);

    public static bool NeedsRehash(string storedHash) =>
        Shared.Security.PasswordHasher.NeedsRehash(storedHash);
}
