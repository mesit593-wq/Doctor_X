using DoctorX.Desktop.ViewModels;
using DoctorX.Shared.Enums;

namespace DoctorX.Desktop.Models;

/// <summary>
/// Represents a single sidebar navigation destination with localization key and active state.
/// </summary>
public sealed class NavigationItem : ObservableObject
{
    private string _title = string.Empty;
    private bool _isSelected;

    public NavigationItem(NavRoute route, string localizationKey, string iconGlyph, bool isAdminOnly = false)
    {
        Route = route;
        LocalizationKey = localizationKey;
        IconGlyph = iconGlyph;
        IsAdminOnly = isAdminOnly;
    }

    public NavRoute Route { get; }
    public string LocalizationKey { get; }
    public string IconGlyph { get; }
    public bool IsAdminOnly { get; }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
