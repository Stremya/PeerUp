using System;
using System.Collections.Generic;

namespace PeerUp.Models
{
    // модель профиля
    public class Profile
    {
        public int Id { get; set; } // id профиля
        public int UserId { get; set; } // id пользователя (внешний ключ)
        public string FullName { get; set; } = string.Empty; // имя отображаемое в профиле
        public string University { get; set; } = string.Empty; // учебное заведение
        public string? Bio {  get; set; } // описание профиля
        public int TimeZoneOffset { get; set; } // часовой пояс
        public string? AvatarPath { get; set; } // аватарка (хранится относительный путь к файлу)

        public User? User { get; set; } // владелец профиля 
        public List<AvailabilitySlot> AvailabilitySlots { get; set; } = new();
        public List<ProfileSubject> ProfileSubjects { get; set; } = new();
    }
}
