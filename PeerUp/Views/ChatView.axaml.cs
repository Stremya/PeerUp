using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using PeerUp.Interfaces;
using PeerUp.Models;
using PeerUp.ViewModels;
using TaskStatus = PeerUp.Models.TaskStatus;

namespace PeerUp.Views;

public partial class ChatView : UserControl
{
    private sealed class ChatUiSettings
    {
        public double BubbleFontSize { get; set; } = 13.5;
        public string? BackgroundImagePath { get; set; }
        public string? BackgroundDisplayName { get; set; }
        public double BackgroundDimOpacity { get; set; } = 0.55;
        public double BackgroundPosX { get; set; } = 0.5;
        public double BackgroundPosY { get; set; } = 0.5;
        public double BackgroundZoom { get; set; } = 1.0;
    }

    public static readonly StyledProperty<double> BubbleFontSizeProperty =
        AvaloniaProperty.Register<ChatView, double>(nameof(BubbleFontSize), 13.5);

    public static readonly StyledProperty<double> BubbleLineHeightProperty =
        AvaloniaProperty.Register<ChatView, double>(nameof(BubbleLineHeight), 20.0);

    public static readonly StyledProperty<double> BubbleMaxWidthProperty =
        AvaloniaProperty.Register<ChatView, double>(nameof(BubbleMaxWidth), 560.0);

    public static readonly StyledProperty<Thickness> BubblePaddingProperty =
        AvaloniaProperty.Register<ChatView, Thickness>(nameof(BubblePadding), new Thickness(15, 11));

    private static readonly IBrush[] AvatarPalette =
    [
        new SolidColorBrush(Color.Parse("#6366F1")),
        new SolidColorBrush(Color.Parse("#10B981")),
        new SolidColorBrush(Color.Parse("#0EA5E9")),
        new SolidColorBrush(Color.Parse("#8B5CF6")),
        new SolidColorBrush(Color.Parse("#F59E0B")),
        new SolidColorBrush(Color.Parse("#EC4899"))
    ];

    private static readonly string[] ChatReportReasons =
    [
        "Спам или рекламные ссылки",
        "Оскорбления или токсичное поведение",
        "Неподобающий контент или изображения",
        "Другое нарушение правил"
    ];

    private static readonly IBrush OwnBubbleBgBrush = new SolidColorBrush(Color.Parse("#6366F1"));
    private static readonly IBrush OwnBubbleBorderBrush = new SolidColorBrush(Color.Parse("#818CF8"));
    private static readonly IBrush WhiteBrush = new SolidColorBrush(Colors.White);
    private static readonly IBrush OwnMetaBrush = new SolidColorBrush(Color.Parse("#DCE0FF"));
    private static readonly IBrush GreenBrush = new SolidColorBrush(Color.Parse("#10B981"));
    private static readonly IBrush AmberBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush MutedBrush = new SolidColorBrush(Color.Parse("#94A3B8"));
    private static readonly IBrush ActiveTaskBgBrush = new SolidColorBrush(Color.Parse("#24F59E0B"));
    private static readonly IBrush ActiveTaskBorderBrush = new SolidColorBrush(Color.Parse("#66F59E0B"));
    private static readonly IBrush CompletedTaskBgBrush = new SolidColorBrush(Color.Parse("#2410B981"));
    private static readonly IBrush CompletedTaskBorderBrush = new SolidColorBrush(Color.Parse("#5510B981"));

    private static readonly string AppDataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PeerUp");

    private static readonly string SettingsFilePath = Path.Combine(AppDataDir, "chat_ui_settings.json");

    private static readonly string UploadsFolder = Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory,
        "Uploads");

    private static readonly ConcurrentDictionary<string, Bitmap?> MessageImageCache =
        new(StringComparer.OrdinalIgnoreCase);

    public static readonly FuncValueConverter<string?, Bitmap?> MessageImageConverter =
        new(LoadMessageImage);

    public static readonly FuncValueConverter<int, IBrush> AvatarBrushConverter =
        new(id => AvatarPalette[Math.Abs(id) % AvatarPalette.Length]);

    public static readonly FuncValueConverter<int, IBrush> ScoreBrushConverter =
        new(score =>
        {
            if (score >= 80) return GreenBrush;
            if (score >= 50) return AmberBrush;
            return MutedBrush;
        });

    public static readonly FuncValueConverter<int, bool> IsZeroConverter =
        new(count => count == 0);

    public static readonly FuncValueConverter<int, bool> IsNotZeroConverter =
        new(count => count > 0);

    public static readonly FuncMultiValueConverter<bool, bool> AnyTrueConverter =
        new(values => values.Any(v => v));

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, string> ConversationSubtitleConverter =
        new(item =>
        {
            if (item == null) return string.Empty;
            if (!string.IsNullOrWhiteSpace(item.SubjectsSummary) && item.SubjectsSummary != "Предметы не указаны")
                return item.SubjectsSummary;
            return item.CompanionUniversity;
        });

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, string> HeaderMetaConverter =
        new(item =>
        {
            if (item == null) return string.Empty;
            var parts = new List<string> { $"Совпадение {item.MatchScore}%" };

            if (!string.IsNullOrWhiteSpace(item.SubjectsSummary) && item.SubjectsSummary != "Предметы не указаны")
                parts.Add(item.SubjectsSummary);
            else if (!string.IsNullOrWhiteSpace(item.CompanionUniversity) && item.CompanionUniversity != "Вуз не указан")
                parts.Add(item.CompanionUniversity);

            parts.Add("Заявка принята");
            return string.Join(" • ", parts);
        });

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, bool> HasFirstSlotConverter =
        new(item => item != null && item.CompanionSlots.Count > 0);

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, string> FirstSlotConverter =
        new(item =>
        {
            if (item == null || item.CompanionSlots.Count == 0)
                return string.Empty;

            var slot = item.CompanionSlots
                .OrderBy(s => s.DayOfWeek)
                .ThenBy(s => s.StartHour)
                .First();

            string day = slot.DayOfWeek switch
            {
                1 => "ПН",
                2 => "ВТ",
                3 => "СР",
                4 => "ЧТ",
                5 => "ПТ",
                6 => "СБ",
                0 or 7 => "ВС",
                _ => $"Д{slot.DayOfWeek}"
            };

            return $"{day} {slot.StartHour:00}:00";
        });

    public static readonly FuncValueConverter<TaskStatus, bool> IsTaskActiveConverter =
        new(status => status == TaskStatus.Active);

    public static readonly FuncValueConverter<TaskStatus, bool> IsTaskCompletedConverter =
        new(status => status == TaskStatus.Completed);

    public static readonly FuncValueConverter<TaskStatus, string> TaskStatusLabelConverter =
        new(status => status == TaskStatus.Completed ? "Выполнено" : "В процессе");

    public static readonly FuncValueConverter<TaskStatus, IBrush> TaskStatusBgConverter =
        new(status => status == TaskStatus.Completed ? CompletedTaskBgBrush : ActiveTaskBgBrush);

    public static readonly FuncValueConverter<TaskStatus, IBrush> TaskStatusBorderConverter =
        new(status => status == TaskStatus.Completed ? CompletedTaskBorderBrush : ActiveTaskBorderBrush);

    public static readonly FuncValueConverter<TaskStatus, IBrush> TaskStatusFgConverter =
        new(status => status == TaskStatus.Completed ? GreenBrush : AmberBrush);

    public static readonly FuncValueConverter<TaskStatus, IBrush> TaskCheckBgConverter =
        new(status => status == TaskStatus.Completed ? GreenBrush : Brushes.Transparent);

    public static readonly FuncValueConverter<TaskStatus, IBrush> TaskCheckBorderConverter =
        new(status => status == TaskStatus.Completed ? GreenBrush : OwnBubbleBgBrush);

    public static readonly FuncValueConverter<TaskStatus, IBrush> TaskTitleBrushConverter =
        new(status => status == TaskStatus.Completed
            ? MutedBrush
            : ResolveThemeBrush("TextPrimaryBrush", "#F8FAFC"));

    public static readonly FuncValueConverter<TaskStatus, TextDecorationCollection?> TaskTitleDecorationConverter =
        new(status => status == TaskStatus.Completed ? TextDecorations.Strikethrough : null);

    public static readonly FuncMultiValueConverter<object?, HorizontalAlignment> MessageAlignmentConverter =
        new(values =>
        {
            var list = values.ToList();
            if (list.Count >= 2 && list[0] is int senderId && list[1] is int currentUserId && senderId == currentUserId)
                return HorizontalAlignment.Right;

            return HorizontalAlignment.Left;
        });

    public static readonly FuncMultiValueConverter<object?, IBrush> MessageBubbleBackgroundConverter =
        new(values =>
        {
            var list = values.ToList();
            if (list.Count >= 2 && list[0] is int senderId && list[1] is int currentUserId && senderId == currentUserId)
                return OwnBubbleBgBrush;

            return ResolveThemeBrush("BgSurfaceBrush", "#151C2E");
        });

    public static readonly FuncMultiValueConverter<object?, IBrush> MessageBubbleBorderConverter =
        new(values =>
        {
            var list = values.ToList();
            if (list.Count >= 2 && list[0] is int senderId && list[1] is int currentUserId && senderId == currentUserId)
                return OwnBubbleBorderBrush;

            return ResolveThemeBrush("BorderDefaultBrush", "#27324A");
        });

    public static readonly FuncMultiValueConverter<object?, IBrush> MessageTextBrushConverter =
        new(values =>
        {
            var list = values.ToList();
            if (list.Count >= 2 && list[0] is int senderId && list[1] is int currentUserId && senderId == currentUserId)
                return WhiteBrush;

            return ResolveThemeBrush("TextPrimaryBrush", "#F8FAFC");
        });

    public static readonly FuncMultiValueConverter<object?, IBrush> MessageMetaBrushConverter =
        new(values =>
        {
            var list = values.ToList();
            if (list.Count >= 2 && list[0] is int senderId && list[1] is int currentUserId && senderId == currentUserId)
                return OwnMetaBrush;

            return ResolveThemeBrush("TextMutedBrush", "#94A3B8");
        });

    public static readonly FuncMultiValueConverter<object?, string> MessageFooterConverter =
        new(values =>
        {
            var list = values.ToList();
            if (list.Count < 4)
                return string.Empty;

            bool isOwn = list[0] is int senderId && list[1] is int currentUserId && senderId == currentUserId;
            string time = list[2] is DateTime dt ? dt.ToString("dd.MM HH:mm") : string.Empty;
            bool isRead = list[3] is bool r && r;

            if (isOwn)
                return isRead ? $"{time} • Прочитано" : time;

            string? companionName = list.Count >= 5 ? list[4] as string : null;
            return !string.IsNullOrWhiteSpace(companionName)
                ? $"{companionName} • {time}"
                : time;
        });

    private ChatViewModel? _vm;
    private MainViewModel? _mainVm;
    private int _selectedChatReportReasonIndex;
    private bool _isSubmittingChatReport;

    private Bitmap? _customBackgroundBitmap;
    private string? _backgroundImagePath;
    private string? _backgroundDisplayName;
    private double _bgPosX = 0.5;
    private double _bgPosY = 0.5;
    private double _bgZoom = 1.0;
    private bool _isDraggingBg;
    private Point _lastDragPoint;
    private bool _loadingSettings;

    public double BubbleFontSize
    {
        get => GetValue(BubbleFontSizeProperty);
        set => SetValue(BubbleFontSizeProperty, value);
    }

    public double BubbleLineHeight
    {
        get => GetValue(BubbleLineHeightProperty);
        set => SetValue(BubbleLineHeightProperty, value);
    }

    public double BubbleMaxWidth
    {
        get => GetValue(BubbleMaxWidthProperty);
        set => SetValue(BubbleMaxWidthProperty, value);
    }

    public Thickness BubblePadding
    {
        get => GetValue(BubblePaddingProperty);
        set => SetValue(BubblePaddingProperty, value);
    }

    public ChatView()
    {
        InitializeComponent();
        ChatBackgroundCanvas.SizeChanged += (_, _) => UpdateBackgroundLayout();
        LoadUiSettings();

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

        UpdateReportButtonVisibility();
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        UnsubscribeVm();

        if (_mainVm != null)
        {
            _mainVm.PropertyChanged -= OnMainVmPropertyChanged;
            _mainVm = null;
        }
    }

    private void OnMainVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentUserRole))
            UpdateReportButtonVisibility();
    }

    private void UpdateReportButtonVisibility()
    {
        bool isModer = _mainVm?.CurrentUserRole == UserRole.Moder;
        ChatReportBtn.IsVisible = !isModer;
        if (isModer)
            ChatReportModalOverlay.IsVisible = false;
    }

    private void OnOpenChatReportModalClick(object? sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedConversation == null || _mainVm?.CurrentUserRole == UserRole.Moder)
            return;

        ChatReportTargetNameRun.Text = string.IsNullOrWhiteSpace(_vm.SelectedCompanionName)
            ? "Собеседник"
            : _vm.SelectedCompanionName;
        ChatReportCommentBox.Text = string.Empty;
        ChatReportStatusBorder.IsVisible = false;
        ChatReportStatusText.Text = string.Empty;
        SelectChatReportReason(0);
        ChatReportModalOverlay.IsVisible = true;
    }

    private void OnCloseChatReportModalClick(object? sender, RoutedEventArgs e)
    {
        if (_isSubmittingChatReport)
            return;

        ChatReportModalOverlay.IsVisible = false;
    }

    private void OnSelectChatReportReasonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int index))
            SelectChatReportReason(index);
    }

    private void SelectChatReportReason(int index)
    {
        _selectedChatReportReasonIndex = Math.Clamp(index, 0, ChatReportReasons.Length - 1);

        Button[] buttons = [ChatReasonBtn0, ChatReasonBtn1, ChatReasonBtn2, ChatReasonBtn3];
        Border[] rings = [ChatReasonRing0, ChatReasonRing1, ChatReasonRing2, ChatReasonRing3];
        Border[] dots = [ChatReasonDot0, ChatReasonDot1, ChatReasonDot2, ChatReasonDot3];

        for (int i = 0; i < buttons.Length; i++)
        {
            bool isSelected = i == _selectedChatReportReasonIndex;
            buttons[i].Classes.Set("selected", isSelected);
            dots[i].IsVisible = isSelected;
            rings[i].Bind(Border.BorderBrushProperty,
                this.GetResourceObservable(isSelected ? "DangerRedBrush" : "TextMutedBrush"));
        }
    }

    private async void OnSubmitChatReportClick(object? sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedConversation == null || _isSubmittingChatReport || _mainVm?.CurrentUserRole == UserRole.Moder)
            return;

        int reportedUserId = GetReportedUserId();
        if (reportedUserId <= 0 || _vm.CurrentUserId <= 0)
        {
            ShowChatReportError("Не удалось определить собеседника для жалобы.");
            return;
        }

        string baseReason = ChatReportReasons[_selectedChatReportReasonIndex];
        string comment = ChatReportCommentBox.Text?.Trim() ?? string.Empty;
        string fullReason = string.IsNullOrEmpty(comment) ? baseReason : $"{baseReason}. {comment}";

        SetChatReportBusy(true);
        ChatReportStatusBorder.IsVisible = false;

        try
        {
            using var scope = App.Provider?.CreateScope();
            var moderationService = scope?.ServiceProvider.GetService<IModerationService>();
            if (moderationService == null)
            {
                ShowChatReportError("Сервис модерации недоступен.");
                return;
            }

            var complaint = await moderationService.SubmitComplaintAsync(_vm.CurrentUserId, reportedUserId, fullReason);
            if (complaint == null)
            {
                ShowChatReportError("Не удалось отправить жалобу. Попробуйте позже.");
                return;
            }

            ChatReportCommentBox.Text = string.Empty;
            ChatReportModalOverlay.IsVisible = false;
            _vm.CallStatusMessage = "Жалоба отправлена модератору.";
        }
        catch (Exception)
        {
            ShowChatReportError("Ошибка при отправке жалобы.");
        }
        finally
        {
            SetChatReportBusy(false);
        }
    }

    private int GetReportedUserId()
    {
        var req = _vm?.SelectedConversation?.Request;
        if (req == null || _vm == null)
            return 0;

        return req.SenderId == _vm.CurrentUserId ? req.ReceiverId : req.SenderId;
    }

    private void ShowChatReportError(string message)
    {
        ChatReportStatusText.Text = message;
        ChatReportStatusBorder.IsVisible = true;
    }

    private void SetChatReportBusy(bool busy)
    {
        _isSubmittingChatReport = busy;
        ChatReportCommentBox.IsEnabled = !busy;
        ChatReportCancelBtn.IsEnabled = !busy;
        ChatReportSubmitBtn.IsEnabled = !busy;
    }

    private static Bitmap? LoadMessageImage(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
            return null;

        string trimmed = imagePath.Trim();
        if (MessageImageCache.TryGetValue(trimmed, out var cached) && cached != null)
            return cached;

        string fullPath = Path.IsPathRooted(trimmed)
            ? trimmed
            : Path.Combine(UploadsFolder, trimmed);

        if (!File.Exists(fullPath))
            return null;

        try
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            using var ms = new MemoryStream(bytes);
            var bitmap = new Bitmap(ms);
            MessageImageCache[trimmed] = bitmap;
            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async void OnAttachImageClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ChatViewModel vm)
            return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider == null)
            return;

        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Выберите изображение для отправки",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Изображения")
                    {
                        Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp"]
                    }
                ]
            });

            var file = files.FirstOrDefault();
            if (file == null)
                return;

            await using var stream = await file.OpenReadAsync();
            await vm.AttachImageAsync(stream, file.Name, file.TryGetLocalPath());
        }
        catch (Exception)
        {
            vm.ErrorMessage = "Не удалось открыть выбранное изображение.";
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        UnsubscribeVm();

        if (DataContext is ChatViewModel vm)
        {
            _vm = vm;
            _vm.PropertyChanged += OnVmPropertyChanged;
            _vm.Conversations.CollectionChanged += OnConversationsCollectionChanged;
            _vm.Messages.CollectionChanged += OnMessagesCollectionChanged;

            ApplyDialogSearch();
            UpdateStarterTemplates();
            ScrollMessagesToEnd();
        }
    }

    private void UnsubscribeVm()
    {
        if (_vm == null) return;
        _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm.Conversations.CollectionChanged -= OnConversationsCollectionChanged;
        _vm.Messages.CollectionChanged -= OnMessagesCollectionChanged;
        _vm = null;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChatViewModel.SelectedConversation))
        {
            AddTaskPanel.IsVisible = false;
            BackgroundEditOverlay.IsVisible = false;
            ChatReportModalOverlay.IsVisible = false;
            UpdateStarterTemplates();
            ScrollMessagesToEnd();
            Dispatcher.UIThread.Post(UpdateBackgroundLayout, DispatcherPriority.Render);
        }
    }

    private void OnConversationsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => ApplyDialogSearch();

    private void OnMessagesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => ScrollMessagesToEnd();

    private void ScrollMessagesToEnd()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (MessagesScrollViewer.IsVisible)
                MessagesScrollViewer.ScrollToEnd();
        }, DispatcherPriority.Background);
    }

    private void OnDialogSearchTextChanged(object? sender, TextChangedEventArgs e)
        => ApplyDialogSearch();

    private void ApplyDialogSearch()
    {
        if (_vm == null) return;

        string q = DialogSearchBox.Text?.Trim() ?? string.Empty;
        ConversationsList.ItemsSource = string.IsNullOrEmpty(q)
            ? _vm.Conversations
            : _vm.Conversations.Where(c =>
                c.CompanionName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || c.CompanionUniversity.Contains(q, StringComparison.OrdinalIgnoreCase)
                || c.SubjectsSummary.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void UpdateStarterTemplates()
    {
        var conv = _vm?.SelectedConversation;
        string subject = conv?.CompanionSubjects
            .Select(ps => ps.Subject?.Name)
            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "учёбе";

        if (conv != null && conv.MatchScore > 0)
            StarterTemplateText0.Text = $"Привет! У нас {conv.MatchScore}% совпадения по {subject} — давай созвонимся и составим план?";
        else
            StarterTemplateText0.Text = $"Привет! Давай созвонимся и составим план занятий по {subject}?";

        StarterTemplateText1.Text = $"Привет! Подскажи, какие темы по {subject} сейчас для тебя самые приоритетные?";
        StarterTemplateText2.Text = "Привет! Давай сразу закрепим первую учебную задачу вверху чата?";
    }

    private void OnStarterTemplateClick(object? sender, RoutedEventArgs e)
    {
        if (_vm == null || sender is not Button { Tag: string idx })
            return;

        string text = idx switch
        {
            "0" => StarterTemplateText0.Text ?? string.Empty,
            "1" => StarterTemplateText1.Text ?? string.Empty,
            _ => StarterTemplateText2.Text ?? string.Empty
        };

        if (string.IsNullOrWhiteSpace(text))
            return;

        _vm.DraftMessage = text;
        if (_vm.SendMessageCommand.CanExecute(null))
            _vm.SendMessageCommand.Execute(null);
    }

    private void OnToggleAddTaskClick(object? sender, RoutedEventArgs e)
    {
        AddTaskPanel.IsVisible = !AddTaskPanel.IsVisible;
        if (AddTaskPanel.IsVisible)
            NewTaskTitleBox.Focus();
    }

    private void OnCloseAddTaskClick(object? sender, RoutedEventArgs e)
        => AddTaskPanel.IsVisible = false;

    private void OnCreateTaskClicked(object? sender, RoutedEventArgs e)
        => AddTaskPanel.IsVisible = false;

    private void OnBubblePresetClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string preset })
            return;

        double size = preset switch
        {
            "compact" => 12.0,
            "large" => 15.5,
            _ => 13.5
        };

        BubbleSizeSlider.Value = size;
        ApplyBubbleSize(size, save: true);
    }

    private void OnBubbleSizeSliderChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loadingSettings)
            return;

        ApplyBubbleSize(e.NewValue, save: true);
    }

    private void ApplyBubbleSize(double fontSize, bool save)
    {
        double clamped = Math.Clamp(Math.Round(fontSize * 2.0) / 2.0, 11.0, 18.0);
        double ratio = (clamped - 11.0) / 7.0;

        BubbleFontSize = clamped;
        BubbleLineHeight = Math.Round(clamped * 1.48);
        BubbleMaxWidth = Math.Round(420.0 + ratio * 280.0);

        double padH = Math.Round(11.0 + ratio * 10.0);
        double padV = Math.Round(7.0 + ratio * 8.0);
        BubblePadding = new Thickness(padH, padV);

        BubbleSizeLabel.Text = $"{clamped:0.#} px";
        SizeCompactBtn.Classes.Set("active", clamped <= 12.5);
        SizeMediumBtn.Classes.Set("active", clamped > 12.5 && clamped < 15.0);
        SizeLargeBtn.Classes.Set("active", clamped >= 15.0);

        if (save)
            SaveUiSettings();
    }

    private async void OnPickBackgroundImageClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider == null)
            return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Выберите фон для чата",
            AllowMultiple = false,
            FileTypeFilter = [FilePickerFileTypes.ImageAll]
        });

        var file = files.FirstOrDefault();
        if (file == null)
            return;

        string displayName = file.Name;
        string? localPath = file.TryGetLocalPath();
        string? storedPath = null;

        try
        {
            Directory.CreateDirectory(AppDataDir);
            string ext = Path.GetExtension(displayName);
            if (string.IsNullOrWhiteSpace(ext))
                ext = ".png";

            foreach (var oldFile in Directory.GetFiles(AppDataDir, "chat_bg_*"))
            {
                try
                {
                    File.Delete(oldFile);
                }
                catch (Exception)
                {
                }
            }

            string destPath = Path.Combine(AppDataDir, $"chat_bg_{DateTime.UtcNow.Ticks}{ext}");
            if (!string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath))
            {
                File.Copy(localPath, destPath, overwrite: true);
            }
            else
            {
                await using var sourceStream = await file.OpenReadAsync();
                await using var destStream = File.Create(destPath);
                await sourceStream.CopyToAsync(destStream);
            }

            storedPath = destPath;
        }
        catch (Exception)
        {
            storedPath = !string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath) ? localPath : null;
        }

        if (string.IsNullOrWhiteSpace(storedPath))
            return;

        _bgPosX = 0.5;
        _bgPosY = 0.5;
        SetZoomValue(1.0);
        ApplyBackgroundImage(storedPath, displayName, save: true);

        ChatSettingsBtn.Flyout?.Hide();
        BackgroundEditOverlay.IsVisible = true;
    }

    private void OnStartBackgroundEditClick(object? sender, RoutedEventArgs e)
    {
        if (_customBackgroundBitmap == null)
            return;

        ChatSettingsBtn.Flyout?.Hide();
        SetZoomValue(_bgZoom);
        BackgroundEditOverlay.IsVisible = true;
    }

    private void OnCenterBackgroundClick(object? sender, RoutedEventArgs e)
    {
        _bgPosX = 0.5;
        _bgPosY = 0.5;
        SetZoomValue(1.0);
        UpdateBackgroundLayout();
        SaveUiSettings();
    }

    private void OnFinishBackgroundEditClick(object? sender, RoutedEventArgs e)
    {
        _isDraggingBg = false;
        BackgroundEditOverlay.IsVisible = false;
        SaveUiSettings();
    }

    private void OnBackgroundZoomSliderChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loadingSettings)
            return;

        _bgZoom = Math.Clamp(e.NewValue, 1.0, 2.5);
        BackgroundZoomLabel.Text = $"{Math.Round(_bgZoom * 100)}%";
        UpdateBackgroundLayout();
    }

    private void SetZoomValue(double zoom)
    {
        _bgZoom = Math.Clamp(zoom, 1.0, 2.5);
        bool prev = _loadingSettings;
        _loadingSettings = true;
        BackgroundZoomSlider.Value = _bgZoom;
        BackgroundZoomLabel.Text = $"{Math.Round(_bgZoom * 100)}%";
        _loadingSettings = prev;
    }

    private void OnBgDragPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(ChatBackgroundDragLayer).Properties.IsLeftButtonPressed)
            return;

        _isDraggingBg = true;
        _lastDragPoint = e.GetPosition(ChatBackgroundDragLayer);
        e.Pointer.Capture(ChatBackgroundDragLayer);
        e.Handled = true;
    }

    private void OnBgDragPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isDraggingBg || _customBackgroundBitmap == null)
            return;

        Point current = e.GetPosition(ChatBackgroundDragLayer);
        double dx = current.X - _lastDragPoint.X;
        double dy = current.Y - _lastDragPoint.Y;
        _lastDragPoint = current;

        double cw = ChatBackgroundCanvas.Bounds.Width;
        double ch = ChatBackgroundCanvas.Bounds.Height;
        double bw = _customBackgroundBitmap.PixelSize.Width;
        double bh = _customBackgroundBitmap.PixelSize.Height;

        if (cw <= 0 || ch <= 0 || bw <= 0 || bh <= 0)
            return;

        double scale = Math.Max(cw / bw, ch / bh) * _bgZoom;
        double overflowX = Math.Max(0, bw * scale - cw);
        double overflowY = Math.Max(0, bh * scale - ch);

        if (overflowX > 0.5)
            _bgPosX = Math.Clamp(_bgPosX - dx / overflowX, 0.0, 1.0);

        if (overflowY > 0.5)
            _bgPosY = Math.Clamp(_bgPosY - dy / overflowY, 0.0, 1.0);

        UpdateBackgroundLayout();
        e.Handled = true;
    }

    private void OnBgDragPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isDraggingBg)
            return;

        _isDraggingBg = false;
        e.Pointer.Capture(null);
        SaveUiSettings();
        e.Handled = true;
    }

    private void OnBgDragPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (_customBackgroundBitmap == null)
            return;

        double step = e.Delta.Y > 0 ? 0.1 : -0.1;
        SetZoomValue(_bgZoom + step);
        UpdateBackgroundLayout();
        SaveUiSettings();
        e.Handled = true;
    }

    private void UpdateBackgroundLayout()
    {
        if (_customBackgroundBitmap == null || !ChatBackgroundCanvas.IsVisible)
            return;

        double cw = ChatBackgroundCanvas.Bounds.Width;
        double ch = ChatBackgroundCanvas.Bounds.Height;
        double bw = _customBackgroundBitmap.PixelSize.Width;
        double bh = _customBackgroundBitmap.PixelSize.Height;

        if (cw <= 0 || ch <= 0 || bw <= 0 || bh <= 0)
            return;

        double scale = Math.Max(cw / bw, ch / bh) * _bgZoom;
        double imgW = bw * scale;
        double imgH = bh * scale;

        double overflowX = Math.Max(0, imgW - cw);
        double overflowY = Math.Max(0, imgH - ch);

        ChatBackgroundImage.Width = imgW;
        ChatBackgroundImage.Height = imgH;
        Canvas.SetLeft(ChatBackgroundImage, -overflowX * _bgPosX);
        Canvas.SetTop(ChatBackgroundImage, -overflowY * _bgPosY);
    }

    private void OnResetBackgroundImageClick(object? sender, RoutedEventArgs e)
    {
        ClearBackgroundImage(save: true);
    }

    private void OnBackgroundDimSliderChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loadingSettings)
            return;

        ApplyBackgroundDim(e.NewValue, save: true);
    }

    private void ApplyBackgroundImage(string path, string? displayName, bool save)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var bitmap = new Bitmap(stream);
            SetBackgroundBitmap(bitmap, displayName ?? Path.GetFileName(path), path, save);
        }
        catch (Exception)
        {
            ClearBackgroundImage(save: false);
        }
    }

    private void SetBackgroundBitmap(Bitmap bitmap, string displayName, string? path, bool save)
    {
        var previous = _customBackgroundBitmap;
        _customBackgroundBitmap = bitmap;
        _backgroundImagePath = path;
        _backgroundDisplayName = displayName;

        ChatBackgroundImage.Source = bitmap;
        ChatBackgroundCanvas.IsVisible = true;
        ChatBackgroundOverlay.IsVisible = true;
        BackgroundDimPanel.IsVisible = true;
        ResetBackgroundBtn.IsEnabled = true;
        BackgroundFileLabel.Text = displayName;

        Dispatcher.UIThread.Post(UpdateBackgroundLayout, DispatcherPriority.Render);

        previous?.Dispose();

        if (save)
            SaveUiSettings();
    }

    private void ClearBackgroundImage(bool save)
    {
        var previous = _customBackgroundBitmap;
        _customBackgroundBitmap = null;
        _backgroundImagePath = null;
        _backgroundDisplayName = null;
        _bgPosX = 0.5;
        _bgPosY = 0.5;
        SetZoomValue(1.0);

        ChatBackgroundImage.Source = null;
        ChatBackgroundCanvas.IsVisible = false;
        ChatBackgroundOverlay.IsVisible = false;
        BackgroundEditOverlay.IsVisible = false;
        BackgroundDimPanel.IsVisible = false;
        ResetBackgroundBtn.IsEnabled = false;
        BackgroundFileLabel.Text = "Стандартный фон";

        previous?.Dispose();

        if (save)
            SaveUiSettings();
    }

    private void ApplyBackgroundDim(double opacity, bool save)
    {
        double clamped = Math.Clamp(opacity, 0.0, 0.85);
        ChatBackgroundOverlay.Opacity = clamped;
        BackgroundDimLabel.Text = $"{Math.Round(clamped * 100)}%";

        if (save)
            SaveUiSettings();
    }

    private void LoadUiSettings()
    {
        _loadingSettings = true;
        try
        {
            ChatUiSettings? settings = null;
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                settings = JsonSerializer.Deserialize<ChatUiSettings>(json);
            }

            double size = settings?.BubbleFontSize ?? 13.5;
            double dim = settings?.BackgroundDimOpacity ?? 0.55;
            _bgPosX = Math.Clamp(settings?.BackgroundPosX ?? 0.5, 0.0, 1.0);
            _bgPosY = Math.Clamp(settings?.BackgroundPosY ?? 0.5, 0.0, 1.0);
            SetZoomValue(settings?.BackgroundZoom ?? 1.0);

            BubbleSizeSlider.Value = size;
            ApplyBubbleSize(size, save: false);

            BackgroundDimSlider.Value = dim;
            ApplyBackgroundDim(dim, save: false);

            if (!string.IsNullOrWhiteSpace(settings?.BackgroundImagePath) && File.Exists(settings.BackgroundImagePath))
                ApplyBackgroundImage(settings.BackgroundImagePath, settings.BackgroundDisplayName, save: false);
        }
        catch (Exception)
        {
            ApplyBubbleSize(13.5, save: false);
            ApplyBackgroundDim(0.55, save: false);
        }
        finally
        {
            _loadingSettings = false;
        }
    }

    private void SaveUiSettings()
    {
        try
        {
            Directory.CreateDirectory(AppDataDir);

            var data = new ChatUiSettings
            {
                BubbleFontSize = BubbleFontSize,
                BackgroundImagePath = _backgroundImagePath,
                BackgroundDisplayName = _backgroundDisplayName,
                BackgroundDimOpacity = ChatBackgroundOverlay.Opacity,
                BackgroundPosX = _bgPosX,
                BackgroundPosY = _bgPosY,
                BackgroundZoom = _bgZoom
            };

            File.WriteAllText(SettingsFilePath, JsonSerializer.Serialize(data));
        }
        catch (Exception)
        {
        }
    }

    private static IBrush ResolveThemeBrush(string key, string fallbackHex)
    {
        if (Application.Current != null
            && Application.Current.TryFindResource(key, Application.Current.ActualThemeVariant, out var res)
            && res is IBrush brush)
        {
            return brush;
        }

        return new SolidColorBrush(Color.Parse(fallbackHex));
    }
}