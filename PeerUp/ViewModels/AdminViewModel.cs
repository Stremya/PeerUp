using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace PeerUp.ViewModels;

public sealed record ChangeUserRoleRequest(User User, UserRole NewRole);

public partial class AdminViewModel : ViewModelBase
{
    private readonly IProfileService? _profileService;
    private readonly IAdminService? _adminService;
    private readonly List<User> _allUsers = [];
    private int _adminId;

    [ObservableProperty]
    private bool _isUsersTab = true;

    [ObservableProperty]
    private string _userSearchQuery = string.Empty;

    [ObservableProperty]
    private string _userFilter = "All";

    [ObservableProperty]
    private string _newSubjectName = string.Empty;

    [ObservableProperty]
    private string _selectedSubjectCategory = "Программирование / IT";

    [ObservableProperty]
    private string _newStudyGoalName = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _statusMessage;

    public AdminViewModel()
        : this(null, null)
    {
    }

    public AdminViewModel(IProfileService? profileService, IAdminService? adminService)
    {
        _profileService = profileService;
        _adminService = adminService;
    }

    public ObservableCollection<User> FilteredUsers { get; } = [];
    public ObservableCollection<Subject> Subjects { get; } = [];
    public ObservableCollection<StudyGoal> StudyGoals { get; } = [];

    public IReadOnlyList<string> SubjectCategories { get; } =
    [
        "Программирование / IT",
        "Базы данных",
        "Точные науки",
        "Языки и гуманитарные",
        "Другое"
    ];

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
    public Task RefreshAsync() => LoadAsync(_adminId);

    private bool CanRefresh() => !IsBusy;

    [RelayCommand]
    private void SelectUsersTab() => IsUsersTab = true;

    [RelayCommand]
    private void SelectDictionariesTab() => IsUsersTab = false;

    [RelayCommand]
    private void FilterUsers(string? filter) =>
        UserFilter = string.IsNullOrWhiteSpace(filter) ? "All" : filter;

    public async Task LoadAsync(int adminId = 0)
    {
        if (adminId > 0)
            _adminId = adminId;

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            if (_adminService != null)
            {
                var users = await _adminService.GetAllUsersAsync();
                _allUsers.Clear();
                _allUsers.AddRange(users);
            }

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

            ApplyUserFilter();
            NotifySummaryChanged();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Не удалось загрузить данные панели администратора: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ToggleBlockUserAsync(User? user)
    {
        if (user == null)
        {
            ErrorMessage = "Не выбран пользователь.";
            return;
        }

        if (_adminService == null || _adminId <= 0)
        {
            ErrorMessage = "Сервис администрирования не подключён.";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            if (user.IsBlocked)
            {
                await _adminService.UnblockUserAsync(_adminId, user.Id);
                user.IsBlocked = false;
                StatusMessage = $"Пользователь {user.Email} разблокирован.";
            }
            else
            {
                await _adminService.BlockUserAsync(_adminId, user.Id, "Заблокирован администратором");
                user.IsBlocked = true;
                StatusMessage = $"Пользователь {user.Email} заблокирован.";
            }

            ApplyUserFilter();
            NotifySummaryChanged();
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось обновить статус блокировки пользователя.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task ApplyUserRoleChangeAsync(ChangeUserRoleRequest? request) =>
        request == null
            ? Task.CompletedTask
            : ChangeUserRoleAsync(request.User, request.NewRole);

    public async Task ChangeUserRoleAsync(User? user, UserRole newRole)
    {
        if (user == null)
        {
            ErrorMessage = "Не выбран пользователь.";
            return;
        }

        if (_adminService == null || _adminId <= 0)
        {
            ErrorMessage = "Сервис администрирования не подключён.";
            return;
        }

        if (user.Role == newRole)
            return;

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            await _adminService.ChangeUserRoleAsync(_adminId, user.Id, newRole);
            user.Role = newRole;
            ApplyUserFilter();
            NotifySummaryChanged();
            StatusMessage = $"Роль пользователя {user.Email} изменена на {newRole}.";
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось изменить роль пользователя.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddSubjectAsync()
    {
        var name = NewSubjectName.Trim();
        var category = string.IsNullOrWhiteSpace(SelectedSubjectCategory)
            ? "Программирование / IT"
            : SelectedSubjectCategory.Trim();

        if (string.IsNullOrEmpty(name))
        {
            ErrorMessage = "Введите название предмета.";
            return;
        }

        if (_adminService == null || _adminId <= 0)
        {
            ErrorMessage = "Сервис администрирования не подключён.";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            var created = await _adminService.AddSubjectAsync(_adminId, name, category);
            if (created == null)
            {
                ErrorMessage = "Предмет с таким названием уже существует или данные некорректны.";
                return;
            }

            Subjects.Add(created);
            NewSubjectName = string.Empty;
            NotifySummaryChanged();
            StatusMessage = $"Предмет «{created.Name}» добавлен.";
        }
        catch (UnauthorizedAccessException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось добавить предмет.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteSubjectAsync(Subject? subject)
    {
        if (subject == null)
            return;

        if (_adminService == null || _adminId <= 0)
        {
            ErrorMessage = "Сервис администрирования не подключён.";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            await _adminService.DeleteSubjectAsync(_adminId, subject.Id);
            Subjects.Remove(subject);
            NotifySummaryChanged();
            StatusMessage = $"Предмет «{subject.Name}» удалён.";
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (UnauthorizedAccessException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось удалить предмет.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddStudyGoalAsync()
    {
        var title = NewStudyGoalName.Trim();
        if (string.IsNullOrEmpty(title))
        {
            ErrorMessage = "Введите название цели обучения.";
            return;
        }

        if (_adminService == null || _adminId <= 0)
        {
            ErrorMessage = "Сервис администрирования не подключён.";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            var created = await _adminService.AddStudyGoalAsync(_adminId, title);
            if (created == null)
            {
                ErrorMessage = "Цель обучения с таким названием уже существует.";
                return;
            }
            StudyGoals.Add(created);
            NewStudyGoalName = string.Empty;
            NotifySummaryChanged();
            StatusMessage = $"Цель обучения «{created.Title}» добавлена.";
        }
        catch (UnauthorizedAccessException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось добавить цель обучения.";
        }
        finally
        {
            IsBusy = false;
        }
    }
    [RelayCommand]
    private async Task DeleteStudyGoalAsync(StudyGoal? goal)
    {
        if (goal == null)
            return;
        if (_adminService == null || _adminId <= 0)
        {
            ErrorMessage = "Сервис администрирования не подключён.";
            return;
        }
        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;
        try
        {
            await _adminService.DeleteStudyGoalAsync(_adminId, goal.Id);
            StudyGoals.Remove(goal);
            NotifySummaryChanged();
            StatusMessage = $"Цель обучения «{goal.Title}» удалена.";
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (UnauthorizedAccessException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось удалить цель обучения.";
        }
        finally
        {
            IsBusy = false;
        }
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