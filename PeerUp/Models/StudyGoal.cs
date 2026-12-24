using System;
using System.Collections.Generic;

namespace PeerUp.Models
{
    // модель целей обучения 
    public class StudyGoal
    {
        public int Id { get; set; } // id целей обучения 
        public string Title { get; set; } = string.Empty; // название целей обучения

        public List<ProfileSubject> ProfileSubjects { get; set; } = new();
    }
}
