using PeerUp.Interfaces;
using PeerUp.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PeerUp.Services.Stubs
{
    // заглушка реализации интерфейса профиля
    public class ProfileServiceStub : IProfileService
    {
        // заглушка реализации получения профиля
        public Task<Profile?> GetProfileAsync(int userId)
            => Task.FromResult<Profile?>(new Profile
            {
                Id = 1,
                UserId = userId,
                FullName = "Леша Тестовый",
                University = "Тестовое учебное заведение",
                Bio = "Заглушка"
            });

        // заглушка реализации сохранения профиля 
        public Task SaveProfileAsync(Profile profile) => Task.CompletedTask;

        public Task<List<Subject>> GetSubjectAsync()
            => Task.FromResult(new List<Subject>());

        public Task<List<StudyGoal>> GetStudyGoalAsync()
            => Task.FromResult(new List<StudyGoal>());
    }
}
