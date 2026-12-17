using System;
using System.Collections.Generic;

namespace PeerUp.Models
{
    // модель учебных предметов изучаемых студентом
    public class Subject
    {
        public int Id { get; set; } // id предмета
        public string Name { get; set; } = string.Empty; // название предмета
        public string Category { get; set; } = string.Empty; // категория предмета (разработка или типо математики)

        public List<ProfileSubject> ProfileSubjects { get; set; } = new();
    }
}
