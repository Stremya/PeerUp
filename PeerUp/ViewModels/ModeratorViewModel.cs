using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Interfaces;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class ModeratorViewModel : ViewModelBase
{
    private readonly IModerationService? _moderationService;
    private readonly List<Complaint> _allComplaints = [];
    private int _moderatorId;

    [ObservableProperty]
    private Complaint? _selectedComplaint;

    [ObservableProperty]
    private string _statusFilter = "All";

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _moderatorComment = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _statusMessage;

    public ModeratorViewModel()
        : this(null)
    {
    }

    public ModeratorViewModel(IModerationService? moderationService)
    {
        _moderationService = moderationService;
    }

    public ObservableCollection<Complaint> Complaints { get; } = [];

    public bool HasSelectedComplaint => SelectedComplaint != null;

    public bool CanModerateSelected =>
        SelectedComplaint is { Status: ComplaintStatus.Pending } && !IsBusy;

    public string PendingCountText =>
        $"{_allComplaints.Count(c => c.Status == ComplaintStatus.Pending)} новых";

    partial void OnSelectedComplaintChanged(Complaint? value)
    {
        OnPropertyChanged(nameof(HasSelectedComplaint));
        OnPropertyChanged(nameof(CanModerateSelected));
        ModeratorComment = string.Empty;
        ErrorMessage = null;
        StatusMessage = null;
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanModerateSelected));
        RefreshCommand.NotifyCanExecuteChanged();
        RejectComplaintCommand.NotifyCanExecuteChanged();
        ResolveComplaintCommand.NotifyCanExecuteChanged();
        BanUserCommand.NotifyCanExecuteChanged();
    }

    partial void OnStatusFilterChanged(string value) => ApplyFilter();

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public Task RefreshAsync() => LoadComplaintsAsync(_moderatorId);

    private bool CanRefresh() => !IsBusy;

    public async Task LoadComplaintsAsync(int moderatorId = 0)
    {
        if (moderatorId > 0)
            _moderatorId = moderatorId;

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            _allComplaints.Clear();

            if (_moderationService != null && _moderatorId > 0)
            {
                var items = await _moderationService.GetComplaintsAsync(_moderatorId);
                _allComplaints.AddRange(items);
            }

            ApplyFilter();
            OnPropertyChanged(nameof(PendingCountText));
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Не удалось загрузить жалобы: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void FilterByStatus(string? status) =>
        StatusFilter = string.IsNullOrWhiteSpace(status) ? "All" : status;

    [RelayCommand(CanExecute = nameof(CanModerateSelected))]
    private Task RejectComplaintAsync() =>
        UpdateComplaintAsync(ComplaintStatus.Rejected, banUser: false);

    [RelayCommand(CanExecute = nameof(CanModerateSelected))]
    private Task ResolveComplaintAsync() =>
        UpdateComplaintAsync(ComplaintStatus.Resolved, banUser: false);

    [RelayCommand(CanExecute = nameof(CanModerateSelected))]
    private Task BanUserAsync() =>
        UpdateComplaintAsync(ComplaintStatus.Resolved, banUser: true);

    [RelayCommand]
    private void OpenReportedProfile()
    {
        if (SelectedComplaint == null)
            return;

        StatusMessage = $"Запрошен профиль пользователя #{SelectedComplaint.ReportedUserId}.";
    }

    private async Task UpdateComplaintAsync(ComplaintStatus targetStatus, bool banUser)
    {
        if (SelectedComplaint == null)
        {
            ErrorMessage = "Выберите жалобу.";
            return;
        }

        if (_moderationService == null || _moderatorId <= 0)
        {
            ErrorMessage = "Сервис модерации не подключён.";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            var comment = ModeratorComment.Trim();

            if (targetStatus == ComplaintStatus.Rejected)
            {
                await _moderationService.RejectComplaintAsync(SelectedComplaint.Id, _moderatorId, comment);
                StatusMessage = "Жалоба отклонена.";
            }
            else
            {
                await _moderationService.ResolveComplaintAsync(SelectedComplaint.Id, _moderatorId, comment, banUser);
                StatusMessage = banUser
                    ? "Жалоба принята, пользователь заблокирован."
                    : "Жалоба принята (предупреждение).";
            }

            SelectedComplaint.Status = targetStatus;
            OnPropertyChanged(nameof(PendingCountText));
            OnPropertyChanged(nameof(CanModerateSelected));
            ApplyFilter();
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось обновить статус жалобы.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyFilter()
    {
        IEnumerable<Complaint> query = _allComplaints;

        query = StatusFilter switch
        {
            "Pending" => query.Where(c => c.Status == ComplaintStatus.Pending),
            "Resolved" => query.Where(c => c.Status == ComplaintStatus.Resolved),
            "Rejected" => query.Where(c => c.Status == ComplaintStatus.Rejected),
            _ => query
        };

        var search = SearchQuery.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(c =>
                c.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)
                || c.ReportedUserId.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)
                || c.Reason.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var items = query.ToList();
        Complaints.Clear();
        foreach (var item in items)
            Complaints.Add(item);

        if (SelectedComplaint != null && !Complaints.Contains(SelectedComplaint))
            SelectedComplaint = Complaints.FirstOrDefault();
    }
}