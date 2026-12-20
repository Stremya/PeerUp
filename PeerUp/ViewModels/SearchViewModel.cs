using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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

    partial void OnSearchQueryChanged(string value) => _ = ApplyFiltersAsync();
    partial void OnSelectedSubjectChanged(Subject? value) => _ = ApplyFiltersAsync();
    partial void OnSelectedGoalChanged(StudyGoal? value) => _ = ApplyFiltersAsync();
    partial void OnSelectedScheduleFilterChanged(string? value) => _ = ApplyFiltersAsync();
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
            IsProfileIncomplete = items == null || items.Count == 0;
            await ApplyFiltersAsync();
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
    private async Task ApplyFiltersAsync()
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

            Candidates.Clear();
            foreach (var candidate in ApplyScheduleFilter(filtered ?? []))
                Candidates.Add(candidate);

            NotifyCollectionStateChanged();
        }
        catch (Exception)
        {
            StatusMessage = "Ошибка при фильтрации списка.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task ResetFiltersAsync()
    {
        SearchQuery = string.Empty;
        SelectedSubject = null;
        SelectedGoal = null;
        SelectedScheduleFilter = null;
        await ApplyFiltersAsync();
    }

    [RelayCommand]
    private async Task OpenCandidateModalAsync(MatchResult? candidate)
    {
        if (!TryGetTargetUserId(candidate, out int targetUserId)) return;

        SelectedCandidate = candidate;
        IsCandidateModalOpen = true;
        StatusMessage = null;
        IsRequestAlreadySent = await _requestService.HasActiveRequestAsync(_currentUserId, targetUserId);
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

    private IEnumerable<MatchResult> ApplyScheduleFilter(IEnumerable<MatchResult> source) =>
        string.IsNullOrWhiteSpace(SelectedScheduleFilter) || SelectedScheduleFilter == "Все слоты"
            ? source
            : source;
}