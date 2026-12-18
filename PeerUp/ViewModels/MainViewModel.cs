using System;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private ViewModelBase? _currentPage;
    private string _currentTab = "Home";
    private string _currentUserFullName = "Гость";
    private string _roleBadgeText = "Гость";

    public string Greeting { get; } = "Welcome to PeerUP!";
    private bool _isAuthenticated;
    private bool _isModeratorOrAdmin;
    private bool _isAdmin;
    private int _pendingRequestsCount;
    private int _unreadMessagesCount;
    private int _openReportsCount;
    private string _statusSummaryText = "Активных заявок: 0";
    private bool _isDarkTheme = true;

    public MainViewModel()
    {
        // По умолчанию открываем вкладку Главная
        NavigateHome();
    }

    // Текущий экран, который подставляется в рабочую область (Content="{Binding CurrentPage}")
    public ViewModelBase? CurrentPage
    {
        get => _currentPage;
        set => SetProperty(ref _currentPage, value);
    }

    // Имя текущей активной вкладки (Home, Requests, Chat, Profile, Moderation, Admin)
    public string CurrentTab
    {
        get => _currentTab;
        set
        {
            if (SetProperty(ref _currentTab, value))
            {
                // Уведомляем интерфейс об изменении активных вкладок для подсветки кнопок
                OnPropertyChanged(nameof(IsHomeTab));
                OnPropertyChanged(nameof(IsRequestsTab));
                OnPropertyChanged(nameof(IsChatTab));
                OnPropertyChanged(nameof(IsProfileTab));
                OnPropertyChanged(nameof(IsModerationTab));
                OnPropertyChanged(nameof(IsAdminTab));
            }
        }
    }

    // Флаги для привязки классов подсветки (Classes.active / active-mod / active-adm) в XAML
    public bool IsHomeTab => CurrentTab == "Home";
    public bool IsRequestsTab => CurrentTab == "Requests";
    public bool IsChatTab => CurrentTab == "Chat";
    public bool IsProfileTab => CurrentTab == "Profile";
    public bool IsModerationTab => CurrentTab == "Moderation";
    public bool IsAdminTab => CurrentTab == "Admin";


    // Информация о текущем пользователе в шапке
    public string CurrentUserFullName
    {
        get => _currentUserFullName;
        set => SetProperty(ref _currentUserFullName, value);
    }

    public string RoleBadgeText
    {
        get => _roleBadgeText;
        set => SetProperty(ref _roleBadgeText, value);
    }

    // Флаги видимости разделов по ролям и авторизации
    public bool IsAuthenticated
    {
        get => _isAuthenticated;
        set => SetProperty(ref _isAuthenticated, value);
    }

    public bool IsModeratorOrAdmin
    {
        get => _isModeratorOrAdmin;
        set => SetProperty(ref _isModeratorOrAdmin, value);
    }

    public bool IsAdmin
    {
        get => _isAdmin;
        set => SetProperty(ref _isAdmin, value);
    }

    // Счётчики для бейджей в меню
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

    public int OpenReportsCount
    {
        get => _openReportsCount;
        set => SetProperty(ref _openReportsCount, value);
    }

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

    // Команды навигации по кнопкам верхнего меню
    [RelayCommand]
    private void NavigateHome()
    {
        CurrentTab = "Home";
        // TODO: Подставить HomeViewModel / MatchingViewModel, когда экран будет готов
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
        CurrentTab = "Profile";
        // TODO: Подставить ProfileViewModel
    }

    [RelayCommand]
    private void NavigateModeration()
    {
        CurrentTab = "Moderation";
        // TODO: Подставить ModerationViewModel
    }

    [RelayCommand]
    private void NavigateAdmin()
    {
        CurrentTab = "Admin";
        // TODO: Подставить AdminViewModel
    }

    [RelayCommand]
    private void Logout()
    {
        // Сбрасываем данные пользователя в гостевой режим
        IsAuthenticated = false;
        IsModeratorOrAdmin = false;
        IsAdmin = false;
        CurrentUserFullName = "Гость";
        RoleBadgeText = "Гость";
        PendingRequestsCount = 0;
        UnreadMessagesCount = 0;
        CurrentTab = "Home";
        // TODO: Открыть экран авторизации (LoginViewModel)
    }

    // Метод для обновления шапки и прав доступа после входа пользователя (принимает модель User)
    public void SetCurrentUser(User user)
    {
        IsAuthenticated = true;

        // Если профиль заполнен — берём имя оттуда, иначе подставляем Email
        CurrentUserFullName = !string.IsNullOrWhiteSpace(user.Profile?.FullName)
            ? user.Profile.FullName
            : user.Email;

        // Проверяем enum UserRole из модели User.cs (Student = 0, Moder = 1, Admin = 2)
        IsAdmin = user.Role == UserRole.Admin;
        IsModeratorOrAdmin = user.Role == UserRole.Moder || user.Role == UserRole.Admin;

        RoleBadgeText = user.Role switch
        {
            UserRole.Admin => "Администратор",
            UserRole.Moder => "Модератор",
            _ => "Студент"
        };
    }
}
