namespace DoctorX.Shared.Constants;

/// <summary>
/// Represents a supported UI and medical-content language in DOCTOR X.
/// </summary>
public sealed record SupportedLanguage(
    string Code,
    string EnglishName,
    string NativeName,
    bool UsesEthiopicScript,
    bool IsFullyActiveInPhase1,
    string Notes);

/// <summary>
/// Centralized registry of DOCTOR X supported languages and extensible future slots.
/// </summary>
public static class LanguageCatalog
{
    public const string DefaultLanguageCode = "en";

    public static IReadOnlyList<SupportedLanguage> PrimaryLanguages { get; } =
    [
        new("en", "English", "English", false, true, "Primary international language"),
        new("am", "Amharic", "አማርኛ", true, true, "Ethiopic script (Noto Sans Ethiopic)"),
        new("om", "Afaan Oromo", "Afaan Oromoo", false, true, "Qubee Latin script"),
        new("ti", "Tigrinya", "ትግርኛ", true, true, "Ethiopic script (Noto Sans Ethiopic)"),
        new("so", "Somali", "Soomaali", false, true, "Latin script")
    ];

    /// <summary>
    /// Additional Ethiopian languages prepared in the extensible registry (e.g., Sidama).
    /// </summary>
    public static IReadOnlyList<SupportedLanguage> PlannedLanguages { get; } =
    [
        new("sid", "Sidama", "Sidaamu Afoo", false, false, "Prepared slot for Phase 2+ terminology & resources")
    ];

    public static SupportedLanguage GetByCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return PrimaryLanguages[0];
        }

        var normalized = code.Trim().ToLowerInvariant();
        return PrimaryLanguages.FirstOrDefault(l => l.Code == normalized)
               ?? PrimaryLanguages[0];
    }
}
