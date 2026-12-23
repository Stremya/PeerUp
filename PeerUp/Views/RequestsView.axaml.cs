using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Media;
using PeerUp.Models;
using PeerUp.ViewModels;

namespace PeerUp.Views;

public partial class RequestsView : UserControl
{
    private static readonly IBrush[] AvatarPalette =
    [
        new SolidColorBrush(Color.Parse("#6366F1")),
        new SolidColorBrush(Color.Parse("#0EA5E9")),
        new SolidColorBrush(Color.Parse("#10B981")),
        new SolidColorBrush(Color.Parse("#8B5CF6")),
        new SolidColorBrush(Color.Parse("#F59E0B")),
        new SolidColorBrush(Color.Parse("#EC4899"))
    ];

    private static readonly IBrush GreenBrush = new SolidColorBrush(Color.Parse("#10B981"));
    private static readonly IBrush AmberBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush RedBrush = new SolidColorBrush(Color.Parse("#EF4444"));
    private static readonly IBrush MutedSlateBrush = new SolidColorBrush(Color.Parse("#475569"));
    private static readonly IBrush IndigoBgBrush = new SolidColorBrush(Color.Parse("#246366F1"));
    private static readonly IBrush IndigoBorderBrush = new SolidColorBrush(Color.Parse("#616366F1"));
    private static readonly IBrush IndigoTextBrush = new SolidColorBrush(Color.Parse("#818CF8"));
    private static readonly IBrush NeutralTagBgBrush = new SolidColorBrush(Color.Parse("#1A94A3B8"));
    private static readonly IBrush NeutralTagBorderBrush = new SolidColorBrush(Color.Parse("#4494A3B8"));
    private static readonly IBrush NeutralTagTextBrush = new SolidColorBrush(Color.Parse("#CBD5E1"));

    public static readonly FuncValueConverter<int, bool> IsIncomingTabConverter =
        new(index => index == 0);

    public static readonly FuncValueConverter<int, bool> IsOutgoingTabConverter =
        new(index => index == 1);

    public static readonly FuncValueConverter<RequestStatus, bool> IsPendingConverter =
        new(status => status == RequestStatus.Pending);

    public static readonly FuncValueConverter<RequestStatus, bool> IsAcceptedConverter =
        new(status => status == RequestStatus.Accepted);

    public static readonly FuncValueConverter<RequestStatus, bool> IsRejectedConverter =
        new(status => status == RequestStatus.Rejected);

    public static readonly FuncValueConverter<int, bool> IsZeroConverter =
        new(count => count == 0);

    public static readonly FuncValueConverter<int, double> ScoreSweepAngleConverter =
        new(score => Math.Min(Math.Clamp(score, 0, 100) * 3.6, 359.5));

    public static readonly FuncValueConverter<int, IBrush> ScoreRingBrushConverter =
        new(score => score >= 80 ? GreenBrush : score >= 50 ? AmberBrush : MutedSlateBrush);

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, IBrush> IncomingAccentStripConverter =
        new(item =>
        {
            if (item == null) return Brushes.Transparent;
            if (item.Status == RequestStatus.Rejected) return RedBrush;
            if (item.Status == RequestStatus.Accepted || item.MatchScore >= 80) return GreenBrush;
            return AmberBrush;
        });

    public static readonly FuncValueConverter<RequestStatus, IBrush> OutgoingAccentStripConverter =
        new(status => status switch
        {
            RequestStatus.Accepted => GreenBrush,
            RequestStatus.Pending => AmberBrush,
            RequestStatus.Rejected => RedBrush,
            _ => Brushes.Transparent
        });

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, IBrush> OutgoingAvatarBrushConverter =
        new(item =>
        {
            if (item == null || item.Status == RequestStatus.Rejected)
                return MutedSlateBrush;

            int idx = Math.Abs(item.ReceiverId) % AvatarPalette.Length;
            return AvatarPalette[idx];
        });

    public static readonly FuncValueConverter<int, IBrush> IncomingSubjectTagBgConverter =
        new(score => score >= 80 ? IndigoBgBrush : NeutralTagBgBrush);

    public static readonly FuncValueConverter<int, IBrush> IncomingSubjectTagBorderConverter =
        new(score => score >= 80 ? IndigoBorderBrush : NeutralTagBorderBrush);

    public static readonly FuncValueConverter<int, IBrush> IncomingSubjectTagTextConverter =
        new(score => score >= 80 ? IndigoTextBrush : NeutralTagTextBrush);

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, IBrush> OutgoingScoreBgConverter =
        new(item => item != null && item.Status != RequestStatus.Rejected && item.MatchScore >= 70
            ? IndigoBgBrush
            : NeutralTagBgBrush);

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, IBrush> OutgoingScoreBorderConverter =
        new(item => item != null && item.Status != RequestStatus.Rejected && item.MatchScore >= 70
            ? IndigoBorderBrush
            : NeutralTagBorderBrush);

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, IBrush> OutgoingScoreTextConverter =
        new(item => item != null && item.Status != RequestStatus.Rejected && item.MatchScore >= 70
            ? IndigoTextBrush
            : NeutralTagTextBrush);

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, bool> HasSubjectsConverter =
        new(item => item != null && item.CompanionSubjects.Count > 0);

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, string> PrimarySubjectLabelConverter =
        new(item =>
        {
            if (item == null || item.CompanionSubjects.Count == 0)
                return string.Empty;

            var names = item.CompanionSubjects
                .Select(ps => ps.Subject?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct()
                .Take(2)
                .ToList();

            return names.Count > 0 ? string.Join(" / ", names) : item.SubjectsSummary;
        });

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, string> IncomingMetaLineConverter =
        new(item =>
        {
            if (item == null) return string.Empty;

            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(item.CompanionUniversity) && item.CompanionUniversity != "Вуз не указан")
                parts.Add(item.CompanionUniversity);

            if (!string.IsNullOrWhiteSpace(item.GoalsSummary) && item.GoalsSummary != "Цели не указаны")
                parts.Add(item.GoalsSummary);

            if (item.CompanionSlots.Count > 0)
            {
                var slots = item.CompanionSlots
                    .OrderBy(s => s.DayOfWeek)
                    .ThenBy(s => s.StartHour)
                    .Take(2)
                    .Select(s => $"{FormatDayShort(s.DayOfWeek)} {s.StartHour:00}:00");
                parts.Add($"Слоты: {string.Join(", ", slots)}");
            }

            parts.Add(FormatRelativeDate(item.CreatedAt));
            return string.Join(" • ", parts);
        });

    public static readonly FuncValueConverter<BuddyRequestItemViewModel?, string> OutgoingMetaLineConverter =
        new(item =>
        {
            if (item == null) return string.Empty;

            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(item.SubjectsSummary) && item.SubjectsSummary != "Предметы не указаны")
                parts.Add(item.SubjectsSummary);
            else if (!string.IsNullOrWhiteSpace(item.CompanionUniversity) && item.CompanionUniversity != "Вуз не указан")
                parts.Add(item.CompanionUniversity);

            parts.Add(FormatRelativeDate(item.CreatedAt));
            return string.Join(" • ", parts);
        });

    public RequestsView()
    {
        InitializeComponent();
    }

    private void OnSelectIncomingTabClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RequestsViewModel vm)
            vm.SelectedTabIndex = 0;
    }

    private void OnSelectOutgoingTabClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RequestsViewModel vm)
            vm.SelectedTabIndex = 1;
    }

    private static string FormatDayShort(byte day) => day switch
    {
        1 => "ПН",
        2 => "ВТ",
        3 => "СР",
        4 => "ЧТ",
        5 => "ПТ",
        6 => "СБ",
        0 or 7 => "ВС",
        _ => $"Д{day}"
    };

    private static string FormatRelativeDate(DateTime createdAt)
    {
        var local = createdAt.Kind == DateTimeKind.Utc ? createdAt.ToLocalTime() : createdAt;
        var now = DateTime.Now;
        var diff = now - local;

        if (diff.TotalMinutes >= 0 && diff.TotalMinutes < 1)
            return "Только что";
        if (diff.TotalMinutes >= 1 && diff.TotalMinutes < 60)
            return $"{(int)diff.TotalMinutes} мин назад";
        if (local.Date == now.Date)
            return $"Сегодня, {local:HH:mm}";
        if (local.Date == now.Date.AddDays(-1))
            return $"Вчера, {local:HH:mm}";

        int days = (now.Date - local.Date).Days;
        if (days is >= 2 and <= 6)
        {
            string word = days <= 4 ? "дня" : "дней";
            return $"{days} {word} назад";
        }

        return local.ToString("dd.MM.yyyy");
    }
}