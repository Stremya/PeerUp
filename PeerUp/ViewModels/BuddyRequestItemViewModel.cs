using System;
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
    public string CompanionInitials { get; }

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

        CompanionInitials = BuildInitials(CompanionName);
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
