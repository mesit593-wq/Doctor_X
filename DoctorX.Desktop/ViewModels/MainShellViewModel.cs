using System.Collections.ObjectModel;
using DoctorX.Desktop.Commands;
using DoctorX.Desktop.Models;
using DoctorX.Desktop.Services;
using DoctorX.Shared.Constants;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;

namespace DoctorX.Desktop.ViewModels;

/// <summary>
/// Root MVVM ViewModel managing the Welcome flow, collapsible Sidebar navigation,
/// Topbar controls (Language, Theme, Notifications, Connection Status, Emergency modal),
/// and active content view.
/// </summary>
public sealed class MainShellViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private readonly ILocalizationService _localization;
    private readonly IThemeService _themeService;
    private readonly IHealthContentService _healthContent;
    private readonly IBackendApiClient? _api;

    private bool _isInWorkspace;
    private bool _isSidebarCollapsed;
    private bool _isEmergencyModalOpen;
    private bool _isNotificationsOpen;
    private string _currentPageTitle = "Dashboard";
    private string _connectionBadgeText = "Offline (Local Mode)";
    private ObservableObject? _currentViewModel;

    public MainShellViewModel(
        INavigationService navigation,
        ILocalizationService localization,
        IThemeService themeService,
        IHealthContentService healthContent,
        IBackendApiClient? api = null)
    {
        _navigation = navigation;
        _localization = localization;
        _themeService = themeService;
        _healthContent = healthContent;
        _api = api;

        WelcomeViewModel = new WelcomeViewModel(_localization, EnterWorkspace, _api);

        SidebarItems =
        [
            new(NavRoute.Dashboard, "Nav_Dashboard", "\uE80F"),
            new(NavRoute.AiChat, "Nav_AiChat", "\uE8BD"),
            new(NavRoute.SymptomChecker, "Nav_SymptomChecker", "\uE9D9"),
            new(NavRoute.MedicalLibrary, "Nav_MedicalLibrary", "\uE8F1"),
            new(NavRoute.TraditionalAndModern, "Nav_TraditionalModern", "\uE946"),
            new(NavRoute.HealthcareFinder, "Nav_HealthcareFinder", "\uE707"),
            new(NavRoute.Appointments, "Nav_Appointments", "\uE787"),
            new(NavRoute.ConversationHistory, "Nav_History", "\uE81C"),
            new(NavRoute.Profile, "Nav_Profile", "\uE77B"),
            new(NavRoute.Settings, "Nav_Settings", "\uE713"),
            new(NavRoute.AdminPortal, "Nav_AdminPortal", "\uE7EF", isAdminOnly: true)
        ];

        Notifications = new ObservableCollection<AppNotificationItem>(_healthContent.GetInitialNotices());
        EmergencySigns = EmergencyGuidanceCatalog.WarningSigns;

        RegisterRoutes();

        NavigateCommand = new RelayCommand(param =>
        {
            if (param is NavRoute route)
            {
                _navigation.NavigateTo(route);
            }
        });
        ToggleSidebarCommand = new RelayCommand(() => IsSidebarCollapsed = !IsSidebarCollapsed);
        ToggleThemeCommand = new RelayCommand(() => _themeService.ToggleTheme());
        OpenEmergencyModalCommand = new RelayCommand(() => IsEmergencyModalOpen = true);
        CloseEmergencyModalCommand = new RelayCommand(() => IsEmergencyModalOpen = false);
        ToggleNotificationsCommand = new RelayCommand(() => IsNotificationsOpen = !IsNotificationsOpen);
        SignOutCommand = new RelayCommand(() =>
        {
            _api?.ClearSession();
            IsInWorkspace = false;
        });

        _navigation.Navigated += OnNavigated;
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();
        _themeService.ThemeChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsDarkTheme));
            OnPropertyChanged(nameof(ThemeToggleLabel));
        };

        RefreshLocalizedLabels();
        _navigation.NavigateTo(NavRoute.Dashboard);
    }

    public WelcomeViewModel WelcomeViewModel { get; }
    public ObservableCollection<NavigationItem> SidebarItems { get; }
    public ObservableCollection<AppNotificationItem> Notifications { get; }
    public IReadOnlyList<EmergencyWarningSign> EmergencySigns { get; }
    public IReadOnlyList<SupportedLanguage> AvailableLanguages => _localization.AvailableLanguages;

    public bool IsInWorkspace
    {
        get => _isInWorkspace;
        private set => SetProperty(ref _isInWorkspace, value);
    }

    public bool IsSidebarCollapsed
    {
        get => _isSidebarCollapsed;
        set
        {
            if (SetProperty(ref _isSidebarCollapsed, value))
            {
                OnPropertyChanged(nameof(SidebarWidth));
            }
        }
    }

    public double SidebarWidth => IsSidebarCollapsed ? 74 : 250;

    public bool IsEmergencyModalOpen
    {
        get => _isEmergencyModalOpen;
        set => SetProperty(ref _isEmergencyModalOpen, value);
    }

    public bool IsNotificationsOpen
    {
        get => _isNotificationsOpen;
        set => SetProperty(ref _isNotificationsOpen, value);
    }

    public SupportedLanguage SelectedLanguage
    {
        get => _localization.CurrentLanguage;
        set
        {
            if (value is not null && value.Code != _localization.CurrentLanguage.Code)
            {
                _localization.SetLanguage(value.Code);
                OnPropertyChanged();
            }
        }
    }

    public bool IsDarkTheme => _themeService.CurrentTheme == AppThemeMode.Dark;

    public string ThemeToggleLabel => IsDarkTheme
        ? _localization.GetString("Top_ThemeLight", "Light")
        : _localization.GetString("Top_ThemeDark", "Dark");

    public string CurrentPageTitle
    {
        get => _currentPageTitle;
        private set => SetProperty(ref _currentPageTitle, value);
    }

    public string ConnectionBadgeText
    {
        get => _connectionBadgeText;
        private set => SetProperty(ref _connectionBadgeText, value);
    }

    public ObservableObject? CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    public RelayCommand NavigateCommand { get; }
    public RelayCommand ToggleSidebarCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand OpenEmergencyModalCommand { get; }
    public RelayCommand CloseEmergencyModalCommand { get; }
    public RelayCommand ToggleNotificationsCommand { get; }
    public RelayCommand SignOutCommand { get; }

    private void EnterWorkspace()
    {
        IsInWorkspace = true;
        _navigation.NavigateTo(NavRoute.Dashboard);
        _ = RefreshBackendHealthAsync();
    }

    public async Task RefreshBackendHealthAsync()
    {
        if (_api is null)
        {
            ConnectionBadgeText = "Offline (Local Mode)";
            return;
        }

        var health = await _api.GetHealthAsync();
        if (health is null)
        {
            ConnectionBadgeText = "Backend Offline (Local Mode)";
            return;
        }

        ConnectionBadgeText = health.AiServiceConnected
            ? (health.LlmConfigured ? "Connected · API + RAG + LLM" : "Connected · API + Extractive RAG")
            : "Connected · API Only (AI Offline)";
    }

    private void RegisterRoutes()
    {
        void OpenEmergency() => IsEmergencyModalOpen = true;

        _navigation.RegisterRoute(NavRoute.Dashboard, () => new DashboardViewModel(_navigation, _healthContent, OpenEmergency));
        _navigation.RegisterRoute(NavRoute.AiChat, () => new AiChatViewModel(OpenEmergency, _localization, _api));
        _navigation.RegisterRoute(NavRoute.SymptomChecker, () => new SymptomCheckerViewModel(OpenEmergency, _localization, _api));
        _navigation.RegisterRoute(NavRoute.MedicalLibrary, () => new MedicalLibraryViewModel(_healthContent, _api));
        _navigation.RegisterRoute(NavRoute.TraditionalAndModern, () => new TraditionalModernViewModel(_api));
        _navigation.RegisterRoute(NavRoute.HealthcareFinder, () => new HealthcareFinderViewModel(_api));
        _navigation.RegisterRoute(NavRoute.Appointments, () => new AppointmentsViewModel(_api));
        _navigation.RegisterRoute(NavRoute.ConversationHistory, () => new HistoryViewModel(_api, _navigation));
        _navigation.RegisterRoute(NavRoute.Profile, () => new ProfileViewModel(_localization, _api));
        _navigation.RegisterRoute(NavRoute.Settings, () => new SettingsViewModel(_themeService, _localization));
        _navigation.RegisterRoute(NavRoute.AdminPortal, () => new AdminPortalViewModel(_api));
    }

    private void OnNavigated(object? sender, NavRoute route)
    {
        CurrentViewModel = _navigation.CurrentViewModel;
        IsNotificationsOpen = false;

        foreach (var item in SidebarItems)
        {
            item.IsSelected = item.Route == route;
            if (item.IsSelected)
            {
                CurrentPageTitle = item.Title;
            }
        }
    }

    private void RefreshLocalizedLabels()
    {
        foreach (var item in SidebarItems)
        {
            item.Title = _localization.GetString(item.LocalizationKey, item.Route.ToString());
            if (item.IsSelected)
            {
                CurrentPageTitle = item.Title;
            }
        }

        OnPropertyChanged(nameof(SelectedLanguage));
        OnPropertyChanged(nameof(ThemeToggleLabel));
    }
}
