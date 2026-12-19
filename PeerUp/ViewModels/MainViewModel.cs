using System;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly IServiceProvider _serviceProvider;
    private User? _currentUser;

    private ViewModelBase? _currentPage;
    private string _currentTab = "Search";
    private string _currentUserFullName = string.Empty;
    private string _currentUserEmail = string.Empty;
    private string _currentUserInitials = string.Empty;
    private bool _isAuthenticated;
    private int _pendingRequestsCount;
    private int _unreadMessagesCount;
    private string _statusSummaryText = "Активных заявок: 0";
    private bool _isDarkTheme = true;

    public MainViewModel(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;

        // При запуске приложения открываем экран авторизации (шапка скрыта)
        ShowLogin();
    }

    // Текущий экран, который подставляется в рабочую область
    public ViewModelBase? CurrentPage
    {
        get => _currentPage;
        set => SetProperty(ref _currentPage, value);
    }

    // Имя текущей активной вкладки (Search, Requests, Chat, Profile)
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

    // Флаги подсветки активной вкладки в меню навигации
    public bool IsSearchTab => CurrentTab == "Search";
    public bool IsRequestsTab => CurrentTab == "Requests";
    public bool IsChatTab => CurrentTab == "Chat";
    public bool IsProfileTab => CurrentTab == "Profile";

    // Флаг авторизации и видимости верхней шапки (на экранах входа/регистрации шапка скрыта)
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

    // Информация о текущем студенте для шапки и меню профиля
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

    // Счётчики для бейджей в верхнем меню
    public int PendingRequestsCount
    {
        get => _pendingRequestsCount;
        set
        {
            if (SetProperty(ref _pendingRequestsCount, value))
                OnPropertyChanged(nameof(HasPendingRequests));
        }
    }

    public bool HasPendingRequests => PendingRequestsCount > 0;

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

    // Текст в нижней строке состояния
    public string StatusSummaryText
    {
        get => _statusSummaryText;
        set => SetProperty(ref _statusSummaryText, value);
    }

    // Переключатель тёмной/светлой темы приложения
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

    // Открытие экрана входа и подписка на его события
    private void ShowLogin()
    {
        var loginVm = _serviceProvider.GetRequiredService<LoginViewModel>();
        loginVm.NavigateToRegisterRequested += ShowRegister;
        loginVm.LoginSucceeded += OnLoginSucceeded;
        CurrentPage = loginVm;
    }

    // Открытие экрана регистрации и подписка на его события
    private void ShowRegister()
    {
        var registerVm = _serviceProvider.GetRequiredService<RegisterViewModel>();
        registerVm.NavigateToLoginRequested += ShowLogin;
        registerVm.RegistrationSucceeded += OnRegistrationSucceeded;
        CurrentPage = registerVm;
    }

    // Обработка успешного входа
    private void OnLoginSucceeded(User user)
    {
        SetCurrentUser(user);

        // Если профиль ещё не заполнен — открываем мастер настройки, иначе витрину напарников
        if (user.Profile == null)
        {
            OpenProfileScreen(isOnboarding: true);
        }
        else
        {
            NavigateSearch();
        }
    }

    // Обработка успешной регистрации
    private void OnRegistrationSucceeded(User user)
    {
        SetCurrentUser(user);
        OpenProfileScreen(isOnboarding: true);
    }

    // Команды навигации по кнопкам верхнего меню
    [RelayCommand]
    private void NavigateSearch()
    {
        CurrentTab = "Search";
        // TODO: Подставить SearchViewModel, когда экран будет готов
    }

    [RelayCommand]
    private void NavigateRequests()
    {
        CurrentTab = "Requests";
        // TODO: Подставить RequestsViewModel
    }

    [RelayCommand]
    private void NavigateChat()
    {
        CurrentTab = "Chat";
        // TODO: Подставить ChatViewModel
    }

    [RelayCommand]
    private void NavigateProfile()
    {
        OpenProfileScreen(isOnboarding: false);
    }

    // Открытие экрана профиля (в режиме мастера или обычного редактирования)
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

            // После завершения мастера сразу переходим на витрину поиска
            if (isOnboarding)
            {
                NavigateSearch();
            }
        };

        CurrentPage = profileVm;
        await profileVm.LoadProfileAsync(_currentUser.Id, isOnboarding);
    }

    // Выход из учётной записи
    [RelayCommand]
    private void Logout()
    {
        _currentUser = null;
        IsAuthenticated = false;
        CurrentUserFullName = string.Empty;
        CurrentUserEmail = string.Empty;
        CurrentUserInitials = string.Empty;
        PendingRequestsCount = 0;
        UnreadMessagesCount = 0;
        ShowLogin();
    }

    // Обновление данных пользователя в шапке и вычисление инициалов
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

    // Формирование 1–2 заглавных букв инициалов для аватарки в шапке
    private static string BuildInitials(string fullName, string email)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
        {
            char first = char.ToUpperInvariant(parts[0][0]);
            char second = char.ToUpperInvariant(parts[1][0]);
            return $"{first}{second}";
        }

        if (parts.Length == 1 && parts[0].Length > 0 && !parts[0].Contains('@'))
        {
            return char.ToUpperInvariant(parts[0][0]).ToString();
        }

        return !string.IsNullOrWhiteSpace(email)
            ? char.ToUpperInvariant(email[0]).ToString()
            : "U";
    }
}