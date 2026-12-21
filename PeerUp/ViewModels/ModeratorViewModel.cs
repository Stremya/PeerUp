using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public partial class ModeratorViewModel : ViewModelBase
{
    private readonly List<Complaint> _allComplaints = [];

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
    }

    partial void OnStatusFilterChanged(string value) => ApplyFilter();

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public Task RefreshAsync() => LoadComplaintsAsync();

    private bool CanRefresh() => !IsBusy;

    public Task LoadComplaintsAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            // TODO: подключить сервис жалоб из бэка и заполнить _allComplaints
            ApplyFilter();
            OnPropertyChanged(nameof(PendingCountText));
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось загрузить жалобы.";
        }
        finally
        {
            IsBusy = false;
        }

        return Task.CompletedTask;
    }

    [RelayCommand]
    private void FilterByStatus(string? status) =>
        StatusFilter = string.IsNullOrWhiteSpace(status) ? "All" : status;

    [RelayCommand(CanExecute = nameof(CanModerateSelected))]
    private Task RejectComplaintAsync() =>
        UpdateComplaintStatusAsync(ComplaintStatus.Rejected, blockUser: false);

    [RelayCommand(CanExecute = nameof(CanModerateSelected))]
    private Task ResolveComplaintAsync() =>
        UpdateComplaintStatusAsync(ComplaintStatus.Resolved, blockUser: false);

    [RelayCommand(CanExecute = nameof(CanModerateSelected))]
    private Task BanUserAsync() =>
        UpdateComplaintStatusAsync(ComplaintStatus.Resolved, blockUser: true);

    [RelayCommand]
    private void OpenReportedProfile()
    {
        if (SelectedComplaint == null)
            return;

        // TODO: открыть профиль нарушителя по ReportedUserId через навигацию / модальное окно
        StatusMessage = $"Запрошен профиль пользователя #{SelectedComplaint.ReportedUserId}.";
    }

    private Task UpdateComplaintStatusAsync(ComplaintStatus newStatus, bool blockUser)
    {
        if (SelectedComplaint == null)
        {
            ErrorMessage = "Выберите жалобу.";
            return Task.CompletedTask;
        }

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            // TODO: сохранить статус, ModeratorComment и (при blockUser == true) блокировку в БД
            SelectedComplaint.Status = newStatus;
            OnPropertyChanged(nameof(PendingCountText));
            OnPropertyChanged(nameof(CanModerateSelected));
            ApplyFilter();
            StatusMessage = blockUser
                ? "Жалоба принята, блокировка ждёт метод сервиса."
                : $"Статус жалобы обновлён: {newStatus}.";
        }
        catch (Exception)
        {
            ErrorMessage = "Не удалось обновить статус жалобы.";
        }
        finally
        {
            IsBusy = false;
        }

        return Task.CompletedTask;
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