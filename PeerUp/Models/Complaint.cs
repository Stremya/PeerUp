using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace PeerUp.Models
{
    // статус жалобы
    public enum ComplaintStatus : byte
    {
        Pending = 0, // на рассмотрении
        Resolved = 1, // принята
        Rejected = 2 // отклонена
    }
    // модель жалоб
    public class Complaint
    {
        public int Id { get; set; } // id жалоб
        public int ReporterId { get; set; } // id пользователя отправившего жалобу (внешний ключ)
        public int ReportedUserId { get; set; } // id пользователя на кого отправили жалобу (внешний ключ)
        public string Reason { get; set; } = string.Empty; // причина жалобы
        public ComplaintStatus Status { get; set; } // статус жалобы
        public DateTime CreatedAt { get; set; } // когда создана
        public string? ModeratorComment { get; set; } // комментарий модератора
        public int? ModeratorId { get; set; } // id пользователя


        [ForeignKey(nameof(ReporterId))]
        public User? Reporter { get; set; }         // Кто жаловался

        [ForeignKey(nameof(ReportedUserId))]
        public User? ReportedUser { get; set; }     // На кого жаловались

        [ForeignKey(nameof(ModeratorId))]
        public User? Moderator { get; set; }        // Кто рассматривал (для аудита)
    }
}
