using System.Collections.ObjectModel;
using System.Windows;
using DoctorX.Desktop.Commands;
using DoctorX.Desktop.Services;
using DoctorX.Shared.Constants;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;

namespace DoctorX.Desktop.ViewModels;

public sealed record ChatBubbleMessage(
    Guid? MessageId,
    string Sender,
    string Body,
    string Timestamp,
    bool IsUser,
    bool IsSystemWarning,
    IReadOnlyList<CitationDto> Citations,
    string? TranslationWarning = null);

/// <summary>
/// Full AI Health Chat ViewModel: connects to DoctorX.API + DoctorX.AI when authenticated,
/// supports Stop Response, Copy, Source Citations, Feedback, Language Switching, and immediate
/// local Emergency Red-Flag safety checks even when offline.
/// </summary>
public sealed class AiChatViewModel : ObservableObject
{
    private readonly Action _openEmergency;
    private readonly ILocalizationService? _localization;
    private readonly IBackendApiClient? _api;
    private CancellationTokenSource? _activeCts;

    private Guid? _activeConversationId;
    private string _draftMessage = string.Empty;
    private bool _isClearConfirmVisible;
    private bool _isSending;
    private string _statusBanner = "Ready. Emergency keyword safety check runs locally at all times.";

    public AiChatViewModel(Action openEmergency, ILocalizationService? localization = null, IBackendApiClient? api = null)
    {
        _openEmergency = openEmergency;
        _localization = localization;
        _api = api;

        var initialStatus = _api is { IsAuthenticated: true }
            ? "Connected to DOCTOR X Backend API. Every response is grounded in approved clinical sources."
            : "Offline / Unauthenticated Mode: Sign in to connect to DoctorX.API & RAG AI, or test local Emergency Red-Flag detection.";

        _statusBanner = initialStatus;
        Messages = new ObservableCollection<ChatBubbleMessage>
        {
            new(null, "DOCTOR X",
                "Hello! I am DOCTOR X, your Smart Health Assistant. Ask a health question in your preferred language. I cite verified medical sources and never invent diagnoses.",
                "System", false, false, [])
        };

        SendMessageCommand = new RelayCommand(() => _ = SendMessageAsync(), () => !IsSending && !string.IsNullOrWhiteSpace(DraftMessage));
        StopResponseCommand = new RelayCommand(StopResponse, () => IsSending);
        NewConversationCommand = new RelayCommand(StartNewConversation);
        RequestClearCommand = new RelayCommand(() => IsClearConfirmVisible = true);
        ConfirmClearCommand = new RelayCommand(ConfirmClear);
        CancelClearCommand = new RelayCommand(() => IsClearConfirmVisible = false);
        CopyMessageCommand = new RelayCommand(p =>
        {
            if (p is string text && !string.IsNullOrEmpty(text))
            {
                Clipboard.SetText(text);
                StatusBanner = "Response copied to clipboard.";
            }
        });
        SendFeedbackCommand = new RelayCommand(p =>
        {
            if (p is ChatBubbleMessage msg && _api is { IsAuthenticated: true })
            {
                _ = _api.SubmitFeedbackAsync(new FeedbackRequest(msg.MessageId, "Helpful", null));
                StatusBanner = "Thank you — feedback recorded.";
            }
        });
        UseSamplePromptCommand = new RelayCommand(p =>
        {
            if (p is string prompt) DraftMessage = prompt;
        });
    }

    public ObservableCollection<ChatBubbleMessage> Messages { get; }

    public string DraftMessage
    {
        get => _draftMessage;
        set
        {
            if (SetProperty(ref _draftMessage, value))
            {
                SendMessageCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsSending
    {
        get => _isSending;
        private set
        {
            if (SetProperty(ref _isSending, value))
            {
                SendMessageCommand.RaiseCanExecuteChanged();
                StopResponseCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsClearConfirmVisible { get => _isClearConfirmVisible; set => SetProperty(ref _isClearConfirmVisible, value); }
    public string StatusBanner { get => _statusBanner; private set => SetProperty(ref _statusBanner, value); }

    public RelayCommand SendMessageCommand { get; }
    public RelayCommand StopResponseCommand { get; }
    public RelayCommand NewConversationCommand { get; }
    public RelayCommand RequestClearCommand { get; }
    public RelayCommand ConfirmClearCommand { get; }
    public RelayCommand CancelClearCommand { get; }
    public RelayCommand CopyMessageCommand { get; }
    public RelayCommand SendFeedbackCommand { get; }
    public RelayCommand UseSamplePromptCommand { get; }

    private void StopResponse()
    {
        _activeCts?.Cancel();
        StatusBanner = "Response cancelled by user.";
    }

    private async Task SendMessageAsync()
    {
        var text = DraftMessage.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var langCode = _localization?.CurrentLanguage.Code ?? "en";
        Messages.Add(new ChatBubbleMessage(null, "You", text, DateTime.Now.ToString("HH:mm"), true, false, []));
        DraftMessage = string.Empty;

        // Mandatory immediate local safety check before any network call
        var redFlags = EmergencyGuidanceCatalog.DetectRedFlags(text);
        if (redFlags.Count > 0)
        {
            var names = string.Join(", ", redFlags.Select(r => r.DefaultTitle));
            Messages.Add(new ChatBubbleMessage(
                null, "DOCTOR X SAFETY ALERT",
                $"Potential emergency warning sign detected ({names}). Do NOT wait for an AI response — seek immediate emergency medical care at the nearest hospital.",
                DateTime.Now.ToString("HH:mm"), false, true, []));
            _openEmergency();
            return;
        }

        if (_api is null || !_api.IsAuthenticated)
        {
            Messages.Add(new ChatBubbleMessage(
                null, "DOCTOR X (Offline / Guest Notice)",
                "You are currently in Offline Preview Mode (or DoctorX.API is not connected). Sign in against DoctorX.API with DoctorX.AI running to receive live RAG-grounded medical answers with citations.",
                DateTime.Now.ToString("HH:mm"), false, false, []));
            return;
        }

        IsSending = true;
        _activeCts = new CancellationTokenSource();
        try
        {
            if (_activeConversationId is null)
            {
                var title = text.Length > 42 ? text[..42] + "..." : text;
                var conv = await _api.CreateConversationAsync(new CreateConversationRequest(title, langCode), _activeCts.Token);
                if (conv is null)
                {
                    StatusBanner = "Could not create conversation on DoctorX.API.";
                    return;
                }
                _activeConversationId = conv.Id;
            }

            var turn = await _api.SendChatMessageAsync(_activeConversationId.Value, new SendChatMessageRequest(text, langCode), _activeCts.Token);
            if (turn is null)
            {
                StatusBanner = "Connection error communicating with DoctorX.API.";
                return;
            }

            var a = turn.AssistantMessage;
            Messages.Add(new ChatBubbleMessage(
                a.Id, "DOCTOR X", a.Content, a.CreatedAt.LocalDateTime.ToString("HH:mm"),
                false, a.EmergencyTriggered, a.Citations, a.TranslationWarning));

            if (a.EmergencyTriggered)
            {
                _openEmergency();
            }

            StatusBanner = turn.BackendAiConnected
                ? "Response grounded in approved clinical sources."
                : "DoctorX.API responded, but DoctorX.AI service is offline.";
        }
        catch (OperationCanceledException)
        {
            Messages.Add(new ChatBubbleMessage(null, "DOCTOR X", "Generation stopped.", DateTime.Now.ToString("HH:mm"), false, false, []));
        }
        finally
        {
            IsSending = false;
            _activeCts?.Dispose();
            _activeCts = null;
        }
    }

    private void StartNewConversation()
    {
        _activeConversationId = null;
        ConfirmClear();
    }

    private void ConfirmClear()
    {
        _activeConversationId = null;
        Messages.Clear();
        Messages.Add(new ChatBubbleMessage(
            null, "DOCTOR X", "Started a new conversation session.", DateTime.Now.ToString("HH:mm"), false, false, []));
        IsClearConfirmVisible = false;
    }
}

public sealed class SymptomCheckerViewModel : ObservableObject
{
    private readonly Action _openEmergency;
    private readonly ILocalizationService? _localization;
    private readonly IBackendApiClient? _api;

    private int _currentStep = 1;
    private string _symptomDescription = string.Empty;
    private string _selectedDuration = "Less than 24 hours";
    private string _selectedSeverity = "Mild";
    private string _selectedAgeGroup = "Adult (18–64)";
    private string _additionalContext = string.Empty;
    private bool _hasEmergencyFlag;
    private SymptomEvaluationResponse? _evaluationResult;

    public SymptomCheckerViewModel(Action openEmergency, ILocalizationService? localization = null, IBackendApiClient? api = null)
    {
        _openEmergency = openEmergency;
        _localization = localization;
        _api = api;

        Durations = ["Less than 24 hours", "1–3 days", "4–7 days", "More than 1 week"];
        Severities = ["Mild", "Moderate", "Severe"];
        AgeGroups = ["Child (Under 12)", "Adolescent (12–17)", "Adult (18–64)", "Older Adult (65+)", "Pregnant"];
        QuickSymptomTags = ["Fever", "Headache", "Cough", "Fatigue", "Difficulty breathing", "Severe chest pain"];

        NextStepCommand = new RelayCommand(() => _ = NextStepAsync(), () => CurrentStep < 4);
        PreviousStepCommand = new RelayCommand(PreviousStep, () => CurrentStep > 1);
        ResetCommand = new RelayCommand(Reset);
        AppendSymptomTagCommand = new RelayCommand(tag =>
        {
            if (tag is string s)
            {
                SymptomDescription = string.IsNullOrWhiteSpace(SymptomDescription) ? s : $"{SymptomDescription}, {s}";
            }
        });
        TriggerEmergencyGuideCommand = new RelayCommand(() => _openEmergency());
    }

    public IReadOnlyList<string> Durations { get; }
    public IReadOnlyList<string> Severities { get; }
    public IReadOnlyList<string> AgeGroups { get; }
    public IReadOnlyList<string> QuickSymptomTags { get; }

    public int CurrentStep
    {
        get => _currentStep;
        private set
        {
            if (SetProperty(ref _currentStep, value))
            {
                OnPropertyChanged(nameof(IsStep1));
                OnPropertyChanged(nameof(IsStep2));
                OnPropertyChanged(nameof(IsStep3));
                OnPropertyChanged(nameof(IsStep4));
                NextStepCommand.RaiseCanExecuteChanged();
                PreviousStepCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsStep1 => CurrentStep == 1;
    public bool IsStep2 => CurrentStep == 2;
    public bool IsStep3 => CurrentStep == 3;
    public bool IsStep4 => CurrentStep == 4;

    public string SymptomDescription
    {
        get => _symptomDescription;
        set
        {
            if (SetProperty(ref _symptomDescription, value)) EvaluateEmergencyFlags();
        }
    }

    public string SelectedDuration { get => _selectedDuration; set => SetProperty(ref _selectedDuration, value); }
    public string SelectedSeverity { get => _selectedSeverity; set => SetProperty(ref _selectedSeverity, value); }
    public string SelectedAgeGroup { get => _selectedAgeGroup; set => SetProperty(ref _selectedAgeGroup, value); }
    public string AdditionalContext { get => _additionalContext; set => SetProperty(ref _additionalContext, value); }

    public bool HasEmergencyFlag { get => _hasEmergencyFlag; private set => SetProperty(ref _hasEmergencyFlag, value); }
    public SymptomEvaluationResponse? EvaluationResult { get => _evaluationResult; private set => SetProperty(ref _evaluationResult, value); }

    public RelayCommand NextStepCommand { get; }
    public RelayCommand PreviousStepCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand AppendSymptomTagCommand { get; }
    public RelayCommand TriggerEmergencyGuideCommand { get; }

    private void EvaluateEmergencyFlags()
    {
        HasEmergencyFlag = EmergencyGuidanceCatalog.DetectRedFlags(SymptomDescription).Count > 0;
    }

    private async Task NextStepAsync()
    {
        EvaluateEmergencyFlags();
        if (HasEmergencyFlag)
        {
            _openEmergency();
            return;
        }

        if (CurrentStep == 3)
        {
            if (_api is { IsAuthenticated: true })
            {
                EvaluationResult = await _api.EvaluateSymptomsAsync(new SymptomEvaluationRequest(
                    SymptomDescription, SelectedDuration, SelectedSeverity, SelectedAgeGroup, AdditionalContext,
                    _localization?.CurrentLanguage.Code ?? "en"));
                if (EvaluationResult is { EmergencyTriggered: true })
                {
                    HasEmergencyFlag = true;
                    _openEmergency();
                    return;
                }
            }
            CurrentStep = 4;
            return;
        }

        if (CurrentStep < 4) CurrentStep++;
    }

    private void PreviousStep()
    {
        if (CurrentStep > 1) CurrentStep--;
    }

    private void Reset()
    {
        SymptomDescription = string.Empty;
        AdditionalContext = string.Empty;
        SelectedDuration = Durations[0];
        SelectedSeverity = Severities[0];
        SelectedAgeGroup = AgeGroups[2];
        HasEmergencyFlag = false;
        EvaluationResult = null;
        CurrentStep = 1;
    }
}

public sealed class MedicalLibraryViewModel : ObservableObject
{
    private readonly IHealthContentService _contentService;
    private readonly IBackendApiClient? _api;
    private string _searchText = string.Empty;
    private string _selectedCategory = "All";
    private string _statusMessage = "Showing local educational catalog. Connect to DoctorX.API to browse approved clinical documents.";

    public MedicalLibraryViewModel(IHealthContentService contentService, IBackendApiClient? api = null)
    {
        _contentService = contentService;
        _api = api;
        Categories = ["All", "Infectious Disease", "Respiratory & Infectious", "Maternal & Pediatrics", "Chronic Care", "Chronic Care & Nutrition", "Water, Sanitation & Hygiene", "National Clinical Guidelines"];
        FilteredTopics = new ObservableCollection<HealthTopicOverview>(_contentService.GetPriorityTopics());
        ApprovedBackendDocuments = new ObservableCollection<MedicalDocumentDto>();
        RefreshFromBackendCommand = new RelayCommand(() => _ = LoadBackendDocumentsAsync());
        _ = LoadBackendDocumentsAsync();
    }

    public IReadOnlyList<string> Categories { get; }
    public ObservableCollection<HealthTopicOverview> FilteredTopics { get; }
    public ObservableCollection<MedicalDocumentDto> ApprovedBackendDocuments { get; }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                RefreshLocal();
                _ = LoadBackendDocumentsAsync();
            }
        }
    }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                RefreshLocal();
                _ = LoadBackendDocumentsAsync();
            }
        }
    }

    public RelayCommand RefreshFromBackendCommand { get; }

    private async Task LoadBackendDocumentsAsync()
    {
        if (_api is null) return;
        var docs = await _api.GetApprovedLibraryAsync(SearchText, SelectedCategory, "All");
        ApprovedBackendDocuments.Clear();
        foreach (var doc in docs) ApprovedBackendDocuments.Add(doc);
        StatusMessage = docs.Count > 0
            ? $"Loaded {docs.Count} approved clinical document(s) from DoctorX.API."
            : "Connected/Checked DoctorX.API: No approved uploaded documents yet (or backend offline). Showing local priority topics below.";
    }

    private void RefreshLocal()
    {
        FilteredTopics.Clear();
        foreach (var item in _contentService.GetPriorityTopics())
        {
            bool categoryMatch = SelectedCategory == "All" || item.Category == SelectedCategory;
            bool textMatch = string.IsNullOrWhiteSpace(SearchText) ||
                             item.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                             item.Summary.Contains(SearchText, StringComparison.OrdinalIgnoreCase);

            if (categoryMatch && textMatch) FilteredTopics.Add(item);
        }
    }
}

public sealed class TraditionalModernViewModel : ObservableObject
{
    private readonly IBackendApiClient? _api;

    public TraditionalModernViewModel(IBackendApiClient? api = null)
    {
        _api = api;
        Topics = new ObservableCollection<TraditionalModernGuidanceDto>();
        _ = LoadAsync();
    }

    public ObservableCollection<TraditionalModernGuidanceDto> Topics { get; }

    public string ModernOverview =>
        "Evidence-based clinical guidance derived from Ethiopian Ministry of Health protocols, WHO recommendations, peer-reviewed studies, and accredited medical textbooks.";

    public string TraditionalOverview =>
        "Ethiopian traditional healthcare practices and medicinal plant research are presented with explicit evidence grading, interaction warnings, and safety boundaries. Traditional remedies must never replace prescribed emergency or chronic medical care.";

    private async Task LoadAsync()
    {
        if (_api is null) return;
        var list = await _api.GetGuidanceTopicsAsync();
        Topics.Clear();
        foreach (var t in list) Topics.Add(t);
    }
}

public sealed class HealthcareFinderViewModel : ObservableObject
{
    private readonly IBackendApiClient? _api;
    private string _cityQuery = "Addis Ababa";
    private string _selectedFacilityType = "All";
    private string _searchNote = "Ready to search Ethiopian healthcare facilities via DoctorX.API.";

    public HealthcareFinderViewModel(IBackendApiClient? api = null)
    {
        _api = api;
        FacilityTypes = ["All", "Hospital", "Government Health Center", "Private Clinic", "Pharmacy", "Laboratory"];
        Facilities = new ObservableCollection<HealthcareFacilityDto>();
        SearchCommand = new RelayCommand(() => _ = SearchAsync());
        _ = SearchAsync();
    }

    public IReadOnlyList<string> FacilityTypes { get; }
    public ObservableCollection<HealthcareFacilityDto> Facilities { get; }
    public string CityQuery { get => _cityQuery; set => SetProperty(ref _cityQuery, value); }
    public string SelectedFacilityType { get => _selectedFacilityType; set => SetProperty(ref _selectedFacilityType, value); }
    public string SearchNote { get => _searchNote; private set => SetProperty(ref _searchNote, value); }
    public RelayCommand SearchCommand { get; }

    private async Task SearchAsync()
    {
        if (_api is null)
        {
            SearchNote = "Backend API unavailable. Cannot search verified facility directory.";
            return;
        }

        var result = await _api.SearchFacilitiesAsync(CityQuery, SelectedFacilityType);
        Facilities.Clear();
        if (result is null)
        {
            SearchNote = "DoctorX.API is offline. Start DoctorX.API (and optionally configure GOOGLE_MAPS_API_KEY) to search facilities.";
            return;
        }

        foreach (var f in result.Facilities) Facilities.Add(f);
        SearchNote = result.StatusNote;
    }
}

public sealed class AppointmentsViewModel : ObservableObject
{
    private readonly IBackendApiClient? _api;
    private string _serviceName = "General Outpatient Consultation";
    private string _notes = string.Empty;
    private DateTime _requestedDate = DateTime.Today.AddDays(1);
    private HealthcareFacilityDto? _selectedFacility;
    private string _statusMessage = "Appointments stay 'PendingFacilityConfirmation' until confirmed by the participating healthcare facility.";

    public AppointmentsViewModel(IBackendApiClient? api = null)
    {
        _api = api;
        ParticipatingFacilities = new ObservableCollection<HealthcareFacilityDto>();
        MyAppointments = new ObservableCollection<AppointmentDto>();
        RefreshCommand = new RelayCommand(() => _ = LoadAsync());
        SubmitRequestCommand = new RelayCommand(() => _ = SubmitAsync());
        CancelAppointmentCommand = new RelayCommand(p => { if (p is Guid id) _ = CancelAsync(id); });
        _ = LoadAsync();
    }

    public ObservableCollection<HealthcareFacilityDto> ParticipatingFacilities { get; }
    public ObservableCollection<AppointmentDto> MyAppointments { get; }
    public HealthcareFacilityDto? SelectedFacility { get => _selectedFacility; set => SetProperty(ref _selectedFacility, value); }
    public string ServiceName { get => _serviceName; set => SetProperty(ref _serviceName, value); }
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }
    public DateTime RequestedDate { get => _requestedDate; set => SetProperty(ref _requestedDate, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string PhaseNotice => StatusMessage;

    public RelayCommand RefreshCommand { get; }
    public RelayCommand SubmitRequestCommand { get; }
    public RelayCommand CancelAppointmentCommand { get; }

    private async Task LoadAsync()
    {
        if (_api is null) return;
        var facRes = await _api.SearchFacilitiesAsync("", "All");
        ParticipatingFacilities.Clear();
        if (facRes is not null)
        {
            foreach (var f in facRes.Facilities.Where(x => x.IsParticipatingBooking))
            {
                ParticipatingFacilities.Add(f);
            }
            SelectedFacility ??= ParticipatingFacilities.FirstOrDefault();
        }

        var appts = await _api.GetAppointmentsAsync();
        MyAppointments.Clear();
        foreach (var a in appts) MyAppointments.Add(a);
    }

    private async Task SubmitAsync()
    {
        if (_api is null || !_api.IsAuthenticated)
        {
            StatusMessage = "Please sign in first to submit an appointment request.";
            return;
        }
        if (SelectedFacility is null)
        {
            StatusMessage = "Please select a participating healthcare facility.";
            return;
        }

        var (ok, _, err) = await _api.RequestAppointmentAsync(
            new CreateAppointmentRequest(SelectedFacility.Id, ServiceName, new DateTimeOffset(RequestedDate), Notes));
        StatusMessage = ok
            ? "Appointment request submitted (Status: PendingFacilityConfirmation)."
            : $"Request failed: {err}";
        await LoadAsync();
    }

    private async Task CancelAsync(Guid id)
    {
        if (_api is null) return;
        if (await _api.CancelAppointmentAsync(id))
        {
            StatusMessage = "Appointment request cancelled.";
            await LoadAsync();
        }
    }
}

public sealed class HistoryViewModel : ObservableObject
{
    private readonly IBackendApiClient? _api;
    private readonly INavigationService? _nav;
    private string _phaseNotice = "Sign in to load your persisted conversation history from SQL Server.";

    public HistoryViewModel(IBackendApiClient? api = null, INavigationService? nav = null)
    {
        _api = api;
        _nav = nav;
        Conversations = new ObservableCollection<ConversationDto>();
        RefreshCommand = new RelayCommand(() => _ = LoadAsync());
        DeleteCommand = new RelayCommand(p => { if (p is Guid id) _ = DeleteAsync(id); });
        OpenChatCommand = new RelayCommand(() => _nav?.NavigateTo(NavRoute.AiChat));
        _ = LoadAsync();
    }

    public ObservableCollection<ConversationDto> Conversations { get; }
    public string PhaseNotice { get => _phaseNotice; private set => SetProperty(ref _phaseNotice, value); }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand OpenChatCommand { get; }

    private async Task LoadAsync()
    {
        if (_api is null || !_api.IsAuthenticated)
        {
            PhaseNotice = "Sign in to view your saved conversations from SQL Server.";
            return;
        }
        var items = await _api.GetConversationsAsync();
        Conversations.Clear();
        foreach (var item in items) Conversations.Add(item);
        PhaseNotice = items.Count == 0 ? "No saved conversations yet." : $"Loaded {items.Count} conversation(s).";
    }

    private async Task DeleteAsync(Guid id)
    {
        if (_api is null) return;
        if (await _api.DeleteConversationAsync(id))
        {
            await LoadAsync();
        }
    }
}

public sealed class ProfileViewModel : ObservableObject
{
    private readonly ILocalizationService _localization;
    private readonly IBackendApiClient? _api;
    private string _displayName;
    private string _region;

    public ProfileViewModel(ILocalizationService localization, IBackendApiClient? api = null)
    {
        _localization = localization;
        _api = api;
        _displayName = api?.CurrentUser?.FullName ?? "Offline Preview User";
        _region = api?.CurrentUser?.Region ?? "Not specified (optional)";
        _localization.LanguageChanged += (_, _) => OnPropertyChanged(nameof(CurrentLanguageDisplay));
    }

    public string DisplayName { get => _displayName; set => SetProperty(ref _displayName, value); }
    public string Region { get => _region; set => SetProperty(ref _region, value); }
    public string CurrentLanguageDisplay => $"{_localization.CurrentLanguage.NativeName} ({_localization.CurrentLanguage.EnglishName})";
    public string AccountRole => _api?.CurrentUser is { } u ? u.Role.ToString() : "Offline Preview Mode";
}

public sealed class SettingsViewModel : ObservableObject
{
    private readonly IThemeService _themeService;
    private readonly ILocalizationService _localizationService;

    public SettingsViewModel(IThemeService themeService, ILocalizationService localizationService)
    {
        _themeService = themeService;
        _localizationService = localizationService;

        SetLightThemeCommand = new RelayCommand(() => _themeService.SetTheme(AppThemeMode.Light));
        SetDarkThemeCommand = new RelayCommand(() => _themeService.SetTheme(AppThemeMode.Dark));
        SetFontCompactCommand = new RelayCommand(() => _themeService.SetFontScale(FontScalePreset.Compact));
        SetFontStandardCommand = new RelayCommand(() => _themeService.SetFontScale(FontScalePreset.Standard));
        SetFontLargeCommand = new RelayCommand(() => _themeService.SetFontScale(FontScalePreset.AccessibleLarge));

        _themeService.ThemeChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(CurrentThemeLabel));
            OnPropertyChanged(nameof(CurrentFontScaleLabel));
        };
        _localizationService.LanguageChanged += (_, _) => OnPropertyChanged(nameof(SelectedLanguage));
    }

    public IReadOnlyList<SupportedLanguage> PrimaryLanguages => _localizationService.AvailableLanguages;
    public IReadOnlyList<SupportedLanguage> PlannedLanguages => LanguageCatalog.PlannedLanguages;

    public SupportedLanguage SelectedLanguage
    {
        get => _localizationService.CurrentLanguage;
        set
        {
            if (value is not null && value.Code != _localizationService.CurrentLanguage.Code)
            {
                _localizationService.SetLanguage(value.Code);
                OnPropertyChanged();
            }
        }
    }

    public string CurrentThemeLabel => _themeService.CurrentTheme.ToString();
    public string CurrentFontScaleLabel => _themeService.CurrentFontScale.ToString();

    public RelayCommand SetLightThemeCommand { get; }
    public RelayCommand SetDarkThemeCommand { get; }
    public RelayCommand SetFontCompactCommand { get; }
    public RelayCommand SetFontStandardCommand { get; }
    public RelayCommand SetFontLargeCommand { get; }
}

public sealed class AdminPortalViewModel : ObservableObject
{
    private readonly IBackendApiClient? _api;
    private string _uploadFilePath = string.Empty;
    private string _docTitle = string.Empty;
    private string _docAuthors = string.Empty;
    private string _institution = "Ethiopian Ministry of Health (MoH)";
    private string _languageCode = "en";
    private int _sourceTier = 1;
    private bool _isTraditional;
    private string _statusMessage = "Administrator or MedicalReviewer account required to manage documents and approvals.";
    private SystemHealthDto? _health;

    public AdminPortalViewModel(IBackendApiClient? api = null)
    {
        _api = api;
        Documents = new ObservableCollection<MedicalDocumentDto>();
        Translations = new ObservableCollection<TranslationReviewDto>();
        AuditLogs = new ObservableCollection<AuditLogDto>();

        RefreshCommand = new RelayCommand(() => _ = LoadAllAsync());
        BrowseFileCommand = new RelayCommand(BrowseFile);
        UploadDocumentCommand = new RelayCommand(() => _ = UploadAsync());
        ApproveDocumentCommand = new RelayCommand(p => { if (p is Guid id) _ = ReviewDocAsync(id, true); });
        RejectDocumentCommand = new RelayCommand(p => { if (p is Guid id) _ = ReviewDocAsync(id, false); });
        ApproveTranslationCommand = new RelayCommand(p => { if (p is TranslationReviewDto tr) _ = ApproveTranslationAsync(tr); });

        _ = LoadAllAsync();
    }

    public ObservableCollection<MedicalDocumentDto> Documents { get; }
    public ObservableCollection<TranslationReviewDto> Translations { get; }
    public ObservableCollection<AuditLogDto> AuditLogs { get; }
    public SystemHealthDto? Health { get => _health; private set => SetProperty(ref _health, value); }

    public string UploadFilePath { get => _uploadFilePath; set => SetProperty(ref _uploadFilePath, value); }
    public string DocTitle { get => _docTitle; set => SetProperty(ref _docTitle, value); }
    public string DocAuthors { get => _docAuthors; set => SetProperty(ref _docAuthors, value); }
    public string Institution { get => _institution; set => SetProperty(ref _institution, value); }
    public string LanguageCode { get => _languageCode; set => SetProperty(ref _languageCode, value); }
    public int SourceTier { get => _sourceTier; set => SetProperty(ref _sourceTier, value); }
    public bool IsTraditional { get => _isTraditional; set => SetProperty(ref _isTraditional, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string PhaseNotice => StatusMessage;

    public RelayCommand RefreshCommand { get; }
    public RelayCommand BrowseFileCommand { get; }
    public RelayCommand UploadDocumentCommand { get; }
    public RelayCommand ApproveDocumentCommand { get; }
    public RelayCommand RejectDocumentCommand { get; }
    public RelayCommand ApproveTranslationCommand { get; }

    private void BrowseFile()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Medical Documents (*.pdf;*.docx;*.txt;*.md;*.html)|*.pdf;*.docx;*.txt;*.md;*.html"
        };
        if (dlg.ShowDialog() == true)
        {
            UploadFilePath = dlg.FileName;
            if (string.IsNullOrWhiteSpace(DocTitle))
            {
                DocTitle = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
            }
        }
    }

    private async Task LoadAllAsync()
    {
        if (_api is null) return;
        Health = await _api.GetHealthAsync();

        if (!_api.IsAuthenticated)
        {
            StatusMessage = "Sign in with an Administrator or MedicalReviewer account to load protected workflows.";
            return;
        }

        var docs = await _api.AdminGetDocumentsAsync();
        Documents.Clear();
        foreach (var d in docs) Documents.Add(d);

        var trs = await _api.AdminGetTranslationsAsync();
        Translations.Clear();
        foreach (var t in trs) Translations.Add(t);

        var logs = await _api.AdminGetAuditLogsAsync();
        AuditLogs.Clear();
        foreach (var l in logs) AuditLogs.Add(l);

        StatusMessage = $"Admin data refreshed. Documents: {Documents.Count}, Translations: {Translations.Count}, Audit entries: {AuditLogs.Count}.";
    }

    private async Task UploadAsync()
    {
        if (_api is null || !_api.IsAuthenticated)
        {
            StatusMessage = "Authentication required to upload documents.";
            return;
        }
        if (string.IsNullOrWhiteSpace(UploadFilePath) || !System.IO.File.Exists(UploadFilePath))
        {
            StatusMessage = "Please select a valid PDF, DOCX, TXT, MD, or HTML file.";
            return;
        }

        var (ok, _, err) = await _api.AdminUploadDocumentAsync(UploadFilePath, DocTitle, DocAuthors, Institution, 1, LanguageCode, SourceTier, IsTraditional);
        StatusMessage = ok ? "Document uploaded (Pending Medical Reviewer Approval)." : $"Upload failed: {err}";
        await LoadAllAsync();
    }

    private async Task ReviewDocAsync(Guid versionId, bool approve)
    {
        if (_api is null) return;
        if (await _api.AdminReviewDocumentAsync(versionId, new ApproveDocumentRequest(approve, approve ? null : "Rejected by reviewer", true)))
        {
            StatusMessage = approve ? "Document approved for patient RAG." : "Document rejected.";
            await LoadAllAsync();
        }
    }

    private async Task ApproveTranslationAsync(TranslationReviewDto tr)
    {
        if (_api is null) return;
        if (await _api.AdminReviewTranslationAsync(tr.Id, new UpdateTranslationReviewRequest(tr.TranslatedTerm, true, false, tr.SafetyNote)))
        {
            StatusMessage = $"Approved translation for '{tr.TermKey}' ({tr.TargetLanguage}).";
            await LoadAllAsync();
        }
    }
}
