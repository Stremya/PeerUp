using System;
using System.Collections.Generic;
using System.Linq;
using PeerUp.Models;

namespace PeerUp.ViewModels;

public sealed class BuddyRequestItemViewModel
{
    public BuddyRequest Request { get; }

    public int Id => Request.Id;
    public int SenderId => Request.SenderId;
    public int ReceiverId => Request.ReceiverId;
    public int MatchScore => Request.MatchScore;
    public RequestStatus Status => Request.Status;
    public DateTime CreatedAt => Request.CreatedAt;

    public string CompanionName { get; }
    public string CompanionUniversity { get; }
    public string CompanionBio { get; }
    public string CompanionInitials { get; }
    public string? CompanionAvatarPath { get; }

    public IReadOnlyList<ProfileSubject> CompanionSubjects { get; }
    public IReadOnlyList<AvailabilitySlot> CompanionSlots { get; }

    public string SubjectsSummary { get; }
    public string GoalsSummary { get; }
    public string SlotsSummary { get; }

    public BuddyRequestItemViewModel(BuddyRequest request, int currentUserId)
    {
        Request = request;

        var isOutgoing = request.SenderId == currentUserId;
        var companionId = isOutgoing ? request.ReceiverId : request.SenderId;
        var companionProfile = isOutgoing ? request.Receiver?.Profile : request.Sender?.Profile;

        CompanionName = !string.IsNullOrWhiteSpace(companionProfile?.FullName)
            ? companionProfile.FullName
            : $"Студент #{companionId}";

        CompanionUniversity = !string.IsNullOrWhiteSpace(companionProfile?.University)
            ? companionProfile.University
            : "Вуз не указан";

        CompanionBio = companionProfile?.Bio ?? string.Empty;
        CompanionInitials = BuildInitials(CompanionName);
        CompanionAvatarPath = companionProfile?.AvatarPath;

        CompanionSubjects = companionProfile?.ProfileSubjects?.ToList() ?? [];
        CompanionSlots = companionProfile?.AvailabilitySlots?.ToList() ?? [];

        SubjectsSummary = CompanionSubjects.Count > 0
            ? string.Join(", ", CompanionSubjects
                .Select(ps => ps.Subject?.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct())
            : "Предметы не указаны";

        GoalsSummary = CompanionSubjects.Count > 0
            ? string.Join(", ", CompanionSubjects
                .Select(ps => ps.StudyGoal?.Title)
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .Distinct())
            : "Цели не указаны";

        SlotsSummary = CompanionSlots.Count > 0
            ? string.Join(", ", CompanionSlots
                .OrderBy(s => s.DayOfWeek)
                .ThenBy(s => s.StartHour)
                .Select(FormatSlot))
            : "Слоты не указаны";
    }

    private static string FormatSlot(AvailabilitySlot slot)
    {
        string day = slot.DayOfWeek switch
        {
            1 => "Пн",
            2 => "Вт",
            3 => "Ср",
            4 => "Чт",
            5 => "Пт",
            6 => "Сб",
            0 or 7 => "Вс",
            _ => $"Д{slot.DayOfWeek}"
        };

        return $"{day} {slot.StartHour:00}:00–{slot.EndHour:00}:00";
    }

    private static string BuildInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";

        if (parts.Length == 1 && parts[0].Length > 0)
            return char.ToUpperInvariant(parts[0][0]).ToString();

        return "?";
    }
}
