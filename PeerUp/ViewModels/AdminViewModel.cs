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
    private Task AddSubjectAsync()
    {
        var name = NewSubjectName.Trim();
        if (string.IsNullOrEmpty(name))
        {
            ErrorMessage = "Введите название предмета.";
            return Task.CompletedTask;
        }

        // TODO: добавить Subject через метод сервиса справочников, когда он появится в IAdminService / IProfileService
        NewSubjectName = string.Empty;
        NotifySummaryChanged();
        StatusMessage = "Добавление предмета ждёт метод сервиса.";
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task DeleteSubjectAsync(Subject? subject)
    {
        if (subject == null)
            return;

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            // TODO: заменить на await _adminService.DeleteSubjectAsync(subject.Id); когда метод появится в IAdminService
            await Task.CompletedTask;
            StatusMessage = "Удаление предмета ждёт метод сервиса.";
        }
        catch (InvalidOperationException ex)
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
    private Task AddStudyGoalAsync()
    {
        var title = NewStudyGoalName.Trim();
        if (string.IsNullOrEmpty(title))
        {
            ErrorMessage = "Введите название цели обучения.";
            return Task.CompletedTask;
        }

        // TODO: добавить StudyGoal через метод сервиса справочников
        NewStudyGoalName = string.Empty;
        NotifySummaryChanged();
        StatusMessage = "Добавление цели ждёт метод сервиса.";
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task DeleteStudyGoalAsync(StudyGoal? goal)
    {
        if (goal == null)
            return;

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            // TODO: заменить на await _adminService.DeleteStudyGoalAsync(goal.Id); когда метод появится в IAdminService
            await Task.CompletedTask;
            StatusMessage = "Удаление цели ждёт метод сервиса.";
        }
        catch (InvalidOperationException ex)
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