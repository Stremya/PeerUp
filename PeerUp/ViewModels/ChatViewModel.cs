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

namespace PeerUp.ViewModels;

public partial class ChatViewModel : ViewModelBase, IDisposable
{
    public const int MaxMessageLength = 1000;
    public const int DefaultCallPort = 5050;
    private static readonly TimeSpan VideoFrameInterval = TimeSpan.FromMilliseconds(33);

    private readonly IChatService _chatService;
    private readonly IRequestService _requestService;
    private readonly IProfileService? _profileService;
    private readonly ICallService? _callService;
    private readonly DispatcherTimer _videoTimer;

    private int _currentUserId;
    private CancellationTokenSource? _loadMessagesCts;
    private bool _disposed;
    private bool _isPollingFrames;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendMessageCommand))]
    private BuddyRequestItemViewModel? _selectedConversation;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendMessageCommand))]
    private string _draftMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendMessageCommand))]
    private bool _isSending;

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
        : this(chatService, requestService, null, null)
    {
    }

    public ChatViewModel(
        IChatService chatService,
        IRequestService requestService,
        ICallService? callService)
        : this(chatService, requestService, null, callService)
    {
    }

    public ChatViewModel(
        IChatService chatService,
        IRequestService requestService,
        IProfileService? profileService,
        ICallService? callService = null)
    {
        _chatService = chatService;
        _requestService = requestService;
        _profileService = profileService;
        _callService = callService;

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

    public string SelectedCompanionName => SelectedConversation?.CompanionName ?? string.Empty;

    public string SelectedCompanionUniversity => SelectedConversation?.CompanionUniversity ?? string.Empty;

    public string SelectedCompanionInitials => SelectedConversation?.CompanionInitials ?? string.Empty;

    public int RemainingChars => MaxMessageLength - (DraftMessage?.Length ?? 0);

    public bool CanSendMessage =>
        SelectedConversation?.Request is { Status: RequestStatus.Accepted }
        && !IsSending
        && !string.IsNullOrWhiteSpace(DraftMessage)
        && DraftMessage.Length <= MaxMessageLength;

    public bool HasRemoteVideo => RemoteVideoFrame != null;

    public bool HasIncomingCall => !string.IsNullOrWhiteSpace(IncomingCallSource);

    public string MicrophoneButtonText => IsMicrophoneEnabled ? "Микрофон: Вкл" : "Микрофон: Выкл";

    public string CameraButtonText => IsCameraEnabled ? "Камера: Вкл" : "Камера: Выкл";

    partial void OnSelectedConversationChanged(BuddyRequestItemViewModel? value)
    {
        OnPropertyChanged(nameof(CanSendMessage));
        OnPropertyChanged(nameof(SelectedCompanionName));
        OnPropertyChanged(nameof(SelectedCompanionUniversity));
        OnPropertyChanged(nameof(SelectedCompanionInitials));
        SendMessageCommand.NotifyCanExecuteChanged();
        CallStatusMessage = null;
        _ = LoadMessagesAsync();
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

    partial void OnIsMicrophoneEnabledChanged(bool value) =>
        OnPropertyChanged(nameof(MicrophoneButtonText));

    partial void OnIsCameraEnabledChanged(bool value) =>
        OnPropertyChanged(nameof(CameraButtonText));

    partial void OnIncomingCallSourceChanged(string? value) =>
        OnPropertyChanged(nameof(HasIncomingCall));

    partial void OnRemoteVideoFrameChanged(Bitmap? value) =>
        OnPropertyChanged(nameof(HasRemoteVideo));

    partial void OnIsInCallChanged(bool value)
    {
        if (_disposed)
            return;

        if (value && _callService != null)
        {
            _videoTimer.Start();
        }
        else
        {
            StopVideoPollingAndClearFrames();
        }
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

            var acceptedRequests = incoming
                .Concat(outgoing)
                .Where(r => r.Status == RequestStatus.Accepted)
                .GroupBy(r => r.Id)
                .Select(g => g.First())
                .ToList();

            var profilesByUserId = await LoadCompanionProfilesAsync(acceptedRequests, currentUserId);

            Conversations.Clear();
            foreach (var request in acceptedRequests)
            {
                var companionId = request.SenderId == currentUserId ? request.ReceiverId : request.SenderId;
                profilesByUserId.TryGetValue(companionId, out var profile);
                Conversations.Add(new BuddyRequestItemViewModel(request, currentUserId, profile));
            }

            OnPropertyChanged(nameof(SelectedCompanionName));
            OnPropertyChanged(nameof(SelectedCompanionUniversity));
            OnPropertyChanged(nameof(SelectedCompanionInitials));

            BuddyRequestItemViewModel? target = preselectRequestId.HasValue
                ? Conversations.FirstOrDefault(c => c.Id == preselectRequestId.Value) ?? Conversations.FirstOrDefault()
                : SelectedConversation != null
                    ? Conversations.FirstOrDefault(c => c.Id == SelectedConversation.Id) ?? Conversations.FirstOrDefault()
                    : Conversations.FirstOrDefault();

            if (ReferenceEquals(SelectedConversation, target))
            {
                await LoadMessagesAsync();
            }
            else
            {
                SelectedConversation = target;
            }
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось загрузить список диалогов.";
        }
    }

    private async Task<Dictionary<int, Profile>> LoadCompanionProfilesAsync(
        IEnumerable<BuddyRequest> requests,
        int currentUserId)
    {
        var result = new Dictionary<int, Profile>();
        if (_profileService == null)
            return result;

        var companionIds = requests
            .Select(r => r.SenderId == currentUserId ? r.ReceiverId : r.SenderId)
            .Distinct();

        foreach (var id in companionIds)
        {
            try
            {
                var profile = await _profileService.GetProfileAsync(id);
                if (profile != null)
                    result[id] = profile;
            }
            catch (Exception)
            {
                // При ошибке загрузки отдельного профиля сработает фолбэк "Студент #ID"
            }
        }

        return result;
    }

    [RelayCommand]
    public async Task LoadMessagesAsync()
    {
        var previousCts = _loadMessagesCts;
        var cts = new CancellationTokenSource();
        _loadMessagesCts = cts;

        previousCts?.Cancel();
        previousCts?.Dispose();

        Messages.Clear();
        ErrorMessage = null;

        var conversation = SelectedConversation;
        if (conversation == null)
            return;

        try
        {
            var history = await _chatService.GetMessagesAsync(conversation.Id);
            if (cts.IsCancellationRequested)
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
                    if (cts.IsCancellationRequested)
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
            ErrorMessage = "Не удалось загрузить историю сообщений.";
        }
    }
    [RelayCommand(CanExecute = nameof(CanSendMessage))]
    public async Task SendMessageAsync()
    {
        if (!CanSendMessage || SelectedConversation == null || CurrentUserId == 0)
            return;
        string content = DraftMessage.Trim();
        IsSending = true;
        ErrorMessage = null;
        try
        {
            await _chatService.SendMessageAsync(SelectedConversation.Id, CurrentUserId, content);
            DraftMessage = string.Empty;
            await LoadMessagesAsync();
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось отправить сообщение.";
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
            CallStatusMessage = IsInCall
            ? "Созвон активен."
            : "Собеседник не принял вызов.";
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
            try
            {
                localBytes = await _callService.GetLocalVideoFrameBytesAsync();
            }
            catch (Exception)
            {
            }
            if (_disposed || !IsInCall)
                return;
            byte[]? remoteBytes = null;
            try
            {
                remoteBytes = await _callService.GetRemoteVideoFrameBytesAsync();
            }
            catch (Exception)
            {
            }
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
        StopVideoPollingAndClearFrames();
        if (_callService != null)
        {
            _callService.IncomingCallReceived -= OnIncomingCallReceived;
            _callService.CallEnded -= OnCallEnded;
            _callService.MicrophoneToggled -= OnMicrophoneToggled;
        }
        _loadMessagesCts?.Cancel();
        _loadMessagesCts?.Dispose();
        _loadMessagesCts = null;
    }
}