using System.Windows;
using DoctorX.Shared.Constants;

namespace DoctorX.Desktop.Services;

public interface ILocalizationService
{
    SupportedLanguage CurrentLanguage { get; }
    IReadOnlyList<SupportedLanguage> AvailableLanguages { get; }
    event EventHandler<SupportedLanguage>? LanguageChanged;
    void SetLanguage(string languageCode);
    string GetString(string resourceKey, string fallback = "");
}

/// <summary>
/// Dynamically switches WPF ResourceDictionaries across the 5 core DOCTOR X languages
/// while keeping English loaded as a safe fallback dictionary.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private const string LanguageUriPrefix = "/Resources/Languages/Strings.";
    private readonly Dictionary<string, ResourceDictionary> _loadedDictionaries = new(StringComparer.OrdinalIgnoreCase);

    public SupportedLanguage CurrentLanguage { get; private set; } = LanguageCatalog.PrimaryLanguages[0];

    public IReadOnlyList<SupportedLanguage> AvailableLanguages => LanguageCatalog.PrimaryLanguages;

    public event EventHandler<SupportedLanguage>? LanguageChanged;

    public void SetLanguage(string languageCode)
    {
        var target = LanguageCatalog.GetByCode(languageCode);
        CurrentLanguage = target;

        if (Application.Current is not null)
        {
            ApplyWpfResourceDictionary(target.Code);
        }

        LanguageChanged?.Invoke(this, target);
    }

    public string GetString(string resourceKey, string fallback = "")
    {
        if (Application.Current?.TryFindResource(resourceKey) is string wpfString)
        {
            return wpfString;
        }

        var dict = GetOrLoadDictionary(CurrentLanguage.Code);
        if (dict is not null && dict[resourceKey] is string localized)
        {
            return localized;
        }

        var enDict = GetOrLoadDictionary(LanguageCatalog.DefaultLanguageCode);
        if (enDict is not null && enDict[resourceKey] is string enValue)
        {
            return enValue;
        }

        return string.IsNullOrEmpty(fallback) ? resourceKey : fallback;
    }

    private void ApplyWpfResourceDictionary(string code)
    {
        var merged = Application.Current.Resources.MergedDictionaries;

        // Remove any previously injected non-default language overlays.
        for (int i = merged.Count - 1; i >= 0; i--)
        {
            var src = merged[i].Source?.OriginalString ?? string.Empty;
            if (src.Contains(LanguageUriPrefix, StringComparison.OrdinalIgnoreCase) &&
                !src.EndsWith("Strings.en.xaml", StringComparison.OrdinalIgnoreCase))
            {
                merged.RemoveAt(i);
            }
        }

        if (!string.Equals(code, LanguageCatalog.DefaultLanguageCode, StringComparison.OrdinalIgnoreCase))
        {
            var overlay = GetOrLoadDictionary(code);
            if (overlay is not null)
            {
                merged.Add(overlay);
            }
        }
    }

    private ResourceDictionary? GetOrLoadDictionary(string code)
    {
        if (_loadedDictionaries.TryGetValue(code, out var cached))
        {
            return cached;
        }

        try
        {
            var uri = new Uri($"pack://application:,,,/DoctorX.Desktop;component/Resources/Languages/Strings.{code}.xaml", UriKind.Absolute);
            var dict = new ResourceDictionary { Source = uri };
            _loadedDictionaries[code] = dict;
            return dict;
        }
        catch
        {
            return null;
        }
    }
}
