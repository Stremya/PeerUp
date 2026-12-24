using System;

namespace PeerUp.Models
{
    // модель связи многие ко многим (предметы, цели и текущий уровень)
    public class ProfileSubject
    {
        public int Id { get; set; } // id связи многие ко многим (предметы, цели и текущий уровень)
        public int ProfileId { get; set; } // id профиля (внешний ключ)
        public int SubjectId { get; set; } // id предмета (внешний ключ)
        public int GoalId { get; set; } // id целей обучения (внешний ключ)
        public int Level { get; set; } // уровень знаний студента по предмету

        public Profile? Profile { get; set; }
        public Subject? Subject { get; set; }
        public StudyGoal? StudyGoal { get; set; }
    }
}
