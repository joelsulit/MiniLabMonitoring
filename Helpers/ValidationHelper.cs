using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MiniLabMonitoring.Helpers;

// [OOP: Inheritance] Our own exception type inherits from the built-in Exception. Because it is a separate type,
// the UI can tell 'the user broke a rule' (show the message) apart from 'something crashed' (show a generic message).
/// <summary>Thrown when the user's input or action breaks a business rule. The message is safe to show on screen.</summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message) { }
}

// [OOP: Abstraction] Reusable input rules (required text, passwords, times, money) so models and services do not repeat them.
public static class ValidationHelper
{
    public static string Required(string? value, string fieldName, int maxLength = 255)
    {
        string v = (value ?? "").Trim();
        if (v.Length == 0) throw new BusinessRuleException($"{fieldName} is required.");
        if (v.Length > maxLength) throw new BusinessRuleException($"{fieldName} must be at most {maxLength} characters.");
        return v;
    }

    public static string? Optional(string? value, string fieldName, int maxLength = 255)
    {
        string v = (value ?? "").Trim();
        if (v.Length == 0) return null;
        if (v.Length > maxLength) throw new BusinessRuleException($"{fieldName} must be at most {maxLength} characters.");
        return v;
    }

    public static void ValidatePassword(string? password)
    {
        if (password is null || password.Length < 8 || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new BusinessRuleException("Password must be at least 8 characters and contain both letters and numbers.");
        if (password.Length > 72)
            throw new BusinessRuleException("Password must be at most 72 characters.");
    }

    public static void RequirePasswordsMatch(string? first, string? second)
    {
        if (first != second) throw new BusinessRuleException("The passwords do not match.");
    }

    public static string ValidateUsername(string? username)
    {
        string v = Required(username, "Username", 50).ToLowerInvariant();
        if (!Regex.IsMatch(v, "^[a-z0-9._-]{3,50}$"))
            throw new BusinessRuleException("Username may only contain lowercase letters, numbers, dots, dashes and underscores (3-50 characters).");
        return v;
    }

    /// <summary>Accepts "7:00 AM", "7:00A", "07:00", "13:30".</summary>
    public static bool TryParseTime(string? text, out TimeOnly time)
    {
        time = default;
        var m = Regex.Match(text ?? "", @"^\s*(\d{1,2}):(\d{2})\s*([AaPp])?[Mm]?\s*$");
        if (!m.Success) return false;
        int h = int.Parse(m.Groups[1].Value), min = int.Parse(m.Groups[2].Value);
        if (min > 59) return false;
        if (m.Groups[3].Success)
        {
            if (h < 1 || h > 12) return false;
            h = char.ToUpperInvariant(m.Groups[3].Value[0]) == 'A' ? h % 12 : h % 12 + 12;
        }
        else if (h > 23) return false;
        time = new TimeOnly(h, min);
        return true;
    }

    public static TimeOnly ParseTime(string? text, string fieldName)
    {
        if (!TryParseTime(text, out var t))
            throw new BusinessRuleException($"{fieldName} is not a valid time. Use a format like 7:00 AM or 13:30.");
        return t;
    }

    public static string FormatTime(TimeOnly t) => t.ToString("h:mm tt", CultureInfo.InvariantCulture);

    public static decimal? ParseMoney(string? text, string fieldName)
    {
        string v = (text ?? "").Replace("PHP", "", StringComparison.OrdinalIgnoreCase).Replace("₱", "").Replace(",", "").Trim();
        if (v.Length == 0) return null;
        if (!decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amount))
            throw new BusinessRuleException($"{fieldName} must be a number.");
        if (amount < 0 || amount > 9_999_999_999.99m)
            throw new BusinessRuleException($"{fieldName} is out of range.");
        return Math.Round(amount, 2);
    }

    /// <summary>firstname.lastname in plain ASCII, e.g. "James Brian", "Nuñez" -> james.nunez</summary>
    public static string SuggestUsername(string first, string last)
    {
        static string Clean(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s.Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
                    sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }
        string firstToken = first.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return $"{Clean(firstToken)}.{Clean(last)}";
    }
}
