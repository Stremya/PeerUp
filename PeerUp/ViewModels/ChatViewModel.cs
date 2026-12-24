using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;
using TaskStatus = PeerUp.Models.TaskStatus;

namespace PeerUp.ViewModels;

public partial class ChatViewModel : ViewModelBase, IDisposable
{
    public const int MaxMessageLength = 1000;
    public const int MaxTaskTitleLength = 200;
    public const int DefaultCallPort = 5050;
    private static readonly TimeSpan VideoFrameInterval = TimeSpan.FromMilliseconds(33);

    private readonly IChatService _chatService;
    private readonly IRequestService _requestService;
    private readonly ICallService? _callService;
    private readonly ITaskService? _taskService;
    private readonly IFileStorageService? _fileStorageService;
    private readonly DispatcherTimer _videoTimer;

    private int _currentUserId;
    private CancellationTokenSource? _loadConversationCts;
    private bool _disposed;
    private bool _isPollingFrames;
    private MemoryStream? _pendingImageStream;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendMessageCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateTaskCommand))]
    private BuddyRequestItemViewModel? _selectedConversation;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendMessageCommand))]
    private string _draftMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendMessageCommand))]
    private bool _isSending;

    [ObservableProperty]
    private string? _pendingImageFileName;

    [ObservableProperty]
    private string? _pendingImageLocalPath;

    [ObservableProperty]
    private Bitmap? _pendingImagePreview;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateTaskCommand))]
    private string _newTaskTitle = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateTaskCommand))]
    private bool _isTaskBusy;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _callStatusMessage;

    [ObservableProperty]
    private bool _isInCall;

    [ObservableProperty]
    private bool _isMicrophoneEnabled = true;

    [ObservableProperty]
    private bool _isCameraEnabled = true;

    [ObservableProperty]
    private string? _incomingCallSource;

    [ObservableProperty]
    private string _callTargetHost = string.Empty;

    [ObservableProperty]
    private int _callTargetPort = DefaultCallPort;

    [ObservableProperty]
    private Bitmap? _localVideoFrame;

    [ObservableProperty]
    private Bitmap? _remoteVideoFrame;

    public ChatViewModel(IChatService chatService, IRequestService requestService)
        : this(chatService, requestService, null, null, null)
    {
    }

    public ChatViewModel(
        IChatService chatService,
        IRequestService requestService,
        ICallService? callService,
        ITaskService? taskService = null,
        IFileStorageService? fileStorageService = null)
    {
        _chatService = chatService;
        _requestService = requestService;
        _callService = callService;
        _taskService = taskService;
        _fileStorageService = fileStorageService;

        _videoTimer = new DispatcherTimer(VideoFrameInterval, DispatcherPriority.Background, OnVideoTimerTick);

        if (_callService != null)
        {
            _callService.IncomingCallReceived += OnIncomingCallReceived;
            _callService.CallEnded += OnCallEnded;
            _callService.MicrophoneToggled += OnMicrophoneToggled;
            IsInCall = _callService.IsInCall;
        }
    }

    public int CurrentUserId
    {
        get => _currentUserId;
        private set
        {
            if (_currentUserId == value)
                return;

            _currentUserId = value;
            OnPropertyChanged(nameof(CurrentUserId));
            OnPropertyChanged(nameof(SelectedCompanionName));
            OnPropertyChanged(nameof(SelectedCompanionUniversity));
            OnPropertyChanged(nameof(SelectedCompanionInitials));
        }
    }

    public ObservableCollection<BuddyRequestItemViewModel> Conversations { get; } = [];
    public ObservableCollection<ChatMessage> Messages { get; } = [];
    public ObservableCollection<TaskItem> Tasks { get; } = [];

    public bool HasTasks => Tasks.Count > 0;
    public int ActiveTasksCount => Tasks.Count(t => t.Status == TaskStatus.Active);

    public bool CanCreateTask =>
        _taskService != null
        && SelectedConversation?.Request is { Status: RequestStatus.Accepted }
        && !IsTaskBusy
        && !string.IsNullOrWhiteSpace(NewTaskTitle)
        && NewTaskTitle.Trim().Length <= MaxTaskTitleLength;

    public string SelectedCompanionName => SelectedConversation?.CompanionName ?? string.Empty;
    public string SelectedCompanionUniversity => SelectedConversation?.CompanionUniversity ?? string.Empty;
    public string SelectedCompanionInitials => SelectedConversation?.CompanionInitials ?? string.Empty;

    public int RemainingChars => MaxMessageLength - (DraftMessage?.Length ?? 0);

    public bool HasPendingImage => _pendingImageStream != null && !string.IsNullOrWhiteSpace(PendingImageFileName);

    public bool CanSendMessage =>
        SelectedConversation?.Request is { Status: RequestStatus.Accepted }
        && !IsSending
        && (
            (!string.IsNullOrWhiteSpace(DraftMessage) && DraftMessage.Length <= MaxMessageLength)
            || HasPendingImage
        );

    public bool HasRemoteVideo => RemoteVideoFrame != null;
    public bool HasIncomingCall => !string.IsNullOrWhiteSpace(IncomingCallSource);
    public string MicrophoneButtonText => IsMicrophoneEnabled ? "Микрофон: Вкл" : "Микрофон: Выкл";
    public string CameraButtonText => IsCameraEnabled ? "Камера: Вкл" : "Камера: Выкл";

    partial void OnSelectedConversationChanged(BuddyRequestItemViewModel? value)
    {
        OnPropertyChanged(nameof(CanSendMessage));
        OnPropertyChanged(nameof(CanCreateTask));
        OnPropertyChanged(nameof(SelectedCompanionName));
        OnPropertyChanged(nameof(SelectedCompanionUniversity));
        OnPropertyChanged(nameof(SelectedCompanionInitials));
        SendMessageCommand.NotifyCanExecuteChanged();
        CreateTaskCommand.NotifyCanExecuteChanged();
        CallStatusMessage = null;
        NewTaskTitle = string.Empty;
        ClearPendingImage();
        _ = LoadConversationDataAsync();
    }

    partial void OnDraftMessageChanged(string value)
    {
        OnPropertyChanged(nameof(RemainingChars));
        OnPropertyChanged(nameof(CanSendMessage));
        SendMessageCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsSendingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanSendMessage));
        SendMessageCommand.NotifyCanExecuteChanged();
    }

    partial void OnPendingImageFileNameChanged(string? value)
    {
        OnPropertyChanged(nameof(HasPendingImage));
        OnPropertyChanged(nameof(CanSendMessage));
        SendMessageCommand.NotifyCanExecuteChanged();
    }

    partial void OnNewTaskTitleChanged(string value)
    {
        OnPropertyChanged(nameof(CanCreateTask));
        CreateTaskCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsTaskBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCreateTask));
        CreateTaskCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsMicrophoneEnabledChanged(bool value) => OnPropertyChanged(nameof(MicrophoneButtonText));
    partial void OnIsCameraEnabledChanged(bool value) => OnPropertyChanged(nameof(CameraButtonText));
    partial void OnIncomingCallSourceChanged(string? value) => OnPropertyChanged(nameof(HasIncomingCall));
    partial void OnRemoteVideoFrameChanged(Bitmap? value) => OnPropertyChanged(nameof(HasRemoteVideo));

    partial void OnIsInCallChanged(bool value)
    {
        if (_disposed)
            return;

        if (value && _callService != null)
            _videoTimer.Start();
        else
            StopVideoPollingAndClearFrames();
    }

    [RelayCommand]
    public void ClearPendingImage()
    {
        _pendingImageStream?.Dispose();
        _pendingImageStream = null;

        var prev = PendingImagePreview;
        PendingImagePreview = null;
        PendingImageFileName = null;
        PendingImageLocalPath = null;
        prev?.Dispose();

        OnPropertyChanged(nameof(HasPendingImage));
        OnPropertyChanged(nameof(CanSendMessage));
        SendMessageCommand.NotifyCanExecuteChanged();
    }

    public async Task AttachImageAsync(Stream stream, string fileName, string? localPath = null)
    {
        ClearPendingImage();

        var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        memory.Position = 0;

        Bitmap? preview = null;
        try
        {
            preview = new Bitmap(memory);
            memory.Position = 0;
        }
        catch
        {
            preview?.Dispose();
            memory.Dispose();
            ErrorMessage = "Выбранный файл не является корректным изображением.";
            return;
        }

        _pendingImageStream = memory;
        PendingImageFileName = fileName;
        PendingImageLocalPath = localPath;
        PendingImagePreview = preview;

        OnPropertyChanged(nameof(HasPendingImage));
        OnPropertyChanged(nameof(CanSendMessage));
        SendMessageCommand.NotifyCanExecuteChanged();
    }

    public async Task LoadConversationsAsync(int currentUserId, int? preselectRequestId = null)
    {
        CurrentUserId = currentUserId;
        ErrorMessage = null;
        CallStatusMessage = null;

        try
        {
            var incoming = await _requestService.GetIncomingRequestsAsync(currentUserId);
            var outgoing = await _requestService.GetOutgoingRequestsAsync(currentUserId);

            var accepted = incoming
                .Concat(outgoing)
                .Where(r => r.Status == RequestStatus.Accepted)
                .GroupBy(r => r.Id)
                .Select(g => new BuddyRequestItemViewModel(g.First(), currentUserId))
                .ToList();

            Conversations.Clear();
            foreach (var conv in accepted)
                Conversations.Add(conv);

            OnPropertyChanged(nameof(SelectedCompanionName));
            OnPropertyChanged(nameof(SelectedCompanionUniversity));
            OnPropertyChanged(nameof(SelectedCompanionInitials));

            BuddyRequestItemViewModel? target = preselectRequestId.HasValue
                ? Conversations.FirstOrDefault(c => c.Id == preselectRequestId.Value) ?? Conversations.FirstOrDefault()
                : SelectedConversation != null
                    ? Conversations.FirstOrDefault(c => c.Id == SelectedConversation.Id) ?? Conversations.FirstOrDefault()
                    : Conversations.FirstOrDefault();

            if (ReferenceEquals(SelectedConversation, target))
                await LoadConversationDataAsync();
            else
                SelectedConversation = target;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось загрузить список диалогов.";
        }
    }

    private async Task LoadConversationDataAsync()
    {
        var previousCts = _loadConversationCts;
        var cts = new CancellationTokenSource();
        _loadConversationCts = cts;

        previousCts?.Cancel();
        previousCts?.Dispose();

        await LoadMessagesCoreAsync(cts.Token);
        if (cts.IsCancellationRequested || _disposed)
            return;

        await LoadTasksCoreAsync(cts.Token);
    }

    [RelayCommand]
    public Task LoadMessagesAsync() => LoadMessagesCoreAsync(CancellationToken.None);

    private async Task LoadMessagesCoreAsync(CancellationToken ct)
    {
        Messages.Clear();
        ErrorMessage = null;
        var conversation = SelectedConversation;
        if (conversation == null)
            return;

        try
        {
            var history = await _chatService.GetMessagesAsync(conversation.Id);
            if (ct.IsCancellationRequested || SelectedConversation?.Id != conversation.Id)
                return;

            bool hasUnreadIncoming = false;
            foreach (var msg in history)
            {
                if (msg.SenderId != CurrentUserId && !msg.IsRead)
                    hasUnreadIncoming = true;
                Messages.Add(msg);
            }

            if (hasUnreadIncoming && CurrentUserId != 0)
            {
                try
                {
                    await _chatService.MarkAsReadAsync(conversation.Id, CurrentUserId);
                    if (ct.IsCancellationRequested || SelectedConversation?.Id != conversation.Id)
                        return;

                    foreach (var msg in Messages)
                    {
                        if (msg.SenderId != CurrentUserId)
                            msg.IsRead = true;
                    }
                }
                catch (Exception)
                {
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested)
                ErrorMessage = "Не удалось загрузить историю сообщений.";
        }
    }

    public async Task SyncActiveConversationAsync()
    {
        var conversation = SelectedConversation;
        if (conversation == null || CurrentUserId == 0 || IsSending)
            return;

        try
        {
            var latest = await _chatService.GetMessagesAsync(conversation.Id);
            if (SelectedConversation?.Id != conversation.Id)
                return;

            var indexById = new Dictionary<int, int>(Messages.Count);
            for (int i = 0; i < Messages.Count; i++)
                indexById[Messages[i].Id] = i;

            bool hasUnreadIncoming = false;
            foreach (var msg in latest)
            {
                if (indexById.TryGetValue(msg.Id, out int idx))
                {
                    if (Messages[idx].IsRead != msg.IsRead || Messages[idx].ImagePath != msg.ImagePath)
                        Messages[idx] = msg;
                }
                else
                {
                    if (msg.SenderId != CurrentUserId && !msg.IsRead)
                        hasUnreadIncoming = true;
                    Messages.Add(msg);
                }
            }

            if (hasUnreadIncoming)
            {
                await _chatService.MarkAsReadAsync(conversation.Id, CurrentUserId);
                for (int i = 0; i < Messages.Count; i++)
                {
                    if (Messages[i].SenderId != CurrentUserId && !Messages[i].IsRead)
                    {
                        var updated = Messages[i];
                        updated.IsRead = true;
                        Messages[i] = updated;
                    }
                }
            }
        }
        catch (Exception)
        {
        }
    }

    [RelayCommand]
    public Task LoadTasksAsync() => LoadTasksCoreAsync(CancellationToken.None);

    private async Task LoadTasksCoreAsync(CancellationToken ct)
    {
        Tasks.Clear();
        NotifyTasksChanged();
        var conversation = SelectedConversation;
        if (conversation == null || _taskService == null)
            return;

        try
        {
            var items = await _taskService.GetTasksForDialogAsync(conversation.Id);
            if (ct.IsCancellationRequested || SelectedConversation?.Id != conversation.Id)
                return;

            Tasks.Clear();
            foreach (var item in items)
                Tasks.Add(item);
            NotifyTasksChanged();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested)
                ErrorMessage = "Не удалось загрузить закреплённые задачи.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreateTask))]
    public async Task CreateTaskAsync()
    {
        if (!CanCreateTask || _taskService == null || SelectedConversation == null || CurrentUserId == 0)
            return;

        string title = NewTaskTitle.Trim();
        IsTaskBusy = true;
        ErrorMessage = null;

        try
        {
            var created = await _taskService.CreateTaskAsync(SelectedConversation.Id, CurrentUserId, title);
            if (created != null)
            {
                NewTaskTitle = string.Empty;
                await LoadTasksAsync();
            }
            else
            {
                ErrorMessage = "Не удалось закрепить задачу.";
            }
        }
        catch (Exception)
        {
            ErrorMessage = "Ошибка при создании задачи.";
        }
        finally
        {
            IsTaskBusy = false;
        }
    }

    [RelayCommand]
    public async Task CompleteTaskAsync(TaskItem? task)
    {
        if (task == null || _taskService == null || CurrentUserId == 0 || IsTaskBusy)
            return;

        IsTaskBusy = true;
        ErrorMessage = null;

        try
        {
            bool ok = await _taskService.CompleteTaskAsync(task.Id, CurrentUserId);
            if (ok)
                await LoadTasksAsync();
            else
                ErrorMessage = "Не удалось отметить задачу выполненной.";
        }
        catch (Exception)
        {
            ErrorMessage = "Ошибка при обновлении статуса задачи.";
        }
        finally
        {
            IsTaskBusy = false;
        }
    }

    [RelayCommand]
    public async Task DeleteTaskAsync(TaskItem? task)
    {
        if (task == null || _taskService == null || CurrentUserId == 0 || IsTaskBusy)
            return;

        IsTaskBusy = true;
        ErrorMessage = null;

        try
        {
            bool ok = await _taskService.DeleteTaskAsync(task.Id, CurrentUserId);
            if (ok)
            {
                Tasks.Remove(task);
                NotifyTasksChanged();
            }
            else
            {
                ErrorMessage = "Не удалось удалить задачу.";
            }
        }
        catch (Exception)
        {
            ErrorMessage = "Ошибка при удалении задачи.";
        }
        finally
        {
            IsTaskBusy = false;
        }
    }

    private void NotifyTasksChanged()
    {
        OnPropertyChanged(nameof(HasTasks));
        OnPropertyChanged(nameof(ActiveTasksCount));
    }

    [RelayCommand(CanExecute = nameof(CanSendMessage))]
    public async Task SendMessageAsync()
    {
        if (!CanSendMessage || SelectedConversation == null || CurrentUserId == 0)
            return;

        string content = DraftMessage.Trim();
        bool hasImage = HasPendingImage;

        IsSending = true;
        ErrorMessage = null;

        try
        {
            if (hasImage)
            {
                _pendingImageStream!.Position = 0;
                await _chatService.SendImageAsync(
                    SelectedConversation.Id,
                    CurrentUserId,
                    _pendingImageStream,
                    PendingImageFileName!);

                if (!string.IsNullOrWhiteSpace(content))
                    await _chatService.SendMessageAsync(SelectedConversation.Id, CurrentUserId, content);

                ClearPendingImage();
            }
            else
            {
                await _chatService.SendMessageAsync(SelectedConversation.Id, CurrentUserId, content);
            }

            DraftMessage = string.Empty;
            await LoadMessagesAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = hasImage
                ? $"Не удалось отправить изображение: {ex.Message}"
                : "Не удалось отправить сообщение.";
        }
        finally
        {
            IsSending = false;
        }
    }

    [RelayCommand]
    public async Task StartCallAsync()
    {
        if (SelectedConversation == null)
        {
            CallStatusMessage = "Выберите диалог для созвона.";
            return;
        }
        if (_callService == null)
        {
            CallStatusMessage = "Сервис звонков не подключён.";
            return;
        }
        if (string.IsNullOrWhiteSpace(CallTargetHost) || CallTargetPort <= 0)
        {
            CallStatusMessage = "Не указан адрес или порт собеседника для звонка.";
            return;
        }

        try
        {
            CallStatusMessage = $"Вызов {CallTargetHost}:{CallTargetPort}...";
            await _callService.StartOutgoingCallAsync(CallTargetHost.Trim(), CallTargetPort);
            IsInCall = _callService.IsInCall;
            CallStatusMessage = IsInCall ? "Созвон активен." : "Собеседник не принял вызов.";
        }
        catch (Exception)
        {
            IsInCall = _callService.IsInCall;
            CallStatusMessage = "Не удалось начать созвон.";
        }
    }

    [RelayCommand]
    public async Task AcceptIncomingCallAsync()
    {
        if (_callService == null)
            return;

        try
        {
            await _callService.AcceptIncomingCallAsync();
            IncomingCallSource = null;
            IsInCall = _callService.IsInCall;
            CallStatusMessage = "Входящий звонок принят.";
        }
        catch (Exception)
        {
            CallStatusMessage = "Не удалось принять звонок.";
        }
    }

    [RelayCommand]
    public async Task HangUpAsync()
    {
        if (_callService == null)
            return;

        try
        {
            await _callService.HangUpAsync();
        }
        catch (Exception)
        {
            CallStatusMessage = "Ошибка при завершении звонка.";
        }
        finally
        {
            IsInCall = _callService.IsInCall;
            IncomingCallSource = null;
        }
    }

    [RelayCommand]
    public void ToggleMicrophone()
    {
        if (_callService == null)
            return;

        bool next = !IsMicrophoneEnabled;
        _callService.ToggleMicrophone(next);
        IsMicrophoneEnabled = next;
    }

    [RelayCommand]
    public void ToggleCamera()
    {
        if (_callService == null)
            return;

        bool next = !IsCameraEnabled;
        _callService.ToggleCamera(next);
        IsCameraEnabled = next;
    }

    private async void OnVideoTimerTick(object? sender, EventArgs e)
    {
        if (_disposed || !IsInCall || _callService == null || _isPollingFrames)
            return;

        _isPollingFrames = true;
        try
        {
            byte[]? localBytes = null;
            try { localBytes = await _callService.GetLocalVideoFrameBytesAsync(); }
            catch (Exception) { }

            if (_disposed || !IsInCall)
                return;

            byte[]? remoteBytes = null;
            try { remoteBytes = await _callService.GetRemoteVideoFrameBytesAsync(); }
            catch (Exception) { }

            if (_disposed || !IsInCall)
                return;

            ReplaceFrame(ref _localVideoFrame, nameof(LocalVideoFrame), localBytes);
            ReplaceFrame(ref _remoteVideoFrame, nameof(RemoteVideoFrame), remoteBytes);
        }
        finally
        {
            _isPollingFrames = false;
        }
    }

    private void ReplaceFrame(ref Bitmap? targetField, string propertyName, byte[]? jpegBytes)
    {
        if (jpegBytes is null || jpegBytes.Length == 0)
            return;

        Bitmap? nextBitmap = null;
        try
        {
            using var stream = new MemoryStream(jpegBytes, writable: false);
            nextBitmap = new Bitmap(stream);
        }
        catch (Exception)
        {
            nextBitmap?.Dispose();
            return;
        }

        var previous = targetField;
        targetField = nextBitmap;
        OnPropertyChanged(propertyName);
        previous?.Dispose();
    }

    private void StopVideoPollingAndClearFrames()
    {
        _videoTimer.Stop();
        var local = _localVideoFrame;
        var remote = _remoteVideoFrame;
        if (local != null || remote != null)
        {
            _localVideoFrame = null;
            _remoteVideoFrame = null;
            OnPropertyChanged(nameof(LocalVideoFrame));
            OnPropertyChanged(nameof(RemoteVideoFrame));
            local?.Dispose();
            remote?.Dispose();
        }
    }

    private void OnIncomingCallReceived(string callerId)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed)
                return;
            IncomingCallSource = callerId;
            CallStatusMessage = $"Входящий звонок: {callerId}";
        });
    }

    private void OnCallEnded()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed)
                return;
            IsInCall = false;
            IncomingCallSource = null;
            CallStatusMessage = "Звонок завершён.";
        });
    }

    private void OnMicrophoneToggled(bool enabled)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed)
                return;
            IsMicrophoneEnabled = enabled;
        });
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        ClearPendingImage();
        StopVideoPollingAndClearFrames();

        if (_callService != null)
        {
            _callService.IncomingCallReceived -= OnIncomingCallReceived;
            _callService.CallEnded -= OnCallEnded;
            _callService.MicrophoneToggled -= OnMicrophoneToggled;
        }

        _loadConversationCts?.Cancel();
        _loadConversationCts?.Dispose();
        _loadConversationCts = null;
    }
}