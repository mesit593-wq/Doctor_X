using System.Windows;
using DoctorX.Shared.Enums;

namespace DoctorX.Desktop.Services;

public interface IThemeService
{
    AppThemeMode CurrentTheme { get; }
    FontScalePreset CurrentFontScale { get; }
    event EventHandler? ThemeChanged;
    void SetTheme(AppThemeMode mode);
    void ToggleTheme();
    void SetFontScale(FontScalePreset preset);
}

/// <summary>
/// Manages Light/Dark ResourceDictionary switching and accessible font scaling.
/// </summary>
public sealed class ThemeService : IThemeService
{
    private const string ThemeUriMarker = "/Resources/Themes/";

    public AppThemeMode CurrentTheme { get; private set; } = AppThemeMode.Light;
    public FontScalePreset CurrentFontScale { get; private set; } = FontScalePreset.Standard;

    public event EventHandler? ThemeChanged;

    public void SetTheme(AppThemeMode mode)
    {
        CurrentTheme = mode;

        if (Application.Current is not null)
        {
            var merged = Application.Current.Resources.MergedDictionaries;
            for (int i = merged.Count - 1; i >= 0; i--)
            {
                var src = merged[i].Source?.OriginalString ?? string.Empty;
                if (src.Contains(ThemeUriMarker, StringComparison.OrdinalIgnoreCase))
                {
                    merged.RemoveAt(i);
                }
            }

            var themeFile = mode == AppThemeMode.Dark ? "DarkTheme.xaml" : "LightTheme.xaml";
            var uri = new Uri($"pack://application:,,,/DoctorX.Desktop;component/Resources/Themes/{themeFile}", UriKind.Absolute);
            merged.Insert(0, new ResourceDictionary { Source = uri });
        }

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleTheme()
    {
        SetTheme(CurrentTheme == AppThemeMode.Light ? AppThemeMode.Dark : AppThemeMode.Light);
    }

    public void SetFontScale(FontScalePreset preset)
    {
        CurrentFontScale = preset;

        if (Application.Current is not null)
        {
            double delta = preset switch
            {
                FontScalePreset.Compact => -1.5,
                FontScalePreset.AccessibleLarge => 3.0,
                _ => 0.0
            };

            var res = Application.Current.Resources;
            res["FontSizeSmall"] = 12.0 + delta;
            res["FontSizeBody"] = 14.0 + delta;
            res["FontSizeSubtitle"] = 16.0 + delta;
            res["FontSizeTitle"] = 22.0 + delta;
            res["FontSizeHero"] = 28.0 + delta;
        }

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}
