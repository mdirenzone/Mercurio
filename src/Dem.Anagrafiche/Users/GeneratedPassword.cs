using System.Security.Cryptography;

namespace Dem.Anagrafiche.Users;

internal static class GeneratedPassword
{
    public static string Create()
    {
        const string letters = "abcdefghijklmnopqrstuvwxyz";
        const string digits = "1234567890";
        Span<char> chars = stackalloc char[8];
        for (var index = 0; index < 6; index++)
        {
            chars[index] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
        }

        for (var index = 6; index < chars.Length; index++)
        {
            chars[index] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        }

        for (var index = chars.Length - 1; index > 0; index--)
        {
            var swap = RandomNumberGenerator.GetInt32(index + 1);
            (chars[index], chars[swap]) = (chars[swap], chars[index]);
        }

        return new string(chars);
    }
}
