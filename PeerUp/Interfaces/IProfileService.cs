using PeerUp.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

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

        // обновление аватарки
        Task<bool> UpdateAvatarAsync(int userId, Stream imageStream, string originalFileName); // Принимает ID пользователя, поток с картинкой и оригинальное имя файла (для определения расширения)
    }
}
