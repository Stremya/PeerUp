using Microsoft.EntityFrameworkCore;
using PeerUp.Data;
using PeerUp.Interfaces;
using PeerUp.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Services
{
    public class ProfileServiceFromDb : IProfileService
    {
        private readonly AppDbContext _dbContext;
        private readonly FileLogger _logger;

        // конструктор
        public ProfileServiceFromDb(AppDbContext dbContext, FileLogger logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        // получение списка всех доступных предметов
        public async Task<List<Subject>> GetSubjectAsync()
        {
            try
            {
                return await _dbContext.Subjects.ToListAsync();
            }
            catch (Exception ex) 
            {
                _logger.Log($"[ProfileService] Ошибка загрузки ппредметов: {ex.Message}");
                return new List<Subject>();
            }
        }

        // получение списка всех целей обучения
        public async Task<List<StudyGoal>> GetStudyGoalAsync()
        {
            try
            {
                return await _dbContext.StudyGoals.ToListAsync();
            }
            catch (Exception ex) 
            {
                _logger.Log($"[ProfileService] Ошибка загрузки целей: {ex.Message}");
                return new List<StudyGoal>();
            }
        }

        // получение профиля пользователя по его UserId
        public async Task<Profile?> GetProfileAsync(int userId)
        {
            try
            {
                var profile = await _dbContext.Profiles
                    .Include(p => p.ProfileSubjects)
                        .ThenInclude(ps => ps.Subject)
                    .Include(p => p.ProfileSubjects)
                        .ThenInclude(ps => ps.StudyGoal)
                    .Include(p => p.AvailabilitySlots)
                    .FirstOrDefaultAsync(p => p.UserId == userId);

                return profile;
            } 
            catch (Exception ex)
            {
                _logger.Log($"[ProfileSubject] Ошибка загрузки профиля (UserId={userId}): {ex.Message}");
                throw;
            }
        }

        // сохранение или обновление профиля
        public async Task SaveProfileAsync(Profile profile)
        {
            try
            {
                // проверка на новый профиль
                if (profile.Id == 0)
                {
                    await _dbContext.Profiles.AddAsync(profile);
                }
                else
                {
                    // если профиль существует - обновление основных полей в профиле
                    var existing = await _dbContext.Profiles.FindAsync(profile.Id);
                    if (existing != null)
                    {
                        existing.FullName = profile.FullName;
                        existing.University = profile.University;
                        existing.Bio = profile.Bio;
                        existing.TimeZoneOffset = profile.TimeZoneOffset;

                        // --- обновление связей ---

                        // удаление старых ProfileSubject
                        var oldSubjects = await _dbContext.ProfileSubjects
                            .Where(ps => ps.ProfileId == profile.Id)
                            .ToListAsync();
                        _dbContext.ProfileSubjects.RemoveRange(oldSubjects);

                        // удаление старых AvailabilitySlots
                        var oldSlots = await _dbContext.AvailabilitySlots
                            .Where(s => s.ProfileId == profile.Id)
                            .ToListAsync();
                        _dbContext.AvailabilitySlots.RemoveRange(oldSlots);

                        // добавление новых связей 
                        foreach (var ps in profile.ProfileSubjects)
                        {
                            await _dbContext.ProfileSubjects.AddAsync(new ProfileSubject
                            {
                                ProfileId = profile.Id,
                                SubjectId = ps.SubjectId,
                                GoalId = ps.GoalId,   // ← если у тебя свойство GoalId — подставь своё
                                Level = ps.Level
                            });
                        }

                        foreach (var slot in profile.AvailabilitySlots)
                        {
                            await _dbContext.AvailabilitySlots.AddAsync(new AvailabilitySlot
                            {
                                ProfileId = profile.Id,
                                DayOfWeek = slot.DayOfWeek,
                                StartHour = slot.StartHour,
                                EndHour = slot.EndHour
                            });
                        }
                    }
                }
                await _dbContext.SaveChangesAsync();
                _logger.Log($"[ProfileService] Профиль сохранен успешно (Id={profile.Id})");
            } 
            catch(Exception ex)
            {
                _logger.Log($"[ProfileService] Ошибка сохранения профиля: {ex}");
                throw;
            }
        }
    }
}
