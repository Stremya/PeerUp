using System;

namespace PeerUp.Models
{
    // модель свободных слотов
    public class AvailabilitySlot
    {
        public int Id {  get; set; } // id свободных слотов
        public int ProfileId { get; set; } // id профиля (внешний ключ)
        public byte DayOfWeek { get; set; } // свободный день недели
        public byte StartHour { get; set; } // начало свободных часов
        public byte EndHour { get; set; } // конец свободных часов

        public Profile? Profile { get; set; }
    }
}
