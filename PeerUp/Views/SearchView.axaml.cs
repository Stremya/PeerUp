using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using PeerUp.Models;
using PeerUp.ViewModels;

namespace PeerUp.Views;

public partial class SearchView : UserControl
{
    private static readonly IBrush[] AvatarPalette =
    [
        new SolidColorBrush(Color.Parse("#6366F1")),
        new SolidColorBrush(Color.Parse("#10B981")),
        new SolidColorBrush(Color.Parse("#0EA5E9")),
        new SolidColorBrush(Color.Parse("#F59E0B")),
        new SolidColorBrush(Color.Parse("#8B5CF6")),
        new SolidColorBrush(Color.Parse("#EC4899"))
    ];

    private static readonly string[] ReportReasons =
    [
        "Спам или рекламные ссылки",
        "Оскорбления или токсичное поведение",
        "Фейковая анкета / недостоверный вуз",
        "Другое нарушение правил"
    ];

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
            1 => "ПН",
            2 => "ВТ",
            3 => "СР",
            4 => "ЧТ",
            5 => "ПТ",
            6 => "СБ",
            7 or 0 => "ВС",
            _ => $"Д{day}"
        });

    public static readonly FuncValueConverter<object?, string> MatchScoreConverter =
        new(value => $"{FormatScorePercent(value)}%");

    public static readonly FuncValueConverter<object?, string> MatchScoreModalConverter =
        new(value => $"Совпадение {FormatScorePercent(value)}%");

    public static readonly FuncValueConverter<object?, double> ScoreSweepAngleConverter =
        new(value => Math.Min(FormatScorePercent(value) * 3.6, 359.5));

    public static readonly FuncValueConverter<object?, IBrush> ScoreRingBrushConverter =
        new(value =>
        {
            int pct = FormatScorePercent(value);
            if (pct >= 80) return new SolidColorBrush(Color.Parse("#10B981"));
            if (pct >= 50) return new SolidColorBrush(Color.Parse("#F59E0B"));
            return new SolidColorBrush(Color.Parse("#94A3B8"));
        });

    public static readonly FuncValueConverter<object?, IBrush> TopMatchAccentStripConverter =
        new(value => FormatScorePercent(value) >= 85
            ? new SolidColorBrush(Color.Parse("#10B981"))
            : Brushes.Transparent);

    public static readonly FuncValueConverter<object?, bool> IsTopMatchConverter =
        new(value => FormatScorePercent(value) >= 85);

    public static readonly FuncValueConverter<object?, bool> IsNotTopMatchConverter =
        new(value => FormatScorePercent(value) < 85);

    public static readonly FuncValueConverter<User?, IBrush> CandidateAvatarBrushConverter =
        new(user =>
        {
            int idx = Math.Abs(user?.Id ?? 0) % AvatarPalette.Length;
            return AvatarPalette[idx];
        });

    public static readonly FuncValueConverter<User?, string> CandidateNameConverter =
        new(user => GetCandidateDisplayName(user));

    public static readonly FuncValueConverter<User?, string> CandidateInitialsConverter =
        new(user =>
        {
            string name = user?.Profile?.FullName ?? user?.Username ?? user?.Email ?? "СТ";
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
            return name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "СТ";
        });

    public static readonly FuncValueConverter<User?, string> CandidateSubtitleConverter =
        new(user =>
        {
            if (user?.Profile == null) return "Профиль студента";
            string uni = string.IsNullOrWhiteSpace(user.Profile.University)
                ? "Вуз не указан"
                : user.Profile.University;
            int offset = user.Profile.TimeZoneOffset;
            string utc = offset >= 0 ? $"UTC+{offset}" : $"UTC{offset}";
            return $"{uni} • {utc}";
        });

    public static readonly FuncValueConverter<User?, string?> PrimaryGoalTitleConverter =
        new(user => user?.Profile?.ProfileSubjects
            .Select(ps => ps.StudyGoal?.Title)
            .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)));

    public static readonly FuncValueConverter<User?, bool> HasPrimaryGoalConverter =
        new(user => !string.IsNullOrWhiteSpace(
            user?.Profile?.ProfileSubjects
                .Select(ps => ps.StudyGoal?.Title)
                .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t))));

    public static readonly FuncValueConverter<User?, string> PrimaryGoalOrFallbackConverter =
        new(user =>
            user?.Profile?.ProfileSubjects
                .Select(ps => ps.StudyGoal?.Title)
                .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t))
            ?? "Не указана");

    public static readonly FuncValueConverter<User?, string> SubjectsCountSummaryConverter =
        new(user =>
        {
            int count = user?.Profile?.ProfileSubjects.Count ?? 0;
            if (count == 0) return "Нет предметов";
            return $"{count} {GetPlural(count, "дисциплина", "дисциплины", "дисциплин")}";
        });

    public static readonly FuncValueConverter<User?, string> SlotsCountModalConverter =
        new(user =>
        {
            int count = user?.Profile?.AvailabilitySlots.Count ?? 0;
            if (count == 0) return "Нет слотов";
            return $"{count} {GetPlural(count, "слот", "слота", "слотов")}";
        });

    public static readonly FuncValueConverter<User?, string> SlotsCountPrefixConverter =
        new(user =>
        {
            int count = user?.Profile?.AvailabilitySlots.Count ?? 0;
            if (count == 0) return "Нет слотов";
            return $"{count} {GetPlural(count, "слот", "слота", "слотов")}:";
        });

    public static readonly FuncValueConverter<User?, string> SlotsPreviewConverter =
        new(user =>
        {
            var slots = user?.Profile?.AvailabilitySlots;
            if (slots == null || slots.Count == 0) return string.Empty;

            var items = slots
                .OrderBy(s => s.DayOfWeek)
                .ThenBy(s => s.StartHour)
                .Take(2)
                .Select(s => $"{FormatDayShort(s.DayOfWeek)} {s.StartHour:00}:00");

            return string.Join(", ", items);
        });

    private static string GetCandidateDisplayName(User? user)
    {
        if (user == null) return "Студент";
        if (!string.IsNullOrWhiteSpace(user.Profile?.FullName)) return user.Profile.FullName;
        if (!string.IsNullOrWhiteSpace(user.Username)) return user.Username;
        return user.Email;
    }

    private static int FormatScorePercent(object? value)
    {
        if (value == null) return 0;

        double score = Convert.ToDouble(value);
        if (double.IsNaN(score) || double.IsInfinity(score)) return 0;

        if (score > 0 && score <= 1.0)
            score *= 100.0;

        return (int)Math.Clamp(Math.Round(score), 0, 100);
    }

    private static string FormatDayShort(byte day) => day switch
    {
        1 => "ПН",
        2 => "ВТ",
        3 => "СР",
        4 => "ЧТ",
        5 => "ПТ",
        6 => "СБ",
        7 or 0 => "ВС",
        _ => $"Д{day}"
    };

    private static string GetPlural(int count, string one, string two, string five)
    {
        int mod100 = count % 100;
        if (mod100 is >= 11 and <= 14) return five;
        return (count % 10) switch
        {
            1 => one,
            2 or 3 or 4 => two,
            _ => five
        };
    }

    private SearchViewModel? _searchVm;
    private MainViewModel? _mainVm;
    private int _selectedReportReasonIndex;

    private CancellationTokenSource? _entranceCts;
    private DispatcherTimer? _greetingShimmerTimer;
    private LinearGradientBrush? _greetingBrush;
    private double _shimmerElapsedSeconds;

    public SearchView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
        ActualThemeVariantChanged += (_, _) => RebuildGreetingBrush();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        UnsubscribeSearchVm();

        _searchVm = DataContext as SearchViewModel;
        if (_searchVm != null)
        {
            _searchVm.PropertyChanged += OnSearchVmPropertyChanged;
            _searchVm.Candidates.CollectionChanged += OnCandidatesCollectionChanged;
        }

        SyncDashboard();
    }

    private void UnsubscribeSearchVm()
    {
        if (_searchVm == null) return;
        _searchVm.PropertyChanged -= OnSearchVmPropertyChanged;
        _searchVm.Candidates.CollectionChanged -= OnCandidatesCollectionChanged;
        _searchVm = null;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_mainVm != null)
            _mainVm.PropertyChanged -= OnMainVmPropertyChanged;

        _mainVm = TopLevel.GetTopLevel(this)?.DataContext as MainViewModel;
        if (_mainVm != null)
            _mainVm.PropertyChanged += OnMainVmPropertyChanged;

        SyncDashboard();

        if (HomeDashboardPanel.IsVisible)
        {
            PlayHomeEntrance();
            StartGreetingShimmer();
        }
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        StopGreetingShimmer();
        _entranceCts?.Cancel();
        _entranceCts?.Dispose();
        _entranceCts = null;

        UnsubscribeSearchVm();

        if (_mainVm != null)
        {
            _mainVm.PropertyChanged -= OnMainVmPropertyChanged;
            _mainVm = null;
        }
    }

    private void OnCandidatesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => SyncDashboard();

    private void OnSearchVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SearchViewModel.IsCandidateModalOpen) or nameof(SearchViewModel.SelectedCandidate))
            ReportModalOverlay.IsVisible = false;

        SyncDashboard();
    }

    private void OnMainVmPropertyChanged(object? sender, PropertyChangedEventArgs e) => SyncDashboard();

    private void SyncDashboard()
    {
        string firstName = ExtractFirstName(_mainVm?.CurrentUserFullName);
        GreetingTitleText.Text = string.IsNullOrEmpty(firstName)
            ? "Привет! Готов к сегодняшней сессии?"
            : $"Привет, {firstName}! Готов к сегодняшней сессии?";

        HomeTimeZoneText.Text = !string.IsNullOrWhiteSpace(_mainVm?.CurrentUserTimeZone)
            ? _mainVm.CurrentUserTimeZone
            : "PeerUP • Подбор напарников";

        int filteredCount = ApplyClientCandidatesFilter();
        string foundWord = GetPlural(filteredCount, "студент", "студента", "студентов");
        CatalogSubtitleText.Text = _searchVm?.IsLoading == true
            ? "Подбираем подходящих напарников..."
            : $"Найдено {filteredCount} {foundWord} • сортировка по % совпадения";

        int totalCount = _searchVm?.CandidatesCount ?? 0;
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
            string accWord = (totalCount % 10 == 1 && totalCount % 100 != 11) ? "студента" : "студентов";
            HeroSubtitleText.Text = totalCount > 0
                ? $"Алгоритм MatchingEngine уже подобрал {totalCount} {accWord} по твоим предметам и свободным слотам. Запусти поиск, чтобы выбрать напарника."
                : "Запусти поиск с фильтрами по предметам, целям и расписанию, чтобы найти напарника на сегодняшнюю сессию.";
        }

        int pending = _mainVm?.PendingRequestsCount ?? 0;
        int outgoing = _mainVm?.OutgoingRequestsCount ?? 0;
        HomeRequestsCountText.Text = pending.ToString();
        HomeRequestsTitleText.Text = pending > 0
            ? "Новые входящие заявки"
            : "Входящие заявки";
        HomeRequestsSubtitleText.Text = pending > 0
            ? $"Ждут ответа: {pending} · Исходящих: {outgoing}"
            : $"Сейчас нет новых приглашений · Исходящих: {outgoing}";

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

        int unread = _mainVm?.UnreadMessagesCount ?? 0;
        HomeChatBadgeText.Text = unread > 0
            ? $"Новых сообщений: {unread}"
            : "Готово к созвону";
        HomeChatSubtitleText.Text = unread > 0
            ? $"У вас {unread} непрочитанных сообщений — откройте диалог или запустите видеозвонок"
            : "Обсуждайте задачи и запускайте видеозвонки прямо внутри подтверждённых диалогов";
    }

    private int ApplyClientCandidatesFilter()
    {
        if (_searchVm == null)
        {
            CandidatesList.ItemsSource = Array.Empty<MatchResult>();
            CatalogEmptyBorder.IsVisible = false;
            return 0;
        }

        IEnumerable<MatchResult> query = _searchVm.Candidates;

        if (_searchVm.SelectedSubject is { } subj)
        {
            query = query.Where(m =>
                m.Candidate?.Profile?.ProfileSubjects?.Any(ps =>
                    ps.Subject?.Id == subj.Id
                    || string.Equals(ps.Subject?.Name, subj.Name, StringComparison.OrdinalIgnoreCase)) == true);
        }

        if (_searchVm.SelectedGoal is { } goal)
        {
            query = query.Where(m =>
                m.Candidate?.Profile?.ProfileSubjects?.Any(ps =>
                    ps.GoalId == goal.Id
                    || ps.StudyGoal?.Id == goal.Id
                    || string.Equals(ps.StudyGoal?.Title, goal.Title, StringComparison.OrdinalIgnoreCase)) == true);
        }

        string search = _searchVm.SearchQuery?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(m =>
                (m.Candidate?.Profile?.FullName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (m.Candidate?.Profile?.University?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (m.Candidate?.Profile?.Bio?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (m.Candidate?.Profile?.ProfileSubjects?.Any(ps =>
                    (ps.Subject?.Name?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (ps.StudyGoal?.Title?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)) ?? false));
        }

        var list = query.ToList();
        CandidatesList.ItemsSource = list;
        CatalogEmptyBorder.IsVisible = !_searchVm.IsLoading && !_searchVm.IsProfileIncomplete && list.Count == 0;
        return list.Count;
    }

    private void OnOpenReportModalClick(object? sender, RoutedEventArgs e)
    {
        if (_searchVm?.SelectedCandidate == null) return;

        ReportTargetNameRun.Text = GetCandidateDisplayName(_searchVm.SelectedCandidate.Candidate);
        ReportCommentBox.Text = string.Empty;
        _searchVm.StatusMessage = null;
        SelectReportReason(0);
        ReportModalOverlay.IsVisible = true;
    }

    private void OnCloseReportModalClick(object? sender, RoutedEventArgs e)
    {
        ReportModalOverlay.IsVisible = false;
    }

    private void OnSelectReportReasonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int index))
            SelectReportReason(index);
    }

    private void SelectReportReason(int index)
    {
        _selectedReportReasonIndex = Math.Clamp(index, 0, ReportReasons.Length - 1);

        Button[] buttons = [ReasonBtn0, ReasonBtn1, ReasonBtn2, ReasonBtn3];
        Border[] rings = [ReasonRing0, ReasonRing1, ReasonRing2, ReasonRing3];
        Border[] dots = [ReasonDot0, ReasonDot1, ReasonDot2, ReasonDot3];

        for (int i = 0; i < buttons.Length; i++)
        {
            bool isSelected = i == _selectedReportReasonIndex;
            buttons[i].Classes.Set("selected", isSelected);
            dots[i].IsVisible = isSelected;
            rings[i].Bind(Border.BorderBrushProperty,
                this.GetResourceObservable(isSelected ? "DangerRedBrush" : "TextMutedBrush"));
        }
    }

    private async void OnSubmitReportClick(object? sender, RoutedEventArgs e)
    {
        if (_searchVm == null || _searchVm.IsReporting) return;

        string baseReason = ReportReasons[_selectedReportReasonIndex];
        string comment = ReportCommentBox.Text?.Trim() ?? string.Empty;

        _searchVm.ReportReason = string.IsNullOrEmpty(comment)
            ? baseReason
            : $"{baseReason}. {comment}";

        await _searchVm.ReportCandidateCommand.ExecuteAsync(null);

        if (string.IsNullOrEmpty(_searchVm.ReportReason))
        {
            ReportCommentBox.Text = string.Empty;
            ReportModalOverlay.IsVisible = false;
        }
    }

    private void OnOpenSearchCatalogClick(object? sender, RoutedEventArgs e) => ShowCatalogMode();

    private void OnBackToHomeClick(object? sender, RoutedEventArgs e)
    {
        HomeDashboardPanel.IsVisible = true;
        SearchCatalogPanel.IsVisible = false;
        PlayHomeEntrance();
        StartGreetingShimmer();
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
        StopGreetingShimmer();
        _entranceCts?.Cancel();
    }

    private void OnOpenChatClick(object? sender, RoutedEventArgs e) =>
        _mainVm?.NavigateChatCommand.Execute(null);

    private void OnOpenRequestsClick(object? sender, RoutedEventArgs e) =>
        _mainVm?.NavigateRequestsCommand.Execute(null);

    private void OnOpenProfileClick(object? sender, RoutedEventArgs e) =>
        _mainVm?.NavigateProfileCommand.Execute(null);

    private void OnOpenAdminFromHomeClick(object? sender, RoutedEventArgs e) =>
        _mainVm?.NavigateAdminCommand.Execute(null);

    private void OnOpenModerationFromHomeClick(object? sender, RoutedEventArgs e) =>
        _mainVm?.NavigateModerationCommand.Execute(null);

    private async void PlayHomeEntrance()
    {
        _entranceCts?.Cancel();
        _entranceCts?.Dispose();
        _entranceCts = new CancellationTokenSource();
        var ct = _entranceCts.Token;

        Control[] items =
        [
            HeroPillsPanel,
            GreetingTitleText,
            HeroSubtitleText,
            HeroCtaContainer,
            HeroSubjectsControl,
            HomeBottomCardsGrid
        ];

        foreach (var item in items)
            item.Classes.Remove("visible");

        try
        {
            await Task.Delay(30, ct);

            foreach (var item in items)
            {
                item.Classes.Add("visible");
                await Task.Delay(75, ct);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void RebuildGreetingBrush()
    {
        bool isLight = ActualThemeVariant == ThemeVariant.Light;

        Color baseColor = isLight ? Color.Parse("#0F172A") : Color.Parse("#F8FAFC");
        Color accent1 = isLight ? Color.Parse("#4F46E5") : Color.Parse("#818CF8");
        Color accent2 = isLight ? Color.Parse("#059669") : Color.Parse("#34D399");

        _greetingBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(-0.8, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(-0.1, 0.5, RelativeUnit.Relative),
            SpreadMethod = GradientSpreadMethod.Pad,
            GradientStops =
            {
                new GradientStop(baseColor, 0.0),
                new GradientStop(accent1, 0.35),
                new GradientStop(accent2, 0.55),
                new GradientStop(accent1, 0.75),
                new GradientStop(baseColor, 1.0)
            }
        };

        GreetingTitleText.Foreground = _greetingBrush;
    }

    private void StartGreetingShimmer()
    {
        if (_greetingBrush == null)
            RebuildGreetingBrush();

        if (_greetingShimmerTimer == null)
        {
            _greetingShimmerTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(30)
            };
            _greetingShimmerTimer.Tick += OnGreetingShimmerTick;
        }

        _shimmerElapsedSeconds = 0;
        if (!_greetingShimmerTimer.IsEnabled)
            _greetingShimmerTimer.Start();
    }

    private void StopGreetingShimmer()
    {
        _greetingShimmerTimer?.Stop();
    }

    private void OnGreetingShimmerTick(object? sender, EventArgs e)
    {
        if (_greetingBrush == null || !HomeDashboardPanel.IsVisible)
            return;

        const double sweepDuration = 1.8;
        const double totalCycle = 5.0;

        _shimmerElapsedSeconds = (_shimmerElapsedSeconds + 0.03) % totalCycle;

        if (_shimmerElapsedSeconds <= sweepDuration)
        {
            double t = _shimmerElapsedSeconds / sweepDuration;
            double eased = 0.5 - 0.5 * Math.Cos(t * Math.PI);
            double center = -0.45 + eased * 1.9;

            _greetingBrush.StartPoint = new RelativePoint(center - 0.35, 0.5, RelativeUnit.Relative);
            _greetingBrush.EndPoint = new RelativePoint(center + 0.35, 0.5, RelativeUnit.Relative);
            GreetingTitleText.InvalidateVisual();
        }
        else if (_greetingBrush.StartPoint.Point.X > -0.75)
        {
            _greetingBrush.StartPoint = new RelativePoint(-0.8, 0.5, RelativeUnit.Relative);
            _greetingBrush.EndPoint = new RelativePoint(-0.1, 0.5, RelativeUnit.Relative);
            GreetingTitleText.InvalidateVisual();
        }
    }

    private static string ExtractFirstName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return string.Empty;

        string trimmed = fullName.Trim();
        if (trimmed.Contains('@'))
            return trimmed.Split('@')[0];

        return trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
    }
}