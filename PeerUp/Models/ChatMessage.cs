using System;

namespace PeerUp.Models
{
    // модель сообщений в чате
    public class ChatMessage
    {
        public int Id { get; set; } // id сообщения в чате
        public int RequestId { get; set; } // id заявки (внешний ключ)
        public int SenderId { get; set; } // id пользователя который отправил сообщение (внешний ключ) 
        public string Content { get; set; } = string.Empty; // текст сообщения
        public DateTime SendAt { get; set; } // когда отправлено
        public bool IsRead { get; set; } // прочитано ли
        public string? ImagePath { get; set; } // Путь к файлу на сервере/клиенте

        public BuddyRequest? Request { get; set; } 
    }
}
