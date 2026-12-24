using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PeerUp.Data;
using PeerUp.Models;
using PeerUp.Services;
using PeerUp.ViewModels;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

namespace PeerUp.Views;

public partial class ModeratorView : UserControl
{
    public static readonly FuncValueConverter<ComplaintStatus, string> StatusTextConverter =
        new(status => status switch
        {
            ComplaintStatus.Resolved => "Принята",
            ComplaintStatus.Rejected => "Отклонена",
            _ => "На рассмотрении"
        });

    public static readonly FuncValueConverter<ComplaintStatus, IBrush> StatusBgConverter =
        new(status => status switch
        {
            ComplaintStatus.Resolved => new SolidColorBrush(Color.Parse("#1F10B981")),
            ComplaintStatus.Rejected => new SolidColorBrush(Color.Parse("#1F64748B")),
            _ => new SolidColorBrush(Color.Parse("#26F59E0B"))
        });

    public static readonly FuncValueConverter<ComplaintStatus, IBrush> StatusBorderConverter =
        new(status => status switch
        {
            ComplaintStatus.Resolved => new SolidColorBrush(Color.Parse("#5510B981")),
            ComplaintStatus.Rejected => new SolidColorBrush(Color.Parse("#5564748B")),
            _ => new SolidColorBrush(Color.Parse("#66F59E0B"))
        });

    public static readonly FuncValueConverter<ComplaintStatus, IBrush> StatusTextBrushConverter =
        new(status => status switch
        {
            ComplaintStatus.Resolved => new SolidColorBrush(Color.Parse("#10B981")),
            ComplaintStatus.Rejected => new SolidColorBrush(Color.Parse("#94A3B8")),
            _ => new SolidColorBrush(Color.Parse("#F59E0B"))
        });

    public static readonly FuncValueConverter<User?, string> UserNameConverter =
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

    public static readonly FuncValueConverter<Complaint?, string> ComplaintTargetConverter =
        new(complaint =>
        {
            if (complaint == null) return string.Empty;
            string name = complaint.ReportedUser?.Profile?.FullName
                          ?? complaint.ReportedUser?.Username
                          ?? complaint.ReportedUser?.Email
                          ?? $"Пользователь #{complaint.ReportedUserId}";
            return $"На: {name} (ID #{complaint.ReportedUserId})";
        });

    private ModeratorViewModel? _vm;
    private bool _isUnblocking;

    public ModeratorView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
        DetachedFromVisualTree += (_, _) => UnsubscribeVm();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        UnsubscribeVm();

        if (DataContext is ModeratorViewModel vm)
        {
            _vm = vm;
            _vm.PropertyChanged += OnVmPropertyChanged;
            UpdateFilterButtons();
        }
    }

    private void UnsubscribeVm()
    {
        if (_vm == null) return;
        _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm = null;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_vm == null) return;

        if (e.PropertyName == nameof(ModeratorViewModel.StatusFilter))
            UpdateFilterButtons();

        if (e.PropertyName == nameof(ModeratorViewModel.SelectedComplaint))
        {
            _vm.RejectComplaintCommand.NotifyCanExecuteChanged();
            _vm.ResolveComplaintCommand.NotifyCanExecuteChanged();
            _vm.BanUserCommand.NotifyCanExecuteChanged();
        }

        if (e.PropertyName == nameof(ModeratorViewModel.IsProfileModalOpen) && _vm.IsProfileModalOpen)
            _ = RefreshBlockedStatusAsync();
    }

    private async Task RefreshBlockedStatusAsync()
    {
        ProfileBlockedBadge.IsVisible = false;
        UnblockUserBtn.IsVisible = false;
        ProfileActionStatusText.Text = string.Empty;

        var complaint = _vm?.SelectedComplaint;
        if (complaint == null || App.Provider == null)
            return;

        int userId = complaint.ReportedUserId;
        try
        {
            using var scope = App.Provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            bool isBlocked = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.IsBlocked)
                .FirstOrDefaultAsync();

            if (_vm?.SelectedComplaint?.ReportedUserId != userId || !_vm.IsProfileModalOpen)
                return;

            ProfileBlockedBadge.IsVisible = isBlocked;
            UnblockUserBtn.IsVisible = isBlocked && !_vm.IsSelfReport;
        }
        catch (Exception)
        {
        }
    }

    private async void OnUnblockUserClick(object? sender, RoutedEventArgs e)
    {
        if (_isUnblocking || _vm?.SelectedComplaint == null || _vm.IsSelfReport || App.Provider == null)
            return;

        int userId = _vm.SelectedComplaint.ReportedUserId;
        _isUnblocking = true;
        UnblockUserBtn.IsEnabled = false;
        ProfileActionStatusText.Text = string.Empty;

        try
        {
            using var scope = App.Provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var logger = scope.ServiceProvider.GetService<FileLogger>();

            var user = await db.Users.FindAsync(userId);
            if (user == null)
            {
                ProfileActionStatusText.Text = "Пользователь не найден.";
                return;
            }

            user.IsBlocked = false;
            await db.SaveChangesAsync();

            if (_vm.SelectedComplaint.ReportedUser != null)
                _vm.SelectedComplaint.ReportedUser.IsBlocked = false;

            logger?.Log($"[Mod] Пользователь {user.Id} разблокирован модератором");

            ProfileBlockedBadge.IsVisible = false;
            UnblockUserBtn.IsVisible = false;
            ProfileActionStatusText.Text = "Пользователь разблокирован";
            _vm.StatusMessage = "Пользователь разблокирован.";
        }
        catch (Exception)
        {
            ProfileActionStatusText.Text = "Не удалось разблокировать.";
        }
        finally
        {
            UnblockUserBtn.IsEnabled = true;
            _isUnblocking = false;
        }
    }

    private void UpdateFilterButtons()
    {
        string filter = _vm?.StatusFilter ?? "All";
        FilterAllBtn.Classes.Set("active", filter == "All");
        FilterPendingBtn.Classes.Set("active", filter == "Pending");
        FilterResolvedBtn.Classes.Set("active", filter == "Resolved");
        FilterRejectedBtn.Classes.Set("active", filter == "Rejected");
    }
}