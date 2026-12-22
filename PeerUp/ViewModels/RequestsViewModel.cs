using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class RequestsViewModel : ViewModelBase
{
    private readonly IRequestService _requestService;
    private readonly MainViewModel _mainViewModel;

    private int _currentUserId;

    [ObservableProperty] private int _selectedTabIndex; // 0 = Входящие, 1 = Исходящие
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string? _toastMessage;

    public RequestsViewModel(IRequestService requestService, MainViewModel mainViewModel)
    {
        _requestService = requestService;
        _mainViewModel = mainViewModel;
    }

    public ObservableCollection<BuddyRequestItemViewModel> IncomingRequests { get; } = [];
    public ObservableCollection<BuddyRequestItemViewModel> OutgoingRequests { get; } = [];

    public int IncomingCount => IncomingRequests.Count;
    public int OutgoingCount => OutgoingRequests.Count;

    [RelayCommand]
    public async Task RefreshAsync(int? userId = null)
    {
        if (userId.HasValue)
            _currentUserId = userId.Value;

        if (_currentUserId == 0) return;

        IsLoading = true;
        ToastMessage = null;

        try
        {
            var incoming = await _requestService.GetIncomingRequestsAsync(_currentUserId);
            var outgoing = await _requestService.GetOutgoingRequestsAsync(_currentUserId);

            IncomingRequests.Clear();
            foreach (var r in incoming)
                IncomingRequests.Add(new BuddyRequestItemViewModel(r, _currentUserId));

            OutgoingRequests.Clear();
            foreach (var r in outgoing)
                OutgoingRequests.Add(new BuddyRequestItemViewModel(r, _currentUserId));

            OnPropertyChanged(nameof(IncomingCount));
            OnPropertyChanged(nameof(OutgoingCount));

            await _mainViewModel.RefreshCountersAndStatusAsync();
        }
        catch (Exception)
        {
            ToastMessage = "Не удалось обновить список заявок.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task AcceptAsync(BuddyRequestItemViewModel? item)
    {
        if (item == null) return;

        try
        {
            await _requestService.AcceptRequestAsync(item.Id);
            ToastMessage = "Заявка принята";
            await RefreshAsync();
        }
        catch (Exception)
        {
            ToastMessage = "Конфликт статусов при принятии заявки.";
            await RefreshAsync();
        }
    }

    [RelayCommand]
    private async Task DeclineAsync(BuddyRequestItemViewModel? item)
    {
        if (item == null) return;

        try
        {
            await _requestService.RejectRequestAsync(item.Id);
            ToastMessage = "Заявка отклонена";
            await RefreshAsync();
        }
        catch (Exception)
        {
            ToastMessage = "Конфликт статусов при отклонении заявки.";
            await RefreshAsync();
        }
    }

    [RelayCommand]
    private async Task CancelRequestAsync(BuddyRequestItemViewModel? item)
    {
        if (item == null) return;

        try
        {
            await _requestService.CancelRequestAsync(item.Id);
            ToastMessage = "Заявка отменена";
            await RefreshAsync();
        }
        catch (Exception)
        {
            ToastMessage = "Не удалось отменить заявку.";
            await RefreshAsync();
        }
    }

    [RelayCommand]
    private async Task OpenChatAsync(BuddyRequestItemViewModel? item)
    {
        if (item == null) return;

        if (item.Status != RequestStatus.Accepted)
        {
            ToastMessage = "Чат доступен только после принятия заявки.";
            return;
        }

        await _mainViewModel.NavigateChatToRequestAsync(item.Id);
    }
}
