using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CampusPulse.Shared.Security;

public static class PasswordHasher
{
    private const string Algorithm = "pbkdf2-sha256";
    private const int IterationCount = 600_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public static string HashPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
            return string.Empty;

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            IterationCount,
            HashAlgorithmName.SHA256,
            HashSize);

        return string.Join(
            '$',
            string.Empty,
            Algorithm,
            IterationCount.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
    }

    public static bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(storedHash))
            return false;

        return storedHash.StartsWith('$')
            ? VerifyPbkdf2(password, storedHash)
            : VerifyLegacySha256(password, storedHash);
    }

    public static bool NeedsRehash(string storedHash)
    {
        if (!TryReadPbkdf2Hash(storedHash, out var iterations, out _, out _))
            return true;

        return iterations < IterationCount;
    }

    private static bool VerifyPbkdf2(string password, string storedHash)
    {
        if (!TryReadPbkdf2Hash(storedHash, out var iterations, out var salt, out var expectedHash))
            return false;

        var actualHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            expectedHash.Length);

        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    private static bool TryReadPbkdf2Hash(
        string storedHash,
        out int iterations,
        out byte[] salt,
        out byte[] hash)
    {
        iterations = 0;
        salt = [];
        hash = [];

        var parts = storedHash.Split('$');
        if (parts.Length != 5 ||
            parts[0].Length != 0 ||
            parts[1] != Algorithm ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out iterations) ||
            iterations < 10_000 ||
            iterations > 2_000_000)
        {
            return false;
        }

        try
        {
            salt = Convert.FromBase64String(parts[3]);
            hash = Convert.FromBase64String(parts[4]);
            return salt.Length >= SaltSize && hash.Length == HashSize;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static bool VerifyLegacySha256(string password, string storedHash)
    {
        byte[] expectedHash;
        try
        {
            expectedHash = Convert.FromBase64String(storedHash);
        }
        catch (FormatException)
        {
            return false;
        }

        if (expectedHash.Length != HashSize)
            return false;

        var actualHash = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }
}
