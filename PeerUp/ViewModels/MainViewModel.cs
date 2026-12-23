using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using PeerUp.Interfaces;
using PeerUp.Models;
using PeerUp.Services;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PeerUp.ViewModels;

public partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly BackgroundSyncWorker _syncWorker;
    private IServiceScope? _pageScope;
    private User? _currentUser;
    private bool _isSyncSubscribed;

    private ViewModelBase? _currentPage;
    private string _currentTab = "Search";
    private string _currentUserFullName = string.Empty;
    private string _currentUserEmail = string.Empty;
    private string _currentUserInitials = string.Empty;
    private string _currentUserTimeZone = string.Empty;
    private bool _isAuthenticated;
    private int _pendingRequestsCount;
    private int _outgoingRequestsCount;
    private int _unreadMessagesCount;
    private string _statusSummaryText = "Активных заявок: 0";
    private bool _isDatabaseConnected;
    private string _databaseStatusText = "SQL Server: Проверка...";
    private bool _isDarkTheme = true;

    public MainViewModel(IServiceProvider serviceProvider, BackgroundSyncWorker syncWorker)
    {
        _serviceProvider = serviceProvider;
        _syncWorker = syncWorker;
        ShowLogin();
    }

    private T ResolvePage<T>() where T : notnull
    {
        _pageScope?.Dispose();
        _pageScope = _serviceProvider.CreateScope();
        return _pageScope.ServiceProvider.GetRequiredService<T>();
    }

    public int? CurrentUserId => _currentUser?.Id;

    public ViewModelBase? CurrentPage
    {
        get => _currentPage;
        set => SetProperty(ref _currentPage, value);
    }

    public string CurrentTab
    {
        get => _currentTab;
        set
        {
            if (SetProperty(ref _currentTab, value))
            {
                OnPropertyChanged(nameof(IsSearchTab));
                OnPropertyChanged(nameof(IsRequestsTab));
                OnPropertyChanged(nameof(IsChatTab));
                OnPropertyChanged(nameof(IsProfileTab));
                OnPropertyChanged(nameof(IsModerationTab));
                OnPropertyChanged(nameof(IsAdminTab));
            }
        }
    }

    public bool IsSearchTab => CurrentTab == "Search";
    public bool IsRequestsTab => CurrentTab == "Requests";
    public bool IsChatTab => CurrentTab == "Chat";
    public bool IsProfileTab => CurrentTab == "Profile";
    public bool IsModerationTab => CurrentTab == "Moderation";
    public bool IsAdminTab => CurrentTab == "Admin";

    public UserRole CurrentUserRole => _currentUser?.Role ?? UserRole.Student;
    public bool IsModeratorOrAdmin => _currentUser?.Role is UserRole.Moder or UserRole.Admin;
    public bool IsAdmin => _currentUser?.Role == UserRole.Admin;

    public string CurrentUserRoleBadgeText => CurrentUserRole switch
    {
        UserRole.Admin => "Админ",
        UserRole.Moder => "Модератор",
        _ => "Студент"
    };

    public bool IsAuthenticated
    {
        get => _isAuthenticated;
        set
        {
            if (SetProperty(ref _isAuthenticated, value))
            {
                OnPropertyChanged(nameof(IsHeaderVisible));
                OnPropertyChanged(nameof(IsStatusBarVisible));
            }
        }
    }

    public bool IsHeaderVisible => IsAuthenticated;
    public bool IsStatusBarVisible => IsAuthenticated;

    public string CurrentUserFullName
    {
        get => _currentUserFullName;
        set => SetProperty(ref _currentUserFullName, value);
    }

    public string CurrentUserEmail
    {
        get => _currentUserEmail;
        set => SetProperty(ref _currentUserEmail, value);
    }

    public string CurrentUserInitials
    {
        get => _currentUserInitials;
        set => SetProperty(ref _currentUserInitials, value);
    }

    public string CurrentUserTimeZone
    {
        get => _currentUserTimeZone;
        set
        {
            if (SetProperty(ref _currentUserTimeZone, value))
                UpdateStatusSummary();
        }
    }

    public int PendingRequestsCount
    {
        get => _pendingRequestsCount;
        set
        {
            if (SetProperty(ref _pendingRequestsCount, value))
            {
                OnPropertyChanged(nameof(HasPendingRequests));
                UpdateStatusSummary();
            }
        }
    }

    public bool HasPendingRequests => PendingRequestsCount > 0;

    public int OutgoingRequestsCount
    {
        get => _outgoingRequestsCount;
        set
        {
            if (SetProperty(ref _outgoingRequestsCount, value))
                UpdateStatusSummary();
        }
    }

    public int UnreadMessagesCount
    {
        get => _unreadMessagesCount;
        set
        {
            if (SetProperty(ref _unreadMessagesCount, value))
                OnPropertyChanged(nameof(HasUnreadMessages));
        }
    }

    public bool HasUnreadMessages => UnreadMessagesCount > 0;

    public bool IsDatabaseConnected
    {
        get => _isDatabaseConnected;
        set => SetProperty(ref _isDatabaseConnected, value);
    }

    public string DatabaseStatusText
    {
        get => _databaseStatusText;
        set => SetProperty(ref _databaseStatusText, value);
    }

    public string StatusSummaryText
    {
        get => _statusSummaryText;
        set => SetProperty(ref _statusSummaryText, value);
    }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set
        {
            if (SetProperty(ref _isDarkTheme, value) && Application.Current != null)
            {
                Application.Current.RequestedThemeVariant = value
                    ? ThemeVariant.Dark
                    : ThemeVariant.Light;
            }
        }
    }

    private void ShowLogin()
    {
        var loginVm = ResolvePage<LoginViewModel>();
        loginVm.NavigateToRegisterRequested += ShowRegister;
        loginVm.LoginSucceeded += OnLoginSucceeded;
        CurrentPage = loginVm;
    }

    private void ShowRegister()
    {
        var registerVm = ResolvePage<RegisterViewModel>();
        registerVm.NavigateToLoginRequested += ShowLogin;
        registerVm.RegistrationSucceeded += OnRegistrationSucceeded;
        CurrentPage = registerVm;
    }

    private async void OnLoginSucceeded(User user)
    {
        try
        {
            SetCurrentUser(user);
            await HydrateUserProfileAsync(user);
            await StartBackgroundSyncAsync();
            await RefreshCountersAndStatusAsync();
            await NavigateSearch();
        }
        catch (Exception)
        {
            DatabaseStatusText = "SQL Server: Ошибка после входа";
        }
    }

    private async void OnRegistrationSucceeded(User user)
    {
        try
        {
            SetCurrentUser(user);
            await HydrateUserProfileAsync(user);
            await StartBackgroundSyncAsync();
            await RefreshCountersAndStatusAsync();
            OpenProfileScreen(isOnboarding: true);
        }
        catch (Exception)
        {
            DatabaseStatusText = "SQL Server: Ошибка после регистрации";
        }
    }

    private async Task StartBackgroundSyncAsync()
    {
        if (!_isSyncSubscribed)
        {
            _syncWorker.OnDataUpdated += HandleSyncUpdate;
            _isSyncSubscribed = true;
        }

        await _syncWorker.StartAsync();
    }

    private async Task StopBackgroundSyncAsync()
    {
        if (_isSyncSubscribed)
        {
            _syncWorker.OnDataUpdated -= HandleSyncUpdate;
            _isSyncSubscribed = false;
        }

        await _syncWorker.StopAsync();
    }

    private void HandleSyncUpdate(SyncUpdatePayload payload)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_currentUser == null) return;

            int userId = _currentUser.Id;

            PendingRequestsCount = payload.PendingRequestsMap.TryGetValue(userId, out var pendingCount)
                ? pendingCount
                : 0;

            UnreadMessagesCount = payload.UnreadMessagesMap.TryGetValue(userId, out var unreadCount)
                ? unreadCount
                : 0;

            IsDatabaseConnected = true;
            DatabaseStatusText = "SQL Server: Подключено";

            if (CurrentPage is ChatViewModel chatVm)
            {
                _ = chatVm.SyncActiveConversationAsync();
            }
        });
    }


    private async Task HydrateUserProfileAsync(User user)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var profileService = scope.ServiceProvider.GetService<IProfileService>();
            if (profileService == null) return;

            var loadedProfile = await profileService.GetProfileAsync(user.Id);
            if (loadedProfile != null)
            {
                user.Profile = loadedProfile;
                SetCurrentUser(user);
            }
        }
        catch (Exception)
        {
            // Не блокируем вход, если профиль ещё не создан
        }
    }

    [RelayCommand]
    public async Task NavigateSearch()
    {
        if (_currentUser == null) return;

        CurrentTab = "Search";
        var searchVm = ResolvePage<SearchViewModel>();
        CurrentPage = searchVm;
        await searchVm.LoadCandidatesAsync(_currentUser.Id, _currentUser.Profile);
    }

    [RelayCommand]
    public async Task NavigateRequests()
    {
        if (_currentUser == null) return;

        CurrentTab = "Requests";
        var requestsVm = ResolvePage<RequestsViewModel>();
        CurrentPage = requestsVm;
        await requestsVm.RefreshAsync(_currentUser.Id);
    }

    [RelayCommand]
    public Task NavigateChat() => NavigateChatToRequestAsync(requestId: null);

    public async Task NavigateChatToRequestAsync(int? requestId)
    {
        if (_currentUser == null) return;

        CurrentTab = "Chat";
        var chatVm = ResolvePage<ChatViewModel>();
        CurrentPage = chatVm;
        await chatVm.LoadConversationsAsync(_currentUser.Id, requestId);
    }

    [RelayCommand]
    private void NavigateProfile() => OpenProfileScreen(isOnboarding: false);
    [RelayCommand]
    public async Task NavigateModeration()
    {
        if (_currentUser == null || !IsModeratorOrAdmin) return;
        CurrentTab = "Moderation";
        var moderationVm = ResolvePage<ModeratorViewModel>();
        CurrentPage = moderationVm;
        await moderationVm.LoadComplaintsAsync(_currentUser.Id);
    }
    [RelayCommand]
    public async Task NavigateAdmin()
    {
        if (_currentUser == null || !IsAdmin) return;
        CurrentTab = "Admin";
        var adminVm = ResolvePage<AdminViewModel>();
        CurrentPage = adminVm;
        await adminVm.LoadAsync(_currentUser.Id);
    }
    private async void OpenProfileScreen(bool isOnboarding)
    {
        if (_currentUser == null) return;
        try
        {
            CurrentTab = "Profile";
            var profileVm = ResolvePage<ProfileViewModel>();
            profileVm.ProfileSaved += async updatedProfile =>
            {
                try
                {
                    if (_currentUser != null)
                    {
                        _currentUser.Profile = updatedProfile;
                        SetCurrentUser(_currentUser);
                    }
                    await HydrateUserProfileAsync(_currentUser!);
                    await NavigateSearch();
                }
                catch (Exception)
                {
                    DatabaseStatusText = "SQL Server: Ошибка перехода к поиску";
                }
            };
            CurrentPage = profileVm;
            await profileVm.LoadProfileAsync(_currentUser.Id, isOnboarding);
        }
        catch (Exception)
        {
            DatabaseStatusText = "SQL Server: Ошибка загрузки профиля";
        }
    }
    [RelayCommand]
    public async Task RefreshCountersAndStatusAsync(CancellationToken ct = default)
    {
        if (_currentUser == null)
        {
            IsDatabaseConnected = false;
            DatabaseStatusText = "SQL Server: Ожидание входа";
            return;
        }
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var requestService = scope.ServiceProvider.GetRequiredService<IRequestService>();
            var chatService = scope.ServiceProvider.GetRequiredService<IChatService>();
            var incoming = await requestService.GetIncomingRequestsAsync(_currentUser.Id);
            var outgoing = await requestService.GetOutgoingRequestsAsync(_currentUser.Id);
            PendingRequestsCount = CountPending(incoming);
            OutgoingRequestsCount = CountPending(outgoing);
            var acceptedRequests = incoming
            .Concat(outgoing)
            .Where(r => r.Status == RequestStatus.Accepted)
            .DistinctBy(r => r.Id);
            int unread = 0;
            foreach (var req in acceptedRequests)
            {
                var messages = await chatService.GetMessagesAsync(req.Id);
                unread += messages.Count(m => m.SenderId != _currentUser.Id && !m.IsRead);
            }
            UnreadMessagesCount = unread;
            IsDatabaseConnected = true;
            DatabaseStatusText = "SQL Server: Подключено";
        }
        catch (Exception)
        {
            IsDatabaseConnected = false;
            DatabaseStatusText = "SQL Server: Нет соединения";
            StatusSummaryText = "Ошибка подключения к БД";
        }
    }
    private static int CountPending(IEnumerable<BuddyRequest> requests) =>
    requests.Count(r => r.Status == RequestStatus.Pending);
    private void UpdateStatusSummary()
    {
        var summary = $"Входящих: {PendingRequestsCount} · Исходящих: {OutgoingRequestsCount}";
        StatusSummaryText = string.IsNullOrWhiteSpace(CurrentUserTimeZone)
        ? summary
        : $"{summary} · {CurrentUserTimeZone}";
    }
    [RelayCommand]
    private async Task Logout()
    {
        await StopBackgroundSyncAsync();
        _currentUser = null;
        IsAuthenticated = false;
        CurrentUserFullName = string.Empty;
        CurrentUserEmail = string.Empty;
        CurrentUserInitials = string.Empty;
        CurrentUserTimeZone = string.Empty;
        PendingRequestsCount = 0;
        OutgoingRequestsCount = 0;
        UnreadMessagesCount = 0;
        IsDatabaseConnected = false;
        DatabaseStatusText = "SQL Server: Отключено";
        StatusSummaryText = "Активных заявок: 0";
        NotifyRolePropertiesChanged();
        ShowLogin();
    }
    public void SetCurrentUser(User user)
    {
        _currentUser = user;
        IsAuthenticated = true;
        CurrentUserEmail = user.Email;
        string displayName = !string.IsNullOrWhiteSpace(user.Profile?.FullName)
        ? user.Profile.FullName
        : user.Email;
        CurrentUserFullName = displayName;
        CurrentUserInitials = BuildInitials(displayName, user.Email);
        CurrentUserTimeZone = user.Profile != null
        ? FormatTimeZoneOffset(user.Profile.TimeZoneOffset)
        : string.Empty;
        NotifyRolePropertiesChanged();
    }
    private void NotifyRolePropertiesChanged()
    {
        OnPropertyChanged(nameof(CurrentUserRole));
        OnPropertyChanged(nameof(IsModeratorOrAdmin));
        OnPropertyChanged(nameof(IsAdmin));
        OnPropertyChanged(nameof(CurrentUserRoleBadgeText));
    }
    private static string FormatTimeZoneOffset(int offset) => offset switch
    {
        2 => "Калининград (UTC+2)",
        3 => "Москва (UTC+3)",
        4 => "Самара (UTC+4)",
        5 => "Екатеринбург (UTC+5)",
        6 => "Омск (UTC+6)",
        7 => "Красноярск (UTC+7)",
        8 => "Иркутск (UTC+8)",
        9 => "Якутск (UTC+9)",
        10 => "Владивосток (UTC+10)",
        11 => "Магадан (UTC+11)",
        12 => "Камчатка (UTC+12)",
        _ => offset >= 0 ? $"UTC+{offset}" : $"UTC{offset}"
    };
    private static string BuildInitials(string fullName, string email)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        if (parts.Length == 1 && parts[0].Length > 0 && !parts[0].Contains('@'))
            return char.ToUpperInvariant(parts[0][0]).ToString();
        return !string.IsNullOrWhiteSpace(email)
        ? char.ToUpperInvariant(email[0]).ToString()
        : "U";
    }
    public void Dispose()
    {
        if (_isSyncSubscribed)
        {
            _syncWorker.OnDataUpdated -= HandleSyncUpdate;
            _isSyncSubscribed = false;
        }
        _syncWorker.Dispose();
        _pageScope?.Dispose();
        _pageScope = null;
    }
}