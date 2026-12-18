using System;
using System.Collections.Generic;

namespace PeerUp.Models
{
    // статусы заявки 
    public enum RequestStatus : byte
    {
        Pending = 0, // ожидание
        Accepted = 1, // принята
        Rejected = 2 // отклонена
    }
    // модель заявки кандидату
    public class BuddyRequest
    {
        public int Id { get; set; } // id заявки
        public int SenderId { get; set; } // id пользователя отправившего заявку (внешний ключ)
        public int ReceiverId { get; set; } // id пользователя получившего заявку (внешний ключ)
        public int MatchScore { get; set; } // процент совместимости пользователей 
        public RequestStatus Status { get; set; } // статус заявки
        public DateTime CreatedAt { get; set; } // когда создана заявка

        public List<ChatMessage> Messages { get; set; } = new();
        public ICollection<ChatMessage>? ChatMessages { get; set; }
    }
}
