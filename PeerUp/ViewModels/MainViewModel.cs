using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IRequestService _requestService;
    private User? _currentUser;

    private ViewModelBase? _currentPage;
    private string _currentTab = "Search";
    private string _currentUserFullName = string.Empty;
    private string _currentUserEmail = string.Empty;
    private string _currentUserInitials = string.Empty;
    private bool _isAuthenticated;
    private int _pendingRequestsCount;
    private int _outgoingRequestsCount;
    private int _unreadMessagesCount;
    private string _statusSummaryText = "Активных заявок: 0";
    private bool _isDatabaseConnected;
    private string _databaseStatusText = "SQL Server: Проверка...";
    private bool _isDarkTheme = true;

    public MainViewModel(
        IServiceProvider serviceProvider,
        IRequestService requestService)
    {
        _serviceProvider = serviceProvider;
        _requestService = requestService;

        // При запуске открываем экран входа (шапка скрыта до авторизации)
        ShowLogin();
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
            }
        }
    }

    public bool IsSearchTab => CurrentTab == "Search";
    public bool IsRequestsTab => CurrentTab == "Requests";
    public bool IsChatTab => CurrentTab == "Chat";
    public bool IsProfileTab => CurrentTab == "Profile";

    public bool IsAuthenticated
    {
        get => _isAuthenticated;
        set
        {
            if (SetProperty(ref _isAuthenticated, value))
                OnPropertyChanged(nameof(IsHeaderVisible));
        }
    }

    public bool IsHeaderVisible => IsAuthenticated;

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
        var loginVm = _serviceProvider.GetRequiredService<LoginViewModel>();
        loginVm.NavigateToRegisterRequested += ShowRegister;
        loginVm.LoginSucceeded += OnLoginSucceeded;
        CurrentPage = loginVm;
    }

    private void ShowRegister()
    {
        var registerVm = _serviceProvider.GetRequiredService<RegisterViewModel>();
        registerVm.NavigateToLoginRequested += ShowLogin;
        registerVm.RegistrationSucceeded += OnRegistrationSucceeded;
        CurrentPage = registerVm;
    }

    private async void OnLoginSucceeded(User user)
    {
        SetCurrentUser(user);
        await RefreshCountersAndStatusAsync();

        if (user.Profile == null)
            OpenProfileScreen(isOnboarding: true);
        else
            await NavigateSearch();
    }

    private async void OnRegistrationSucceeded(User user)
    {
        SetCurrentUser(user);
        await RefreshCountersAndStatusAsync();
        OpenProfileScreen(isOnboarding: true);
    }

    [RelayCommand]
    public async Task NavigateSearch()
    {
        if (_currentUser == null) return;

        CurrentTab = "Search";
        var searchVm = _serviceProvider.GetRequiredService<SearchViewModel>();
        CurrentPage = searchVm;
        await searchVm.LoadCandidatesAsync(_currentUser.Id);
    }

    [RelayCommand]
    public async Task NavigateRequests()
    {
        if (_currentUser == null) return;

        CurrentTab = "Requests";
        var requestsVm = _serviceProvider.GetRequiredService<RequestsViewModel>();
        CurrentPage = requestsVm;
        await requestsVm.RefreshAsync(_currentUser.Id);
    }

    [RelayCommand]
    public Task NavigateChat() => NavigateChatToRequestAsync(requestId: null);

    public async Task NavigateChatToRequestAsync(int? requestId)
    {
        if (_currentUser == null) return;

        CurrentTab = "Chat";
        var chatVm = _serviceProvider.GetRequiredService<ChatViewModel>();
        CurrentPage = chatVm;
        await chatVm.LoadConversationsAsync(_currentUser.Id, requestId);
    }

    [RelayCommand]
    private void NavigateProfile() => OpenProfileScreen(isOnboarding: false);

    private async void OpenProfileScreen(bool isOnboarding)
    {
        if (_currentUser == null) return;

        CurrentTab = "Profile";
        var profileVm = _serviceProvider.GetRequiredService<ProfileViewModel>();

        profileVm.ProfileSaved += updatedProfile =>
        {
            if (_currentUser != null)
            {
                _currentUser.Profile = updatedProfile;
                SetCurrentUser(_currentUser);
            }

            if (isOnboarding)
                _ = NavigateSearch();
        };

        CurrentPage = profileVm;
        await profileVm.LoadProfileAsync(_currentUser.Id, isOnboarding);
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
            var incoming = await _requestService.GetIncomingRequestsAsync(_currentUser.Id);
            var outgoing = await _requestService.GetOutgoingRequestsAsync(_currentUser.Id);

            PendingRequestsCount = CountPending(incoming);
            OutgoingRequestsCount = CountPending(outgoing);

            // IChatService имеет Scoped-время жизни, поэтому резолвим его в scope на время чтения счётчика
            using var scope = _serviceProvider.CreateScope();
            var chatService = scope.ServiceProvider.GetRequiredService<IChatService>();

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

    private void UpdateStatusSummary() =>
        StatusSummaryText = $"Входящих: {PendingRequestsCount} · Исходящих: {OutgoingRequestsCount}";

    [RelayCommand]
    private void Logout()
    {
        _currentUser = null;
        IsAuthenticated = false;
        CurrentUserFullName = string.Empty;
        CurrentUserEmail = string.Empty;
        CurrentUserInitials = string.Empty;
        PendingRequestsCount = 0;
        OutgoingRequestsCount = 0;
        UnreadMessagesCount = 0;
        IsDatabaseConnected = false;
        DatabaseStatusText = "SQL Server: Отключено";
        StatusSummaryText = "Активных заявок: 0";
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
    }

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
}