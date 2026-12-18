using System.Collections.ObjectModel;
using DoctorX.Desktop.Commands;
using DoctorX.Desktop.Services;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;

namespace DoctorX.Desktop.ViewModels;

/// <summary>
/// Interactive Dashboard ViewModel: priority health topic search, quick shortcuts,
/// transparent notices, and empty-ready conversation history (no fake statistics).
/// </summary>
public sealed class DashboardViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private readonly IHealthContentService _contentService;
    private readonly Action _openEmergency;

    private string _searchQuery = string.Empty;
    private HealthTopicOverview? _selectedTopic;

    public DashboardViewModel(
        INavigationService navigation,
        IHealthContentService contentService,
        Action openEmergency)
    {
        _navigation = navigation;
        _contentService = contentService;
        _openEmergency = openEmergency;

        AllTopics = _contentService.GetPriorityTopics();
        FilteredTopics = new ObservableCollection<HealthTopicOverview>(AllTopics);
        Notices = new ObservableCollection<AppNotificationItem>(_contentService.GetInitialNotices());
        _selectedTopic = FilteredTopics.FirstOrDefault();

        OpenAiChatCommand = new RelayCommand(() => _navigation.NavigateTo(NavRoute.AiChat));
        OpenSymptomCheckerCommand = new RelayCommand(() => _navigation.NavigateTo(NavRoute.SymptomChecker));
        OpenHealthcareFinderCommand = new RelayCommand(() => _navigation.NavigateTo(NavRoute.HealthcareFinder));
        OpenMedicalLibraryCommand = new RelayCommand(() => _navigation.NavigateTo(NavRoute.MedicalLibrary));
        OpenEmergencyCommand = new RelayCommand(() => _openEmergency());
        SelectTopicCommand = new RelayCommand(topic =>
        {
            if (topic is HealthTopicOverview overview)
            {
                SelectedTopic = overview;
            }
        });
        ClearSearchCommand = new RelayCommand(() => SearchQuery = string.Empty);
    }

    public IReadOnlyList<HealthTopicOverview> AllTopics { get; }
    public ObservableCollection<HealthTopicOverview> FilteredTopics { get; }
    public ObservableCollection<AppNotificationItem> Notices { get; }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                ApplyFilter();
            }
        }
    }

    public HealthTopicOverview? SelectedTopic
    {
        get => _selectedTopic;
        set => SetProperty(ref _selectedTopic, value);
    }

    public RelayCommand OpenAiChatCommand { get; }
    public RelayCommand OpenSymptomCheckerCommand { get; }
    public RelayCommand OpenHealthcareFinderCommand { get; }
    public RelayCommand OpenMedicalLibraryCommand { get; }
    public RelayCommand OpenEmergencyCommand { get; }
    public RelayCommand SelectTopicCommand { get; }
    public RelayCommand ClearSearchCommand { get; }

    private void ApplyFilter()
    {
        FilteredTopics.Clear();
        var query = SearchQuery?.Trim() ?? string.Empty;

        var matches = string.IsNullOrEmpty(query)
            ? AllTopics
            : AllTopics.Where(t =>
                t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                t.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                t.Summary.Contains(query, StringComparison.OrdinalIgnoreCase));

        foreach (var item in matches)
        {
            FilteredTopics.Add(item);
        }

        if (SelectedTopic is null || !FilteredTopics.Contains(SelectedTopic))
        {
            SelectedTopic = FilteredTopics.FirstOrDefault();
        }
    }
}
