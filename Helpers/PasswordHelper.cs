using System.Security.Cryptography;

namespace MiniLabMonitoring.Helpers;

// [OOP: Abstraction] Hides BCrypt behind Hash/Verify: the rest of the program never handles hashing details.
/// <summary>BCrypt hashing. Passwords are never stored or logged in plain text.</summary>
public static class PasswordHelper
{
    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, 11);

    public static bool Verify(string password, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(password, hash); }
        catch (Exception) { return false; }
    }

    /// <summary>One-time password shown to the administrator; the user must change it at first login.</summary>
    public static string GenerateTemporaryPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        while (true)
        {
            var buffer = new char[10];
            for (int i = 0; i < buffer.Length; i++) buffer[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
            string candidate = new(buffer);
            if (candidate.Any(char.IsLetter) && candidate.Any(char.IsDigit)) return candidate;
        }
    }
}
