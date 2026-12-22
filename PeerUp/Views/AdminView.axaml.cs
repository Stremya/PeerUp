using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PeerUp.Models;
using PeerUp.ViewModels;

namespace PeerUp.Views;

public sealed record LogEntry(string Timestamp, string Level, string Message, string RawLine);

public partial class AdminView : UserControl
{
    private sealed record RoleFilterOption(string Key, string Label)
    {
        public override string ToString() => Label;
    }

    public static readonly UserRole[] AllRoles =
    [
        UserRole.Student,
        UserRole.Moder,
        UserRole.Admin
    ];

    private static readonly RoleFilterOption[] RoleFilters =
    [
        new("All", "Роль: Все"),
        new("Student", "Роль: Студенты"),
        new("Moder", "Роль: Модераторы"),
        new("Admin", "Роль: Администраторы"),
        new("Blocked", "Статус: В бане")
    ];

    public static readonly FuncValueConverter<UserRole, string> RoleDisplayNameConverter =
        new(role => role switch
        {
            UserRole.Admin => "Администратор",
            UserRole.Moder => "Модератор",
            _ => "Студент"
        });

    public static readonly FuncValueConverter<UserRole, IBrush> RoleAccentBrushConverter =
        new(role => role switch
        {
            UserRole.Admin => new SolidColorBrush(Color.Parse("#EF4444")),
            UserRole.Moder => new SolidColorBrush(Color.Parse("#F59E0B")),
            _ => Brushes.Transparent
        });

    public static readonly FuncValueConverter<UserRole, IBrush> RoleComboBorderConverter =
        new(role => role switch
        {
            UserRole.Admin => new SolidColorBrush(Color.Parse("#80EF4444")),
            UserRole.Moder => new SolidColorBrush(Color.Parse("#80F59E0B")),
            _ => new SolidColorBrush(Color.Parse("#334155"))
        });

    public static readonly FuncValueConverter<User?, IBrush> UserAvatarBrushConverter =
        new(user =>
        {
            if (user == null || user.IsBlocked)
                return new SolidColorBrush(Color.Parse("#475569"));

            return user.Role switch
            {
                UserRole.Admin => new SolidColorBrush(Color.Parse("#EF4444")),
                UserRole.Moder => new SolidColorBrush(Color.Parse("#F59E0B")),
                _ => new SolidColorBrush(Color.Parse("#6366F1"))
            };
        });

    public static readonly FuncValueConverter<User?, string> UserDisplayNameConverter =
        new(user =>
        {
            if (user == null) return "Пользователь";
            if (!string.IsNullOrWhiteSpace(user.Profile?.FullName)) return user.Profile.FullName;
            if (!string.IsNullOrWhiteSpace(user.Username)) return user.Username;
            return user.Email;
        });

    public static readonly FuncValueConverter<User?, string> UserInitialsConverter =
        new(user =>
        {
            string name = user?.Profile?.FullName ?? user?.Username ?? user?.Email ?? "U";
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
            return name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "U";
        });

    public static readonly FuncValueConverter<User?, string> UserMetaConverter =
        new(user =>
        {
            if (user == null) return string.Empty;
            string uni = string.IsNullOrWhiteSpace(user.Profile?.University)
                ? $"ID #{user.Id}"
                : user.Profile.University;
            string statusPart = user.IsBlocked
                ? "Заблокирован"
                : $"Регистрация: {user.CreatedAt:dd.MM.yyyy}";
            return $"{uni} • {statusPart}";
        });

    public static readonly FuncValueConverter<string?, IBrush> LogLevelBrushConverter =
        new(level => level switch
        {
            "ERROR" => new SolidColorBrush(Color.Parse("#EF4444")),
            "WARN" => new SolidColorBrush(Color.Parse("#F59E0B")),
            _ => new SolidColorBrush(Color.Parse("#10B981"))
        });

    private AdminViewModel? _vm;
    private readonly List<LogEntry> _allLogs = [];
    private string _activeLogLevel = "ALL";
    private int _activeTab; // 0 = Users, 1 = Dictionaries, 2 = Logs
    private bool _syncingFilter;
    private string? _loadedLogPath;

    public AdminView()
    {
        InitializeComponent();

        RoleFilterComboBox.ItemsSource = RoleFilters;
        RoleFilterComboBox.SelectedIndex = 0;
        UniversityCacheTimeText.Text = $"Сегодня, {DateTime.Now:HH:mm}";

        DataContextChanged += OnDataContextChanged;
        DetachedFromVisualTree += (_, _) => UnsubscribeVm();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        UnsubscribeVm();

        if (DataContext is AdminViewModel vm)
        {
            _vm = vm;
            _vm.PropertyChanged += OnVmPropertyChanged;
            _vm.Subjects.CollectionChanged += OnSubjectsCollectionChanged;
            ApplySubjectSearch();
            SyncTabFromVm();
        }
    }

    private void UnsubscribeVm()
    {
        if (_vm == null) return;
        _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm.Subjects.CollectionChanged -= OnSubjectsCollectionChanged;
        _vm = null;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AdminViewModel.IsUsersTab) && _activeTab != 2)
            SyncTabFromVm();
    }

    private void OnSubjectsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => ApplySubjectSearch();

    private void SyncTabFromVm()
    {
        if (_vm == null) return;
        _activeTab = _vm.IsUsersTab ? 0 : 1;
        UpdateTabsUi();
    }

    private void OnSelectUsersTabClick(object? sender, RoutedEventArgs e)
    {
        _activeTab = 0;
        _vm?.SelectUsersTabCommand.Execute(null);
        UpdateTabsUi();
    }

    private void OnSelectDictionariesTabClick(object? sender, RoutedEventArgs e)
    {
        _activeTab = 1;
        _vm?.SelectDictionariesTabCommand.Execute(null);
        UpdateTabsUi();
    }

    private void OnSelectLogsTabClick(object? sender, RoutedEventArgs e)
    {
        _activeTab = 2;
        UpdateTabsUi();
        LoadLogs();
    }

    private void UpdateTabsUi()
    {
        UsersTabPanel.IsVisible = _activeTab == 0;
        DictionariesTabPanel.IsVisible = _activeTab == 1;
        LogsTabPanel.IsVisible = _activeTab == 2;

        UsersHeaderControls.IsVisible = _activeTab == 0;
        DictionariesHeaderControls.IsVisible = _activeTab == 1;
        LogsHeaderControls.IsVisible = _activeTab == 2;

        TabUsersButton.Classes.Set("active", _activeTab == 0);
        TabDictionariesButton.Classes.Set("active", _activeTab == 1);
        TabLogsButton.Classes.Set("active", _activeTab == 2);
    }

    private void OnRoleFilterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingFilter || _vm == null) return;

        if (RoleFilterComboBox.SelectedItem is RoleFilterOption opt)
            _vm.FilterUsersCommand.Execute(opt.Key);
    }

    private async void OnUserRoleSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox combo) return;
        if (combo.DataContext is not User user) return;
        if (combo.SelectedItem is not UserRole newRole) return;
        if (user.Role == newRole) return;
        if (_vm == null || _vm.IsBusy) return;

        await _vm.ChangeUserRoleAsync(user, newRole);
        combo.SelectedItem = user.Role;
    }

    private void OnSubjectSearchTextChanged(object? sender, TextChangedEventArgs e)
        => ApplySubjectSearch();

    private void ApplySubjectSearch()
    {
        if (_vm == null) return;

        string q = SubjectSearchBox.Text?.Trim() ?? string.Empty;
        SubjectsList.ItemsSource = string.IsNullOrEmpty(q)
            ? _vm.Subjects
            : _vm.Subjects.Where(s => s.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void OnOpenAddSubjectModalClick(object? sender, RoutedEventArgs e)
        => AddSubjectModal.IsVisible = true;

    private void OnCloseAddSubjectModalClick(object? sender, RoutedEventArgs e)
        => AddSubjectModal.IsVisible = false;

    private void OnToggleAddGoalClick(object? sender, RoutedEventArgs e)
        => AddGoalPanel.IsVisible = !AddGoalPanel.IsVisible;

    private void OnRefreshUniversityCacheClick(object? sender, RoutedEventArgs e)
        => UniversityCacheTimeText.Text = $"Сегодня, {DateTime.Now:HH:mm}";

    private void OnRefreshLogsClick(object? sender, RoutedEventArgs e) => LoadLogs();

    private void OnLogFilterClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string level })
        {
            _activeLogLevel = level;
            ApplyLogFilter();
        }
    }

    private void OnLogSearchTextChanged(object? sender, TextChangedEventArgs e)
        => ApplyLogFilter();

    private void LoadLogs()
    {
        _allLogs.Clear();
        _loadedLogPath = FindLatestLogFile();

        if (_loadedLogPath != null && File.Exists(_loadedLogPath))
        {
            LogFilePathText.Text = $"Файл: {Path.GetFileName(_loadedLogPath)}";
            try
            {
                var lines = File.ReadAllLines(_loadedLogPath);
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    _allLogs.Add(ParseLogLine(line));
                }
            }
            catch (Exception)
            {
                LogFilePathText.Text = "Не удалось прочитать файл логов";
            }
        }
        else
        {
            LogFilePathText.Text = "Файл: /logs (не найден)";
        }

        ApplyLogFilter();
    }

    private void ApplyLogFilter()
    {
        int total = _allLogs.Count;
        int info = _allLogs.Count(l => l.Level == "INFO");
        int warn = _allLogs.Count(l => l.Level == "WARN");
        int err = _allLogs.Count(l => l.Level == "ERROR");

        LogFilterAllBtn.Content = $"Все ({total})";
        LogFilterInfoBtn.Content = $"INFO ({info})";
        LogFilterWarnBtn.Content = $"WARN ({warn})";
        LogFilterErrorBtn.Content = $"ERROR ({err})";

        LogFilterAllBtn.Classes.Set("active", _activeLogLevel == "ALL");
        LogFilterInfoBtn.Classes.Set("active", _activeLogLevel == "INFO");
        LogFilterWarnBtn.Classes.Set("active", _activeLogLevel == "WARN");
        LogFilterErrorBtn.Classes.Set("active", _activeLogLevel == "ERROR");

        IEnumerable<LogEntry> query = _allLogs;
        if (_activeLogLevel != "ALL")
            query = query.Where(l => l.Level == _activeLogLevel);

        string search = LogSearchBox.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(search))
            query = query.Where(l => l.RawLine.Contains(search, StringComparison.OrdinalIgnoreCase));

        var list = query.ToList();
        LogsList.ItemsSource = list;
        LogsEmptyText.IsVisible = list.Count == 0;
    }

    private async void OnExportLogsClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider == null) return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Экспорт логов PeerUP",
            SuggestedFileName = $"peerup_{DateTime.Now:yyyy-MM-dd}.log",
            DefaultExtension = "log"
        });

        if (file == null) return;

        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        foreach (var entry in _allLogs)
            await writer.WriteLineAsync(entry.RawLine);
    }

    private static string? FindLatestLogFile()
    {
        string[] candidateDirs =
        [
            Path.Combine(AppContext.BaseDirectory, "logs"),
            Path.Combine(Directory.GetCurrentDirectory(), "logs"),
            AppContext.BaseDirectory
        ];

        foreach (var dir in candidateDirs)
        {
            if (!Directory.Exists(dir)) continue;

            var latest = Directory.GetFiles(dir, "*.log")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            if (latest != null)
                return latest;
        }

        return null;
    }

    private static LogEntry ParseLogLine(string raw)
    {
        string level = "INFO";
        if (raw.Contains("ERROR", StringComparison.OrdinalIgnoreCase)
            || raw.Contains("Ошибка", StringComparison.OrdinalIgnoreCase)
            || raw.Contains("Exception", StringComparison.OrdinalIgnoreCase))
        {
            level = "ERROR";
        }
        else if (raw.Contains("WARN", StringComparison.OrdinalIgnoreCase)
                 || raw.Contains("Предупреждение", StringComparison.OrdinalIgnoreCase))
        {
            level = "WARN";
        }

        string time = "[--:--:--]";
        string message = raw;
        int sep = raw.IndexOf('|');
        if (sep > 0 && sep < 25)
        {
            string left = raw[..sep].Trim();
            time = left.Length >= 8 ? $"[{left[^8..]}]" : $"[{left}]";
            message = raw[(sep + 1)..].Trim();
        }

        return new LogEntry(time, level, message, raw);
    }
}
