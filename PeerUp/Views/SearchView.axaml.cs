using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using PeerUp.Models;
using PeerUp.ViewModels;

namespace PeerUp.Views;

public partial class SearchView : UserControl
{
    public static readonly FuncValueConverter<int, string> TimeZoneWithCityConverter =
        new(offset => offset switch
        {
            2 => "Калининград (UTC+2)",
            3 => "Москва (UTC+3)",
            4 => "Самара (UTC+4)",
            5 => "Екатеринбург (UTC+5)",
            6 => "Омск (UTC+6)",
            7 => "Красноярск (UTC+7)",
            8 => "Иркутск (UTC+8)",
            9 => "Чита / Якутск (UTC+9)",
            10 => "Владивосток (UTC+10)",
            11 => "Магадан (UTC+11)",
            12 => "Камчатка (UTC+12)",
            _ => offset >= 0 ? $"UTC+{offset}" : $"UTC{offset}"
        });

    public static readonly FuncValueConverter<byte, string> DayShortNameConverter =
        new(day => day switch
        {
            1 => "Пн",
            2 => "Вт",
            3 => "Ср",
            4 => "Чт",
            5 => "Пт",
            6 => "Сб",
            7 or 0 => "Вс",
            _ => $"День {day}"
        });

    public static readonly FuncValueConverter<object?, string> MatchScoreConverter =
    new(value => $"{FormatScorePercent(value)}%");

    public static readonly FuncValueConverter<object?, string> MatchScoreModalConverter =
        new(value => $"Совпадение {FormatScorePercent(value)}%");

    private static int FormatScorePercent(object? value)
    {
        if (value == null) return 0;

        double score = Convert.ToDouble(value);
        if (double.IsNaN(score) || double.IsInfinity(score)) return 0;

        // Если MatchingEngine отдаёт double в диапазоне 0.0..1.0 (например, 0.85), переводим в проценты
        if (score > 0 && score <= 1.0)
            score *= 100.0;

        return (int)Math.Clamp(Math.Round(score), 0, 100);
    }

    private SearchViewModel? _searchVm;
    private MainViewModel? _mainVm;

    public SearchView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_searchVm != null)
            _searchVm.PropertyChanged -= OnSearchVmPropertyChanged;

        _searchVm = DataContext as SearchViewModel;
        if (_searchVm != null)
            _searchVm.PropertyChanged += OnSearchVmPropertyChanged;

        SyncDashboard();
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_mainVm != null)
            _mainVm.PropertyChanged -= OnMainVmPropertyChanged;

        _mainVm = TopLevel.GetTopLevel(this)?.DataContext as MainViewModel;
        if (_mainVm != null)
            _mainVm.PropertyChanged += OnMainVmPropertyChanged;

        SyncDashboard();
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_searchVm != null)
        {
            _searchVm.PropertyChanged -= OnSearchVmPropertyChanged;
            _searchVm = null;
        }

        if (_mainVm != null)
        {
            _mainVm.PropertyChanged -= OnMainVmPropertyChanged;
            _mainVm = null;
        }
    }

    private void OnSearchVmPropertyChanged(object? sender, PropertyChangedEventArgs e) => SyncDashboard();

    private void OnMainVmPropertyChanged(object? sender, PropertyChangedEventArgs e) => SyncDashboard();

    private void SyncDashboard()
    {
        // Имя пользователя и часовой пояс в шапке дашборда
        string firstName = ExtractFirstName(_mainVm?.CurrentUserFullName);
        GreetingTitleText.Text = string.IsNullOrEmpty(firstName)
            ? "Привет! Готов к сегодняшней сессии?"
            : $"Привет, {firstName}! Готов к сегодняшней сессии?";

        HomeTimeZoneText.Text = !string.IsNullOrWhiteSpace(_mainVm?.CurrentUserTimeZone)
            ? _mainVm.CurrentUserTimeZone
            : "PeerUP • Подбор напарников";

        // Подзаголовок с реальным количеством подобранных студентов
        if (_searchVm == null || _searchVm.IsLoading)
        {
            HeroSubtitleText.Text =
                "Алгоритм MatchingEngine подбирает студентов по твоим предметам и свободным слотам...";
        }
        else if (_searchVm.IsProfileIncomplete)
        {
            HeroSubtitleText.Text =
                "Заполни предметы и удобные слоты в профиле — алгоритм MatchingEngine сразу подберёт подходящих напарников.";
        }
        else
        {
            int count = _searchVm.CandidatesCount;
            string studentsLabel = (count % 10 == 1 && count % 100 != 11) ? "студента" : "студентов";
            HeroSubtitleText.Text = count > 0
                ? $"Алгоритм MatchingEngine уже подобрал {count} {studentsLabel} по твоим предметам и свободным слотам. Запусти поиск, чтобы выбрать напарника."
                : "Запусти поиск с фильтрами по предметам, целям и расписанию, чтобы найти напарника на сегодняшнюю сессию.";
        }

        // Карточка заявок
        int pending = _mainVm?.PendingRequestsCount ?? 0;
        int outgoing = _mainVm?.OutgoingRequestsCount ?? 0;
        HomeRequestsCountText.Text = pending.ToString();
        HomeRequestsTitleText.Text = pending > 0
            ? "Новые входящие заявки"
            : "Входящие заявки";
        HomeRequestsSubtitleText.Text = pending > 0
            ? $"Ждут ответа: {pending} · Исходящих: {outgoing}"
            : $"Сейчас нет новых приглашений · Исходящих: {outgoing}";

        // Ролевой режим главной (Админ / Модератор / Студент)
        var role = _mainVm?.CurrentUserRole ?? UserRole.Student;
        bool isAdmin = role == UserRole.Admin;
        bool isModer = role == UserRole.Moder;

        AdminRoleBadge.IsVisible = isAdmin;
        ModerRoleBadge.IsVisible = isModer;

        HomeRequestsCard.IsVisible = !isAdmin && !isModer;
        HomeAdminCard.IsVisible = isAdmin;
        HomeModerCard.IsVisible = isModer;

        if (isAdmin)
        {
            HeroSubtitleText.Text = "Все системы работают штатно. Запусти поиск напарников или перейди в админку для управления ролями, справочниками и логами.";
            HomeDbStatusText.Text = _mainVm?.IsDatabaseConnected == true
                ? "SQL Server • Подключено"
                : (_mainVm?.DatabaseStatusText ?? "SQL Server");
        }
        else if (isModer)
        {
            HeroSubtitleText.Text = "Все системы работают штатно. Запусти поиск напарников или перейди в модерацию для рассмотрения жалоб.";
        }

        // Карточка чата и созвонов
        int unread = _mainVm?.UnreadMessagesCount ?? 0;
        HomeChatBadgeText.Text = unread > 0
            ? $"Новых сообщений: {unread}"
            : "Готово к созвону";
        HomeChatSubtitleText.Text = unread > 0
            ? $"У вас {unread} непрочитанных сообщений — откройте диалог или запустите видеозвонок"
            : "Обсуждайте задачи и запускайте видеозвонки прямо внутри подтверждённых диалогов";
    }

    private void OnOpenSearchCatalogClick(object? sender, RoutedEventArgs e) => ShowCatalogMode();

    private void OnBackToHomeClick(object? sender, RoutedEventArgs e)
    {
        HomeDashboardPanel.IsVisible = true;
        SearchCatalogPanel.IsVisible = false;
    }

    private void OnQuickSubjectClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Subject subject } && _searchVm != null)
            _searchVm.SelectedSubject = subject;

        ShowCatalogMode();
    }

    private void ShowCatalogMode()
    {
        HomeDashboardPanel.IsVisible = false;
        SearchCatalogPanel.IsVisible = true;
    }

    private void OnOpenChatClick(object? sender, RoutedEventArgs e) =>
        _mainVm?.NavigateChatCommand.Execute(null);

    private void OnOpenRequestsClick(object? sender, RoutedEventArgs e) =>
        _mainVm?.NavigateRequestsCommand.Execute(null);

    private void OnOpenProfileClick(object? sender, RoutedEventArgs e) =>
        _mainVm?.NavigateProfileCommand.Execute(null);

    private static string ExtractFirstName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return string.Empty;

        string trimmed = fullName.Trim();
        if (trimmed.Contains('@'))
            return trimmed.Split('@')[0];

        return trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

    }
    private void OnOpenAdminFromHomeClick(object? sender, RoutedEventArgs e)
    => _mainVm?.NavigateAdminCommand.Execute(null);

    private void OnOpenModerationFromHomeClick(object? sender, RoutedEventArgs e)
        => _mainVm?.NavigateModerationCommand.Execute(null);
}