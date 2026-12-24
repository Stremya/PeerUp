using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using PeerUp.Models;
using PeerUp.ViewModels;
using System.IO;

namespace PeerUp.Views;

public sealed class LevelDotOpacityConverter : IValueConverter
{
    public static readonly LevelDotOpacityConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int level && int.TryParse(parameter?.ToString(), out int threshold))
            return level >= threshold ? 1.0 : 0.25;

        return 0.25;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public partial class ProfileView : UserControl
{
    private sealed record TimeZoneOption(int Offset, string Label)
    {
        public override string ToString() => Label;
    }

    private static readonly TimeZoneOption[] TimeZones =
    [
        new(2, "UTC+2 — Калининград"),
        new(3, "UTC+3 — Москва / Санкт-Петербург"),
        new(4, "UTC+4 — Самара / Ижевск"),
        new(5, "UTC+5 — Екатеринбург / Пермь"),
        new(6, "UTC+6 — Омск"),
        new(7, "UTC+7 — Новосибирск / Красноярск"),
        new(8, "UTC+8 — Иркутск / Улан-Удэ"),
        new(9, "UTC+9 — Чита / Якутск"),
        new(10, "UTC+10 — Владивосток / Хабаровск"),
        new(11, "UTC+11 — Магадан / Южно-Сахалинск"),
        new(12, "UTC+12 — Петропавловск-Камчатский")
    ];

    private static readonly string[] Universities =
    [
        "ЗабГУ (Чита)",
        "ЧТОТиБ (Чита)",
        "ЧГМА (Чита)",
        "ЧИ БГУ (Чита)",
        "ЗабИЖТ (Чита)",
        "МГУ им. М. В. Ломоносова",
        "СПбГУ",
        "Университет ИТМО",
        "МГТУ им. Н. Э. Баумана",
        "НИУ ВШЭ",
        "МФТИ",
        "НГУ (Новосибирск)",
        "ТГУ (Томск)",
        "ИГУ (Иркутск)",
        "ИРНИТУ (Иркутск)",
        "ДВФУ (Владивосток)",
        "УрФУ (Екатеринбург)",
        "КФУ (Казань)",
        "СФУ (Красноярск)"
    ];

    private static readonly (byte Day, string ShortName, bool IsWeekend)[] Days =
    [
        (1, "ПН", false),
        (2, "ВТ", false),
        (3, "СР", false),
        (4, "ЧТ", false),
        (5, "ПТ", false),
        (6, "СБ", true),
        (7, "ВС", true)
    ];

    private static readonly (byte Start, byte End, string Label)[] TimeIntervals =
    [
        (10, 12, "10:00–12:00"),
        (12, 14, "12:00–14:00"),
        (14, 16, "14:00–16:00"),
        (16, 18, "16:00–18:00"),
        (18, 20, "18:00–20:00"),
        (20, 22, "20:00–22:00")
    ];

    private const string CheckPathData = "M2,6.5 L5,9.5 L11,2.5";

    private readonly Dictionary<(byte Day, byte Start, byte End), Button> _slotButtons = new();
    private ProfileViewModel? _vm;
    private MainViewModel? _mainVm;
    private Bitmap? _avatarBitmap;
    private string? _loadedAvatarPath;
    private bool _isSlotsTab;
    private bool _syncingTimeZone;

    public ProfileView()
    {
        InitializeComponent();

        UniversityBox.ItemsSource = Universities;
        TimeZoneComboBox.ItemsSource = TimeZones;
        BuildScheduleGrid();
        UpdateTabVisibility();

        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (_mainVm != null)
            _mainVm.PropertyChanged -= OnMainVmPropertyChanged;

        _mainVm = TopLevel.GetTopLevel(this)?.DataContext as MainViewModel;
        if (_mainVm != null)
            _mainVm.PropertyChanged += OnMainVmPropertyChanged;

        SyncUserMeta();
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        UnsubscribeFromVm();

        if (_mainVm != null)
        {
            _mainVm.PropertyChanged -= OnMainVmPropertyChanged;
            _mainVm = null;
        }

        _avatarBitmap?.Dispose();
        _avatarBitmap = null;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        UnsubscribeFromVm();

        if (DataContext is ProfileViewModel vm)
        {
            _vm = vm;
            _vm.PropertyChanged += OnVmPropertyChanged;
            _vm.ProfileSubjects.CollectionChanged += OnVmCollectionChanged;
            _vm.AvailabilitySlots.CollectionChanged += OnVmCollectionChanged;
            _vm.AvailableGoals.CollectionChanged += OnVmCollectionChanged;
            _loadedAvatarPath = null;

            SyncFromVm();
        }
    }

    private void UnsubscribeFromVm()
    {
        if (_vm == null) return;

        _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm.ProfileSubjects.CollectionChanged -= OnVmCollectionChanged;
        _vm.AvailabilitySlots.CollectionChanged -= OnVmCollectionChanged;
        _vm.AvailableGoals.CollectionChanged -= OnVmCollectionChanged;
        _vm = null;
    }

    private void OnMainVmPropertyChanged(object? sender, PropertyChangedEventArgs e) => SyncUserMeta();

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e) => SyncFromVm();

    private void OnVmCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => SyncFromVm();

    private void SyncUserMeta()
    {
        string? email = _mainVm?.CurrentUserEmail;
        UserMetaText.Text = string.IsNullOrWhiteSpace(email)
            ? "Роль: Студент"
            : $"{email} • Роль: Студент";
    }

    private void BuildScheduleGrid()
    {
        ScheduleGrid.RowDefinitions.Clear();
        ScheduleGrid.ColumnDefinitions.Clear();
        ScheduleGrid.Children.Clear();
        _slotButtons.Clear();

        ScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition(108, GridUnitType.Pixel));
        for (int c = 0; c < Days.Length; c++)
            ScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));

        ScheduleGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int r = 0; r < TimeIntervals.Length; r++)
            ScheduleGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (int c = 0; c < Days.Length; c++)
        {
            var dayInfo = Days[c];
            var header = new TextBlock
            {
                Text = dayInfo.ShortName,
                FontSize = 12,
                FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            };

            string brushKey = dayInfo.IsWeekend ? "SuccessGreenBrush" : "TextMutedBrush";
            header.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(brushKey));

            Grid.SetRow(header, 0);
            Grid.SetColumn(header, c + 1);
            ScheduleGrid.Children.Add(header);
        }

        for (int r = 0; r < TimeIntervals.Length; r++)
        {
            var interval = TimeIntervals[r];
            var timeLabel = new TextBlock
            {
                Text = interval.Label,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            timeLabel.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("TextMutedBrush"));

            Grid.SetRow(timeLabel, r + 1);
            Grid.SetColumn(timeLabel, 0);
            ScheduleGrid.Children.Add(timeLabel);

            for (int c = 0; c < Days.Length; c++)
            {
                var dayInfo = Days[c];
                var key = (dayInfo.Day, interval.Start, interval.End);

                var btn = new Button();
                btn.Classes.Add("slot-cell");
                btn.Content = BuildDashContent();
                btn.Click += (_, _) => OnScheduleCellClick(dayInfo.Day, interval.Start, interval.End);

                Grid.SetRow(btn, r + 1);
                Grid.SetColumn(btn, c + 1);
                ScheduleGrid.Children.Add(btn);
                _slotButtons[key] = btn;
            }
        }
    }

    private static Control BuildCheckContent() =>
        new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(CheckPathData),
            Stroke = Brushes.White,
            StrokeThickness = 2.2,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Width = 14,
            Height = 14,
            Stretch = Stretch.Uniform
        };

    private static Control BuildDashContent() =>
        new TextBlock
        {
            Text = "—",
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

    private void OnScheduleCellClick(byte day, byte start, byte end)
    {
        if (_vm == null || _vm.IsBusy) return;

        var existing = _vm.AvailabilitySlots.FirstOrDefault(s =>
            s.DayOfWeek == day && s.StartHour < end && s.EndHour > start);

        if (existing != null)
        {
            _vm.RemoveSlotCommand.Execute(existing);
        }
        else
        {
            _vm.SelectedDayOfWeek = day;
            _vm.StartHour = start;
            _vm.EndHour = end;
            _vm.AddSlotCommand.Execute(null);
        }
    }

    private void OnClearScheduleClick(object? sender, RoutedEventArgs e)
    {
        if (_vm == null || _vm.IsBusy) return;

        foreach (var slot in _vm.AvailabilitySlots.ToList())
            _vm.RemoveSlotCommand.Execute(slot);
    }

    private void OnSelectFormTabClick(object? sender, RoutedEventArgs e)
    {
        _isSlotsTab = false;
        UpdateTabVisibility();
    }

    private void OnSelectSlotsTabClick(object? sender, RoutedEventArgs e)
    {
        _isSlotsTab = true;
        UpdateTabVisibility();
    }

    private void OnToggleAddSubjectClick(object? sender, RoutedEventArgs e)
    {
        AddSubjectPanel.IsVisible = !AddSubjectPanel.IsVisible;
    }

    private void OnLogoutClick(object? sender, RoutedEventArgs e)
    {
        _mainVm?.LogoutCommand.Execute(null);
    }

    private void UpdateTabVisibility()
    {
        FormTabPanel.IsVisible = !_isSlotsTab;
        SlotsTabPanel.IsVisible = _isSlotsTab;

        TabFormButton.Classes.Set("active", !_isSlotsTab);
        TabSlotsButton.Classes.Set("active", _isSlotsTab);
    }

    private void OnTimeZoneSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingTimeZone || _vm == null) return;

        if (TimeZoneComboBox.SelectedItem is TimeZoneOption option)
            _vm.TimeZoneOffset = option.Offset;
    }

    private async void OnPickAvatarClick(object? sender, RoutedEventArgs e)
    {
        if (_vm == null || _vm.IsBusy) return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider == null) return;

        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Выберите фото профиля",
                AllowMultiple = false,
                FileTypeFilter = [FilePickerFileTypes.ImageAll]
            });

            if (files.Count == 0) return;

            byte[] bytes;
            await using (var stream = await files[0].OpenReadAsync())
            using (var ms = new MemoryStream())
            {
                await stream.CopyToAsync(ms);
                bytes = ms.ToArray();
            }

            if (bytes.Length == 0) return;

            using (var previewStream = new MemoryStream(bytes))
            {
                var nextBitmap = new Bitmap(previewStream);
                _avatarBitmap?.Dispose();
                _avatarBitmap = nextBitmap;
            }

            AvatarImage.Source = _avatarBitmap;
            AvatarImage.IsVisible = true;
            AvatarInitialsText.IsVisible = false;

            await _vm.UploadAvatarAsync(bytes, files[0].Name);
        }
        catch (Exception)
        {
        }
    }

    private void SyncFromVm()
    {
        if (_vm == null) return;

        // 1. Инициалы
        AvatarInitialsText.Text = BuildInitials(_vm.FullName);
        if (!string.Equals(_loadedAvatarPath, _vm.AvatarPath, StringComparison.Ordinal))
        {
            _loadedAvatarPath = _vm.AvatarPath;
            var savedBitmap = AvatarHelper.LoadBitmap(_vm.AvatarPath);
            if (savedBitmap != null)
            {
                AvatarImage.Source = savedBitmap;
                AvatarImage.IsVisible = true;
                AvatarInitialsText.IsVisible = false;
                _avatarBitmap?.Dispose();
                _avatarBitmap = null;
            }
            else if (_avatarBitmap == null)
            {
                AvatarImage.Source = null;
                AvatarImage.IsVisible = false;
                AvatarInitialsText.IsVisible = true;
            }
        }

        // 2. Часовой пояс
        var matchedTz = TimeZones.FirstOrDefault(t => t.Offset == _vm.TimeZoneOffset);
        string tzShort = _vm.TimeZoneOffset >= 0 ? $"UTC+{_vm.TimeZoneOffset}" : $"UTC{_vm.TimeZoneOffset}";

        _syncingTimeZone = true;
        TimeZoneComboBox.SelectedItem = matchedTz;
        _syncingTimeZone = false;

        SlotsSubtitleText.Text = $"Нажимайте на ячейки, чтобы отметить удобное время для занятий ({tzShort})";

        // 3. Автовыбор первой цели, если ничего не выбрано (для удобного добавления предметов)
        if (_vm.SelectedStudyGoal == null && _vm.AvailableGoals.Count > 0)
        {
            var firstProfileGoalId = _vm.ProfileSubjects.FirstOrDefault()?.GoalId;
            _vm.SelectedStudyGoal = _vm.AvailableGoals.FirstOrDefault(g => g.Id == firstProfileGoalId)
                                    ?? _vm.AvailableGoals[0];
        }

        // 4. Процент заполненности анкеты
        int score = 0;
        if (!string.IsNullOrWhiteSpace(_vm.FullName)) score += 20;
        if (!string.IsNullOrWhiteSpace(_vm.University)) score += 20;
        if (!string.IsNullOrWhiteSpace(_vm.Bio)) score += 15;
        if (_vm.ProfileSubjects.Count > 0) score += 25;
        if (_vm.AvailabilitySlots.Count > 0) score += 20;

        CompletenessBadgeText.Text = $"Заполнено на {score}%";

        // 5. Счётчик слотов и подсветка сетки
        int slotsCount = _vm.AvailabilitySlots.Count;
        TabSlotsButton.Content = $"Расписание слотов ({slotsCount})";
        SlotsCounterBadge.Text = $"Выбрано: {slotsCount} {GetSlotsWord(slotsCount)}";

        foreach (var (key, btn) in _slotButtons)
        {
            bool isSelected = _vm.AvailabilitySlots.Any(s =>
                s.DayOfWeek == key.Day && s.StartHour < key.End && s.EndHour > key.Start);
            bool isWeekend = key.Day >= 6;

            btn.Classes.Set("active-weekday", isSelected && !isWeekend);
            btn.Classes.Set("active-weekend", isSelected && isWeekend);
            btn.Content = isSelected ? BuildCheckContent() : BuildDashContent();
        }
    }

    private static string GetSlotsWord(int count)
    {
        int mod100 = count % 100;
        if (mod100 is >= 11 and <= 14) return "слотов";

        return (count % 10) switch
        {
            1 => "слот",
            2 or 3 or 4 => "слота",
            _ => "слотов"
        };
    }

    private static string BuildInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "СТ";

        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";

        return char.ToUpperInvariant(parts[0][0]).ToString();
    }
}
