using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using PeerUp.Models;

namespace PeerUp.Interfaces
{
    // интерфейс профиля
    public interface IProfileService
    {
        // получение профиля по id пользователя
        Task<Profile?> GetProfileAsync(int userId);

        // сохранение профиля
        Task SaveProfileAsync(Profile profile);

        // учебные предметы в профиле
        Task<List<Subject>> GetSubjectAsync();

        // цели обучения в профиле
        Task<List<StudyGoal>> GetStudyGoalAsync();
    }
}
