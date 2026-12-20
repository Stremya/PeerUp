using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class ChatViewModel : ViewModelBase
{
    public const int MaxMessageLength = 1000;

    private readonly IChatService _chatService;
    private readonly IRequestService _requestService;

    private int _currentUserId;
    private CancellationTokenSource? _loadMessagesCts;

    [ObservableProperty] private BuddyRequest? _selectedConversation;
    [ObservableProperty] private string _draftMessage = string.Empty;
    [ObservableProperty] private bool _isSending;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _callStatusMessage;

    public ChatViewModel(IChatService chatService, IRequestService requestService)
    {
        _chatService = chatService;
        _requestService = requestService;
    }

    public ObservableCollection<BuddyRequest> Conversations { get; } = [];
    public ObservableCollection<ChatMessage> Messages { get; } = [];

    public int RemainingChars => MaxMessageLength - (DraftMessage?.Length ?? 0);

    public bool CanSendMessage =>
        SelectedConversation is { Status: RequestStatus.Accepted }
        && !IsSending
        && !string.IsNullOrWhiteSpace(DraftMessage)
        && DraftMessage.Length <= MaxMessageLength;

    partial void OnSelectedConversationChanged(BuddyRequest? value)
    {
        OnPropertyChanged(nameof(CanSendMessage));
        CallStatusMessage = null;
        _ = LoadMessagesAsync();
    }

    partial void OnDraftMessageChanged(string value)
    {
        OnPropertyChanged(nameof(RemainingChars));
        OnPropertyChanged(nameof(CanSendMessage));
    }

    partial void OnIsSendingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanSendMessage));
    }

    public async Task LoadConversationsAsync(int currentUserId, int? preselectRequestId = null)
    {
        _currentUserId = currentUserId;
        ErrorMessage = null;
        CallStatusMessage = null;

        try
        {
            // Берём подтверждённые заявки через IRequestService
            var incoming = await _requestService.GetIncomingRequestsAsync(currentUserId);
            var outgoing = await _requestService.GetOutgoingRequestsAsync(currentUserId);

            var accepted = incoming
                .Concat(outgoing)
                .Where(r => r.Status == RequestStatus.Accepted)
                .GroupBy(r => r.Id)
                .Select(g => g.First())
                .ToList();

            Conversations.Clear();
            foreach (var conv in accepted)
                Conversations.Add(conv);

            BuddyRequest? target = preselectRequestId.HasValue
                ? Conversations.FirstOrDefault(c => c.Id == preselectRequestId.Value) ?? Conversations.FirstOrDefault()
                : SelectedConversation ?? Conversations.FirstOrDefault();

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
        if (conversation == null) return;

        try
        {
            var history = await _chatService.GetMessagesAsync(conversation.Id);
            if (cts.IsCancellationRequested) return;

            bool hasUnreadIncoming = false;
            foreach (var msg in history)
            {
                if (msg.SenderId != _currentUserId && !msg.IsRead)
                    hasUnreadIncoming = true;

                Messages.Add(msg);
            }

            if (hasUnreadIncoming && _currentUserId != 0)
            {
                try
                {
                    await _chatService.MarkAsReadAsync(conversation.Id, _currentUserId);
                    if (cts.IsCancellationRequested) return;

                    foreach (var msg in Messages)
                    {
                        if (msg.SenderId != _currentUserId)
                            msg.IsRead = true;
                    }
                }
                catch (Exception)
                {
                    // История уже загружена; сбой отметки прочтения не скрываем за ошибкой загрузки
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Игнорируем отменённую загрузку при быстром переключении диалога
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось загрузить историю сообщений.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanSendMessage))]
    public async Task SendMessageAsync()
    {
        if (!CanSendMessage || SelectedConversation == null || _currentUserId == 0)
            return;

        string content = DraftMessage.Trim();
        IsSending = true;
        ErrorMessage = null;

        try
        {
            await _chatService.SendMessageAsync(SelectedConversation.Id, _currentUserId, content);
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
    public void StartCall()
    {
        if (SelectedConversation == null)
        {
            CallStatusMessage = "Выберите диалог для созвона.";
            return;
        }

        CallStatusMessage = "Функция созвона ещё не подключена.";
    }
}