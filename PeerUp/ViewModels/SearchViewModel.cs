using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class SearchViewModel : ViewModelBase
{
    private readonly ISearchService _searchService;
    private readonly IRequestService _requestService;
    private readonly IProfileService? _profileService;
    private readonly IModerationService? _moderationService;

    private int _currentUserId;
    private int _filterVersion;
    private CancellationTokenSource? _filterCts;

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private Subject? _selectedSubject;
    [ObservableProperty] private StudyGoal? _selectedGoal;
    [ObservableProperty] private string? _selectedScheduleFilter;
    [ObservableProperty] private MatchResult? _selectedCandidate;
    [ObservableProperty] private string _reportReason = string.Empty;
    [ObservableProperty] private bool _isCandidateModalOpen;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isReporting;
    [ObservableProperty] private bool _isProfileIncomplete;
    [ObservableProperty] private bool _isRequestAlreadySent;
    [ObservableProperty] private string? _statusMessage;

    public SearchViewModel(ISearchService searchService, IRequestService requestService)
        : this(searchService, requestService, null, null)
    {
    }

    public SearchViewModel(
        ISearchService searchService,
        IRequestService requestService,
        IProfileService? profileService)
        : this(searchService, requestService, profileService, null)
    {
    }

    public SearchViewModel(
        ISearchService searchService,
        IRequestService requestService,
        IProfileService? profileService,
        IModerationService? moderationService)
    {
        _searchService = searchService;
        _requestService = requestService;
        _profileService = profileService;
        _moderationService = moderationService;
    }

    public ObservableCollection<MatchResult> Candidates { get; } = [];
    public ObservableCollection<Subject> Subjects { get; } = [];
    public ObservableCollection<StudyGoal> Goals { get; } = [];

    public int CandidatesCount => Candidates.Count;
    public bool HasResults => !IsLoading && Candidates.Count > 0;
    public bool IsEmpty => !IsLoading && Candidates.Count == 0 && !IsProfileIncomplete;
    public string ResultsSummaryText => IsLoading
        ? "Поиск..."
        : IsProfileIncomplete
            ? "Заполните профиль для подбора"
            : $"Найдено студентов: {Candidates.Count}";

    public IReadOnlyList<string> ScheduleFilters { get; } =
    [
        "Все слоты",
        "Будни (вечер)",
        "Выходные",
        "Свободных ≥ 2 ч"
    ];

    partial void OnSelectedSubjectChanged(Subject? value) => QueueFilterRefresh();
    partial void OnSelectedGoalChanged(StudyGoal? value) => QueueFilterRefresh();
    partial void OnSelectedScheduleFilterChanged(string? value) => QueueFilterRefresh();

    partial void OnIsLoadingChanged(bool value)
    {
        NotifyCollectionStateChanged();
        SearchCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsProfileIncompleteChanged(bool value) => NotifyCollectionStateChanged();

    public async Task LoadCandidatesAsync(int currentUserId, Profile? currentProfile = null)
    {
        _currentUserId = currentUserId;
        IsLoading = true;
        StatusMessage = null;

        try
        {
            var profile = currentProfile;
            if (profile == null && _profileService != null)
                profile = await _profileService.GetProfileAsync(currentUserId);

            IsProfileIncomplete = profile == null
                || profile.ProfileSubjects.Count == 0
                || profile.AvailabilitySlots.Count == 0;

            if (_profileService != null)
            {
                var allSubjects = await _profileService.GetSubjectAsync();
                var allGoals = await _profileService.GetStudyGoalAsync();
                PopulateFilterOptionsFromCatalog(allSubjects, allGoals);
            }

            var items = await _searchService.GetRecommendedCandidatesAsync(currentUserId) ?? [];
            if (_profileService == null)
                PopulateFilterOptions(items);

            await ApplyFiltersCoreAsync(CancellationToken.None);
        }
        catch (Exception)
        {
            StatusMessage = "Не удалось загрузить кандидатов.";
            IsProfileIncomplete = false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private Task SearchAsync() => ApplyFiltersCoreAsync(CancellationToken.None);

    private bool CanSearch() => _currentUserId != 0 && !IsLoading;

    [RelayCommand]
    private Task ApplyFiltersAsync() => ApplyFiltersCoreAsync(CancellationToken.None);

    [RelayCommand]
    private async Task ResetFiltersAsync()
    {
        _filterCts?.Cancel();
        _filterVersion++;

        SearchQuery = string.Empty;
        SelectedSubject = null;
        SelectedGoal = null;
        SelectedScheduleFilter = null;

        await ApplyFiltersCoreAsync(CancellationToken.None);
    }

    [RelayCommand]
    private async Task OpenCandidateModalAsync(MatchResult? candidate)
    {
        if (!TryGetTargetUserId(candidate, out int targetUserId)) return;

        SelectedCandidate = candidate;
        ReportReason = string.Empty;
        IsCandidateModalOpen = true;
        StatusMessage = null;

        try
        {
            IsRequestAlreadySent = await _requestService.HasActiveRequestAsync(_currentUserId, targetUserId);
        }
        catch (Exception)
        {
            IsRequestAlreadySent = false;
            StatusMessage = "Не удалось проверить статус заявки.";
        }
    }

    [RelayCommand]
    private void CloseCandidateModal() => IsCandidateModalOpen = false;

    [RelayCommand]
    private async Task SendRequestAsync(MatchResult? candidate = null)
    {
        var target = candidate ?? SelectedCandidate;
        if (target == null || !TryGetTargetUserId(target, out int targetUserId)) return;

        SelectedCandidate = target;

        try
        {
            if (await _requestService.HasActiveRequestAsync(_currentUserId, targetUserId))
            {
                IsRequestAlreadySent = true;
                StatusMessage = "Запрос уже отправлен";
                return;
            }

            int matchScore = (int)Math.Round(target.Score * 100);
            var created = await _requestService.SendRequestAsync(_currentUserId, targetUserId, matchScore);
            IsRequestAlreadySent = created != null;
            StatusMessage = created != null ? "Запрос отправлен" : "Не удалось отправить заявку.";
        }
        catch (Exception)
        {
            StatusMessage = "Конфликт при отправке заявки.";
        }
    }


    [RelayCommand(CanExecute = nameof(CanReportCandidate))]
    private async Task ReportCandidateAsync(MatchResult? candidate = null)
    {
        var target = candidate ?? SelectedCandidate;
        if (!TryGetTargetUserId(target, out int targetUserId)) return;

        if (_moderationService == null)
        {
            StatusMessage = "Сервис модерации не подключён.";
            return;
        }

        var reason = ReportReason.Trim();
        if (string.IsNullOrWhiteSpace(reason))
        {
            StatusMessage = "Укажите причину жалобы.";
            return;
        }

        IsReporting = true;
        ReportCandidateCommand.NotifyCanExecuteChanged();

        try
        {
            var complaint = await _moderationService.SubmitComplaintAsync(
                _currentUserId,
                targetUserId,
                reason);

            if (complaint != null)
            {
                ReportReason = string.Empty;
                StatusMessage = "Жалоба отправлена на модерацию.";
            }
            else
            {
                StatusMessage = "Не удалось отправить жалобу.";
            }
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (Exception)
        {
            StatusMessage = "Ошибка при отправке жалобы.";
        }
        finally
        {
            IsReporting = false;
            ReportCandidateCommand.NotifyCanExecuteChanged();
        }
    }

    private bool CanReportCandidate() => _currentUserId != 0 && !IsReporting;

    private void QueueFilterRefresh()
    {
        if (_currentUserId == 0) return;

        _filterCts?.Cancel();
        _filterCts?.Dispose();
        _filterCts = new CancellationTokenSource();

        _ = ApplyFiltersCoreAsync(_filterCts.Token);
    }

    private async Task ApplyFiltersCoreAsync(CancellationToken ct)
    {
        if (_currentUserId == 0) return;

        int version = ++_filterVersion;
        IsLoading = true;
        StatusMessage = null;

        try
        {
            var filtered = await _searchService.SearchByFiltersAsync(
                _currentUserId,
                SearchQuery,
                SelectedSubject?.Id,
                SelectedGoal?.Id);

            if (ct.IsCancellationRequested || version != _filterVersion) return;

            Candidates.Clear();
            foreach (var candidate in ApplyScheduleFilter(filtered ?? []))
                Candidates.Add(candidate);

            NotifyCollectionStateChanged();
        }
        catch (OperationCanceledException)
        {
            // Устаревший запрос отменён при новой смене фильтров
        }
        catch (Exception)
        {
            if (version == _filterVersion)
                StatusMessage = "Ошибка при фильтрации списка.";
        }
        finally
        {
            if (version == _filterVersion)
                IsLoading = false;
        }
    }

    private void PopulateFilterOptionsFromCatalog(
        IEnumerable<Subject> subjects,
        IEnumerable<StudyGoal> goals)
    {
        var previousSubjectId = SelectedSubject?.Id;
        var previousGoalId = SelectedGoal?.Id;

        Subjects.Clear();
        foreach (var subject in subjects)
            Subjects.Add(subject);

        Goals.Clear();
        foreach (var goal in goals)
            Goals.Add(goal);

        SelectedSubject = Subjects.FirstOrDefault(s => s.Id == previousSubjectId);
        SelectedGoal = Goals.FirstOrDefault(g => g.Id == previousGoalId);
    }

    private void PopulateFilterOptions(IEnumerable<MatchResult> items)
    {
        var previousSubjectId = SelectedSubject?.Id;
        var previousGoalId = SelectedGoal?.Id;

        Subjects.Clear();
        Goals.Clear();

        var profileSubjects = items
            .SelectMany(m => m.Candidate?.Profile?.ProfileSubjects ?? [])
            .ToList();

        foreach (var subject in profileSubjects
            .Select(ps => ps.Subject)
            .Where(s => s != null)
            .GroupBy(s => s!.Id)
            .Select(g => g.First()!))
        {
            Subjects.Add(subject);
        }

        foreach (var goal in profileSubjects
            .Select(ps => ps.StudyGoal)
            .Where(g => g != null)
            .GroupBy(g => g!.Id)
            .Select(g => g.First()!))
        {
            Goals.Add(goal);
        }

        SelectedSubject = Subjects.FirstOrDefault(s => s.Id == previousSubjectId);
        SelectedGoal = Goals.FirstOrDefault(g => g.Id == previousGoalId);
    }

    private bool TryGetTargetUserId(MatchResult? candidate, out int targetUserId)
    {
        targetUserId = candidate?.Candidate?.Id ?? 0;
        return _currentUserId != 0 && targetUserId > 0;
    }

    private void NotifyCollectionStateChanged()
    {
        OnPropertyChanged(nameof(CandidatesCount));
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ResultsSummaryText));
    }

    private IEnumerable<MatchResult> ApplyScheduleFilter(IEnumerable<MatchResult> source)
    {
        if (string.IsNullOrWhiteSpace(SelectedScheduleFilter) || SelectedScheduleFilter == "Все слоты")
            return source;

        return SelectedScheduleFilter switch
        {
            "Будни (вечер)" => source.Where(m => HasSlot(m, isWeekend: false, eveningOnly: true)),
            "Выходные" => source.Where(m => HasSlot(m, isWeekend: true, eveningOnly: false)),
            "Свободных ≥ 2 ч" => source.Where(m => GetAvailableHours(m) >= 2),
            _ => source
        };
    }

    private static bool HasSlot(MatchResult match, bool isWeekend, bool eveningOnly)
    {
        var slots = match.Candidate?.Profile?.AvailabilitySlots;
        if (slots == null || slots.Count == 0)
            return false;

        return slots.Any(slot =>
        {
            bool slotIsWeekend = slot.DayOfWeek is 0 or 6 or 7;
            if (slotIsWeekend != isWeekend)
                return false;

            return !eveningOnly || slot.StartHour >= 17;
        });
    }

    private static double GetAvailableHours(MatchResult match)
    {
        var slots = match.Candidate?.Profile?.AvailabilitySlots;
        if (slots == null || slots.Count == 0)
            return 0;

        return slots.Sum(slot => slot.EndHour > slot.StartHour ? slot.EndHour - slot.StartHour : 0);
    }
}