using System.Security.Cryptography;
using System.Text;

namespace Dem.Infrastructure.Oracle.Users;

internal static class UserPasswordHash
{
    public static string? HashOrNull(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return null;
        }

        return Hex(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
    }

    public static bool Matches(string? stored, string password)
    {
        if (string.IsNullOrEmpty(stored) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        var sha = HashOrNull(password);
        if (sha is not null && Fixed(stored, sha))
        {
            return true;
        }

        var legacy = stored.Trim();
        if (legacy.Length == 32)
        {
            return Fixed(legacy, Hex(MD5.HashData(Encoding.UTF8.GetBytes(password))));
        }

        return false;
    }

    private static bool Fixed(string stored, string computed)
    {
        var left = Encoding.UTF8.GetBytes(stored.Trim().ToLowerInvariant());
        var right = Encoding.UTF8.GetBytes(computed);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }

    private static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
}
