using System.Text.RegularExpressions;

namespace DoctorX.Desktop.Helpers;

/// <summary>
/// Client-side form validation utilities for Welcome/Auth and profile inputs.
/// </summary>
public static partial class ValidationHelpers
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    public static bool IsValidEmail(string? email)
    {
        return !string.IsNullOrWhiteSpace(email) && EmailRegex().IsMatch(email.Trim());
    }

    public static (bool IsValid, string ErrorMessage) ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            return (false, "Password is required.");
        }

        if (password.Length < 8)
        {
            return (false, "Password must be at least 8 characters long.");
        }

        if (!password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
        {
            return (false, "Password must include uppercase, lowercase, and at least one number.");
        }

        return (true, string.Empty);
    }
}
