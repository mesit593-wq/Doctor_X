using DoctorX.Desktop.Commands;
using DoctorX.Desktop.Helpers;
using DoctorX.Desktop.Services;
using DoctorX.Shared.Constants;
using DoctorX.Shared.DTOs;

namespace DoctorX.Desktop.ViewModels;

public enum AuthTabMode
{
    Login,
    Register,
    Recover
}

/// <summary>
/// ViewModel for the Welcome, Language Selection, and Authentication screen.
/// Connects to DoctorX.API for real registration/login when reachable, and offers
/// an explicit Offline Preview Mode when the backend is not running.
/// </summary>
public sealed class WelcomeViewModel : ObservableObject
{
    private readonly ILocalizationService _localization;
    private readonly IBackendApiClient? _api;
    private readonly Action _onEnterWorkspace;

    private AuthTabMode _activeTab = AuthTabMode.Login;
    private SupportedLanguage _selectedLanguage;
    private string _fullName = string.Empty;
    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private bool _showPassword;
    private bool _isBusy;
    private string _statusMessage = string.Empty;
    private bool _isStatusError;

    public WelcomeViewModel(ILocalizationService localization, Action onEnterWorkspace, IBackendApiClient? api = null)
    {
        _localization = localization;
        _api = api;
        _onEnterWorkspace = onEnterWorkspace;
        _selectedLanguage = localization.CurrentLanguage;

        SelectLoginTabCommand = new RelayCommand(() => SwitchTab(AuthTabMode.Login));
        SelectRegisterTabCommand = new RelayCommand(() => SwitchTab(AuthTabMode.Register));
        SelectRecoverTabCommand = new RelayCommand(() => SwitchTab(AuthTabMode.Recover));
        SelectLanguageCommand = new RelayCommand(code =>
        {
            if (code is string langCode)
            {
                _localization.SetLanguage(langCode);
                SelectedLanguage = _localization.CurrentLanguage;
            }
        });
        SubmitAuthCommand = new RelayCommand(() => _ = SubmitAuthAsync(), () => !IsBusy);
        EnterPreviewWorkspaceCommand = new RelayCommand(() => _onEnterWorkspace());
    }

    public IReadOnlyList<SupportedLanguage> Languages => _localization.AvailableLanguages;

    public SupportedLanguage SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (SetProperty(ref _selectedLanguage, value) && value is not null)
            {
                _localization.SetLanguage(value.Code);
            }
        }
    }

    public AuthTabMode ActiveTab
    {
        get => _activeTab;
        private set
        {
            if (SetProperty(ref _activeTab, value))
            {
                OnPropertyChanged(nameof(IsLoginTab));
                OnPropertyChanged(nameof(IsRegisterTab));
                OnPropertyChanged(nameof(IsRecoverTab));
            }
        }
    }

    public bool IsLoginTab => ActiveTab == AuthTabMode.Login;
    public bool IsRegisterTab => ActiveTab == AuthTabMode.Register;
    public bool IsRecoverTab => ActiveTab == AuthTabMode.Recover;

    public string FullName { get => _fullName; set => SetProperty(ref _fullName, value); }
    public string Email { get => _email; set => SetProperty(ref _email, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }

    public bool ShowPassword { get => _showPassword; set => SetProperty(ref _showPassword, value); }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                SubmitAuthCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }

    public RelayCommand SelectLoginTabCommand { get; }
    public RelayCommand SelectRegisterTabCommand { get; }
    public RelayCommand SelectRecoverTabCommand { get; }
    public RelayCommand SelectLanguageCommand { get; }
    public RelayCommand SubmitAuthCommand { get; }
    public RelayCommand EnterPreviewWorkspaceCommand { get; }

    private void SwitchTab(AuthTabMode tab)
    {
        ActiveTab = tab;
        StatusMessage = string.Empty;
        IsStatusError = false;
    }

    private async Task SubmitAuthAsync()
    {
        if (!ValidationHelpers.IsValidEmail(Email))
        {
            SetStatus("Please enter a valid email address.", isError: true);
            return;
        }

        if (ActiveTab == AuthTabMode.Recover)
        {
            SetStatus("Email validated. Contact your system administrator or configure SMTP in DoctorX.API for password reset delivery.", isError: false);
            return;
        }

        if (ActiveTab == AuthTabMode.Register && string.IsNullOrWhiteSpace(FullName))
        {
            SetStatus("Please enter your full name to create an account.", isError: true);
            return;
        }

        var (isValidPwd, pwdError) = ValidationHelpers.ValidatePassword(Password);
        if (!isValidPwd)
        {
            SetStatus(pwdError, isError: true);
            return;
        }

        if (ActiveTab == AuthTabMode.Register && !string.Equals(Password, ConfirmPassword, StringComparison.Ordinal))
        {
            SetStatus("Passwords do not match.", isError: true);
            return;
        }

        if (_api is null)
        {
            SetStatus(_localization.GetString("Auth_BackendPendingNotice",
                "Form inputs validated. Backend authentication API (Phase 3) is not connected — use 'Enter Desktop Workspace' to explore offline."),
                isError: false);
            return;
        }

        IsBusy = true;
        try
        {
            AuthResponse result = ActiveTab == AuthTabMode.Register
                ? await _api.RegisterAsync(new RegisterRequest(FullName.Trim(), Email.Trim(), Password, SelectedLanguage.Code, null))
                : await _api.LoginAsync(new LoginRequest(Email.Trim(), Password));

            if (result.Success && result.User is not null)
            {
                _localization.SetLanguage(result.User.PreferredLanguageCode);
                SetStatus($"Signed in as {result.User.FullName}.", isError: false);
                _onEnterWorkspace();
            }
            else
            {
                SetStatus(result.ErrorMessage ?? "Authentication failed.", isError: true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        IsStatusError = isError;
    }
}
