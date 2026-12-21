using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class AdminViewModel : ViewModelBase
{
    private readonly IProfileService? _profileService;
    private readonly List<User> _allUsers = [];

    [ObservableProperty]
    private bool _isUsersTab = true;

    [ObservableProperty]
    private string _userSearchQuery = string.Empty;

    [ObservableProperty]
    private string _userFilter = "All";

    [ObservableProperty]
    private string _newSubjectName = string.Empty;

    [ObservableProperty]
    private string _newStudyGoalName = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _statusMessage;

    public AdminViewModel()
        : this(null)
    {
    }

    public AdminViewModel(IProfileService? profileService)
    {
        _profileService = profileService;
    }

    public ObservableCollection<User> FilteredUsers { get; } = [];
    public ObservableCollection<Subject> Subjects { get; } = [];
    public ObservableCollection<StudyGoal> StudyGoals { get; } = [];

    public bool IsDictionariesTab => !IsUsersTab;
    public int UsersCount => _allUsers.Count;
    public int DictionariesCount => Subjects.Count + StudyGoals.Count;
    public int TotalUsersCount => _allUsers.Count;
    public int ModeratorsCount => _allUsers.Count(u => u.Role == UserRole.Moder);
    public int BlockedUsersCount => _allUsers.Count(u => u.IsBlocked);

    partial void OnIsUsersTabChanged(bool value) => OnPropertyChanged(nameof(IsDictionariesTab));
    partial void OnUserSearchQueryChanged(string value) => ApplyUserFilter();
    partial void OnUserFilterChanged(string value) => ApplyUserFilter();

    partial void OnIsBusyChanged(bool value) => RefreshCommand.NotifyCanExecuteChanged();

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public Task RefreshAsync() => LoadAsync();

    private bool CanRefresh() => !IsBusy;

    [RelayCommand]
    private void SelectUsersTab() => IsUsersTab = true;

    [RelayCommand]
    private void SelectDictionariesTab() => IsUsersTab = false;

    [RelayCommand]
    private void FilterUsers(string? filter) =>
        UserFilter = string.IsNullOrWhiteSpace(filter) ? "All" : filter;

    public async Task LoadAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            if (_profileService != null)
            {
                var subjects = await _profileService.GetSubjectAsync();
                Subjects.Clear();
                foreach (var s in subjects)
                    Subjects.Add(s);

                var goals = await _profileService.GetStudyGoalAsync();
                StudyGoals.Clear();
                foreach (var g in goals)
                    StudyGoals.Add(g);
            }

            // TODO: подключить сервис списка пользователей для админки
            ApplyUserFilter();
            NotifySummaryChanged();
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось загрузить данные панели администратора.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task ToggleBlockUserAsync(User? user)
    {
        if (user == null)
        {
            ErrorMessage = "Не выбран пользователь.";
            return Task.CompletedTask;
        }

        // TODO: сохранить IsBlocked в БД через сервис админки
        user.IsBlocked = !user.IsBlocked;
        ApplyUserFilter();
        NotifySummaryChanged();
        StatusMessage = $"Статус блокировки для {user.Email} обновлён локально (нужен сервис).";
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task AddSubjectAsync()
    {
        var name = NewSubjectName.Trim();
        if (string.IsNullOrEmpty(name))
        {
            ErrorMessage = "Введите название предмета.";
            return Task.CompletedTask;
        }

        // TODO: добавить Subject через сервис справочников и сохранить в БД
        NewSubjectName = string.Empty;
        NotifySummaryChanged();
        StatusMessage = "Добавление предмета ждёт метод сервиса.";
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task DeleteSubjectAsync(Subject? subject)
    {
        if (subject == null)
            return Task.CompletedTask;

        // TODO: удалить Subject через сервис справочников
        NotifySummaryChanged();
        StatusMessage = "Удаление предмета ждёт метод сервиса.";
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task AddStudyGoalAsync()
    {
        var title = NewStudyGoalName.Trim();
        if (string.IsNullOrEmpty(title))
        {
            ErrorMessage = "Введите название цели обучения.";
            return Task.CompletedTask;
        }

        // TODO: добавить StudyGoal через сервис справочников и сохранить в БД
        NewStudyGoalName = string.Empty;
        NotifySummaryChanged();
        StatusMessage = "Добавление цели ждёт метод сервиса.";
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task DeleteStudyGoalAsync(StudyGoal? goal)
    {
        if (goal == null)
            return Task.CompletedTask;

        // TODO: удалить StudyGoal через сервис справочников
        NotifySummaryChanged();
        StatusMessage = "Удаление цели ждёт метод сервиса.";
        return Task.CompletedTask;
    }

    private void ApplyUserFilter()
    {
        IEnumerable<User> query = _allUsers;

        query = UserFilter switch
        {
            "Student" => query.Where(u => u.Role == UserRole.Student),
            "Moder" => query.Where(u => u.Role == UserRole.Moder),
            "Admin" => query.Where(u => u.Role == UserRole.Admin),
            "Blocked" => query.Where(u => u.IsBlocked),
            _ => query
        };

        var search = UserSearchQuery.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(u =>
                u.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)
                || u.Email.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (u.Profile?.FullName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var items = query.ToList();
        FilteredUsers.Clear();
        foreach (var user in items)
            FilteredUsers.Add(user);
    }

    private void NotifySummaryChanged()
    {
        OnPropertyChanged(nameof(UsersCount));
        OnPropertyChanged(nameof(DictionariesCount));
        OnPropertyChanged(nameof(TotalUsersCount));
        OnPropertyChanged(nameof(ModeratorsCount));
        OnPropertyChanged(nameof(BlockedUsersCount));
    }
}