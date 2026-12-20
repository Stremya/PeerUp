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

    private int _currentUserId;
    private CancellationTokenSource? _filterCts;

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private Subject? _selectedSubject;
    [ObservableProperty] private StudyGoal? _selectedGoal;
    [ObservableProperty] private string? _selectedScheduleFilter;
    [ObservableProperty] private MatchResult? _selectedCandidate;
    [ObservableProperty] private bool _isCandidateModalOpen;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isProfileIncomplete;
    [ObservableProperty] private bool _isRequestAlreadySent;
    [ObservableProperty] private string? _statusMessage;

    public SearchViewModel(ISearchService searchService, IRequestService requestService)
    {
        _searchService = searchService;
        _requestService = requestService;
    }

    public ObservableCollection<MatchResult> Candidates { get; } = [];
    public ObservableCollection<Subject> Subjects { get; } = [];
    public ObservableCollection<StudyGoal> Goals { get; } = [];

    public int CandidatesCount => Candidates.Count;
    public bool IsEmpty => !IsLoading && Candidates.Count == 0 && !IsProfileIncomplete;

    public IReadOnlyList<string> ScheduleFilters { get; } =
    [
        "Все слоты",
        "Будни (вечер)",
        "Выходные",
        "Пересечение ≥ 2 ч"
    ];

    partial void OnSelectedSubjectChanged(Subject? value) => QueueFilterRefresh();
    partial void OnSelectedGoalChanged(StudyGoal? value) => QueueFilterRefresh();
    partial void OnSelectedScheduleFilterChanged(string? value) => QueueFilterRefresh();
    partial void OnIsLoadingChanged(bool value) => NotifyCollectionStateChanged();
    partial void OnIsProfileIncompleteChanged(bool value) => NotifyCollectionStateChanged();

    public async Task LoadCandidatesAsync(int currentUserId)
    {
        _currentUserId = currentUserId;
        IsLoading = true;
        StatusMessage = null;

        try
        {
            var items = await _searchService.GetRecommendedCandidatesAsync(currentUserId);
            var safeItems = items ?? [];
            IsProfileIncomplete = safeItems.Count == 0;
            PopulateFilterOptions(safeItems);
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
    private Task SearchAsync() => ApplyFiltersAsync();

    private bool CanSearch() => _currentUserId != 0 && !IsLoading;

    [RelayCommand]
    private Task ApplyFiltersAsync() => ApplyFiltersCoreAsync(CancellationToken.None);

    [RelayCommand]
    private async Task ResetFiltersAsync()
    {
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
        if (!TryGetTargetUserId(target, out int targetUserId)) return;

        SelectedCandidate = target;

        try
        {
            if (await _requestService.HasActiveRequestAsync(_currentUserId, targetUserId))
            {
                IsRequestAlreadySent = true;
                StatusMessage = "Запрос уже отправлен";
                return;
            }

            var created = await _requestService.SendRequestAsync(_currentUserId, targetUserId);
            IsRequestAlreadySent = created != null;
            StatusMessage = created != null ? "Запрос отправлен" : "Не удалось отправить заявку.";
        }
        catch (Exception)
        {
            StatusMessage = "Конфликт при отправке заявки.";
        }
    }

    private void QueueFilterRefresh()
    {
        if (_currentUserId == 0) return;

        _filterCts?.Cancel();
        _filterCts?.Dispose();
        var cts = new CancellationTokenSource();
        _filterCts = cts;

        _ = ApplyFiltersCoreAsync(cts.Token);
    }

    private async Task ApplyFiltersCoreAsync(CancellationToken ct)
    {
        if (_currentUserId == 0) return;

        IsLoading = true;
        StatusMessage = null;

        try
        {
            var filtered = await _searchService.SearchByFiltersAsync(
                _currentUserId,
                SearchQuery,
                SelectedSubject?.Id,
                SelectedGoal?.Id);

            if (ct.IsCancellationRequested) return;

            Candidates.Clear();
            foreach (var candidate in ApplyScheduleFilter(filtered ?? []))
                Candidates.Add(candidate);

            NotifyCollectionStateChanged();
        }
        catch (OperationCanceledException)
        {
            // Игнорируем отменённый устаревший запрос при быстрой смене фильтров
        }
        catch (Exception)
        {
            StatusMessage = "Ошибка при фильтрации списка.";
        }
        finally
        {
            if (ReferenceEquals(_filterCts?.Token, ct) || !ct.IsCancellationRequested)
                IsLoading = false;
        }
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
        OnPropertyChanged(nameof(IsEmpty));
    }

    private IEnumerable<MatchResult> ApplyScheduleFilter(IEnumerable<MatchResult> source)
    {
        if (string.IsNullOrWhiteSpace(SelectedScheduleFilter) || SelectedScheduleFilter == "Все слоты")
            return source;

        return SelectedScheduleFilter switch
        {
            "Будни (вечер)" => source.Where(m => HasSlot(m, isWeekend: false, eveningOnly: true)),
            "Выходные" => source.Where(m => HasSlot(m, isWeekend: true, eveningOnly: false)),
            "Пересечение ≥ 2 ч" => source.Where(m => GetOverlapHours(m) >= 2),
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

    private static double GetOverlapHours(MatchResult match)
    {
        var slots = match.Candidate?.Profile?.AvailabilitySlots;
        if (slots == null || slots.Count == 0)
            return 0;

        return slots.Sum(slot => slot.EndHour > slot.StartHour ? slot.EndHour - slot.StartHour : 0);
    }
}